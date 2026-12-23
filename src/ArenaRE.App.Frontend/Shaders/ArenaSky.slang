struct GpuTexInfo
{
    uint offset;
    uint width;
    uint height;
    uint flags;
};

[[vk::binding(0, 0)]] StructuredBuffer<uint> texelPool;
[[vk::binding(1, 0)]] StructuredBuffer<GpuTexInfo> texTable;
[[vk::binding(2, 0)]] StructuredBuffer<uint> lightTable;
[[vk::binding(3, 0)]] StructuredBuffer<uint> paletteData;

struct SkyPushConstants
{
    float4 skyParams;
    uint4 paletteParams;
    float4 hurtTint;
    float4 chasmViewParams;
    float4 pitchParams;
    float4 chasmPlaneParams;
};

[[vk::push_constant]]
SkyPushConstants pc;

struct VsOut
{
    float4 position : SV_Position;
    float2 uv : TEXCOORD0;
};

uint readTexelByte(GpuTexInfo info, int tx, int ty)
{
    uint linearIdx = (info.flags & 1u) != 0u
        ? info.offset + uint(tx) * info.height + uint(ty)
        : info.offset + uint(ty) * info.width + uint(tx);
    uint word = texelPool[linearIdx >> 2u];
    return (word >> ((linearIdx & 3u) * 8u)) & 255u;
}

uint readLightByte(uint row, uint index)
{
    uint linearIdx = min(row, 14u) * 256u + (index & 255u);
    uint word = lightTable[linearIdx >> 2u];
    return (word >> ((linearIdx & 3u) * 8u)) & 255u;
}

uint readFogGridByte(uint idx)
{
    uint linearIdx = 8192u + min(idx, 999u);
    uint word = lightTable[linearIdx >> 2u];
    return (word >> ((linearIdx & 3u) * 8u)) & 255u;
}

float sampleClassicFogGridRow(float2 suv)
{
    float gx = clamp(suv.x * 40.0, 0.0, 39.0);
    float gy = clamp(suv.y * (147.0 / 8.0), 0.0, 18.375);
    uint x0 = min(uint(floor(gx)), 39u);
    uint x1 = min(x0 + 1u, 39u);
    uint y0 = min(uint(floor(gy)), 18u);
    uint y1 = min(y0 + 1u, 19u);
    float fx = gx - float(x0);
    float fy = gy - float(y0);
    float v00 = float(readFogGridByte(y0 * 40u + x0)) * (1.0 / 16.0);
    float v10 = float(readFogGridByte(y0 * 40u + x1)) * (1.0 / 16.0);
    float v01 = float(readFogGridByte(y1 * 40u + x0)) * (1.0 / 16.0);
    float v11 = float(readFogGridByte(y1 * 40u + x1)) * (1.0 / 16.0);
    return clamp(lerp(lerp(v00, v10, fx), lerp(v01, v11, fx), fy), 0.0, 13.0);
}

float4 readPaletteColor(uint index)
{
    uint packed = paletteData[index & 255u];
    return float4(
        float(packed & 255u) / 255.0,
        float((packed >> 8u) & 255u) / 255.0,
        float((packed >> 16u) & 255u) / 255.0,
        1.0);
}

float4 sampleChasmColor(GpuTexInfo info, int tx, int ty, uint shadeRow)
{
    uint texel = readTexelByte(info, tx, ty);
    uint shadedIdx = (shadeRow > 0u && shadeRow < 15u) ? readLightByte(shadeRow, texel) : texel;
    return readPaletteColor(shadedIdx);
}

float4 sampleChasmPatch(GpuTexInfo info, float u, float v, uint shadeRow)
{
    float texW = max(float(info.width), 1.0);
    float texH = max(float(info.height), 1.0);
    float z = 1.0 + v * 1.1;
    float sy = (texH * 0.94) / z;
    float sx = texW * 0.5 + (u - 0.5) * 2.85 * sy;
    int ix = clamp(int(floor(sx)), 0, max(int(info.width) - 1, 0));
    int iy = clamp(int(floor(sy)), 0, max(int(info.height) - 1, 0));
    return sampleChasmColor(info, ix, iy, shadeRow);
}

float4 sampleChasmRow(GpuTexInfo info, float wx, float v, float rowIdx, uint shadeRow)
{
    const float ovX = 0.25;
    const float perX = 1.0 - ovX;
    float uRaw = wx * (1.0 / 384.0) + rowIdx * 0.37;
    float pu = uRaw - floor(uRaw / perX) * perX;
    float4 c0 = sampleChasmPatch(info, pu, v, shadeRow);

    if (pu < ovX)
    {
        float bx = smoothstep(0.0, ovX, pu);
        float4 c1 = sampleChasmPatch(info, pu + perX, v, shadeRow);
        c0 = lerp(c1, c0, bx);
    }

    return c0;
}

float4 sampleChasmWorldPlane(GpuTexInfo info, float wx, float wz, uint shadeRow)
{
    const float ovZ = 0.28;
    const float perZ = 1.0 - ovZ;
    float vRaw = wz * (1.0 / 144.0);
    float rowIdx = floor(vRaw / perZ);
    float pv = vRaw - rowIdx * perZ;
    float4 c0 = sampleChasmRow(info, wx, pv, rowIdx, shadeRow);

    if (pv < ovZ)
    {
        float by = smoothstep(0.0, ovZ, pv);
        float4 c1 = sampleChasmRow(info, wx, pv + perZ, rowIdx - 1.0, shadeRow);
        c0 = lerp(c1, c0, by);
    }

    return c0;
}

[shader("vertex")]
VsOut vertexMain(uint vertexId : SV_VertexID)
{
    float2 uv = float2((vertexId & 1u) << 1, vertexId & 2u);
    VsOut output;
    output.position = float4(uv.x * 2.0 - 1.0, 1.0 - uv.y * 2.0, 0.0, 1.0);
    output.uv = uv;
    return output;
}

float4 sampleDitherRowColor(GpuTexInfo info, int row)
{
    int clampedRow = clamp(row, 0, max(int(info.height) - 1, 0));
    int w = clamp(int(info.width), 1, 8);
    float4 sum = float4(0.0, 0.0, 0.0, 0.0);

    for (int col = 0; col < w; col++)
    {
        uint palIdx = readTexelByte(info, col, clampedRow);
        sum += readPaletteColor(palIdx);
    }

    return sum / float(w);
}

[shader("fragment")]
float4 fragmentMain(VsOut input) : SV_Target
{
    uint fogIdx = pc.paletteParams.x;
    float4 fogColor = readPaletteColor(fogIdx);
    bool isOutdoor = pc.skyParams.y > 0.5;
    bool isFog = pc.skyParams.z > 0.5;
    float horizonY = max(pc.skyParams.x, 0.01);
    uint packedMeta = pc.paletteParams.w;
    bool reversedGrad = (packedMeta & 1u) != 0u;
    bool isFogOverlay = (packedMeta & 2u) != 0u;
    bool floorUsedNormalLight = (packedMeta & 4u) != 0u;
    bool useClassicFogGrid = (packedMeta & 8u) != 0u;
    uint chasmTexId = (packedMeta >> 8u) & 0xFFFu;
    uint chasmShadeRow = (packedMeta >> 20u) & 0xFFu;
    uint ditherTexId = pc.paletteParams.y;

    float sinPitch = pc.pitchParams.x;
    float cosPitch = pc.pitchParams.y;
    float focalY = max(pc.pitchParams.z, 0.01);
    float baseFocalY = max(pc.pitchParams.w, 0.01);
    float focalX = max(pc.chasmViewParams.x, 0.01);

    float nx = (2.0 * input.uv.x - 1.0) / focalX;
    float ny = (1.0 - 2.0 * input.uv.y) / focalY;
    float worldY = ny * cosPitch + sinPitch;
    float worldFwd = cosPitch - ny * sinPitch;
    float skyHoriz = sqrt(worldFwd * worldFwd + (nx * sinPitch) * (nx * sinPitch));
    float equivUvY = skyHoriz <= 0.0001
        ? (worldY >= 0.0 ? 0.0 : 2.0)
        : (0.5 - 0.5 * baseFocalY * (worldY / skyHoriz));

    float4 color = fogColor;

    if (equivUvY < horizonY)
    {
        if (isOutdoor && pc.skyParams.w > 0.5)
        {
            uint flashIdx = (pc.paletteParams.z >> 16u) & 255u;
            color = readPaletteColor(flashIdx);
        }
        else if (isOutdoor && !isFog)
        {
            float t = saturate(equivUvY / horizonY);

            if (ditherTexId != 0u)
            {
                GpuTexInfo dInfo = texTable[ditherTexId];
                float startRow = max(float(dInfo.height) - 73.0, 0.0);
                float rowF = startRow + t * 72.0;
                int r0 = int(floor(rowF));
                int r1 = min(r0 + 1, max(int(dInfo.height) - 1, 0));
                float frac = rowF - float(r0);
                color = lerp(sampleDitherRowColor(dInfo, r0), sampleDitherRowColor(dInfo, r1), frac);
            }
            else
            {
                if (reversedGrad)
                    t = 1.0 - t;
                uint startIdx = pc.paletteParams.z & 0xFFu;
                uint count = max((pc.paletteParams.z >> 8u) & 0xFFu, 2u);
                float bandF = t * float(count - 1u);
                uint i0 = min(uint(floor(bandF)), count - 1u);
                uint i1 = min(i0 + 1u, count - 1u);
                float frac = bandF - float(i0);
                float4 c0 = readPaletteColor(startIdx + i0);
                float4 c1 = readPaletteColor(startIdx + i1);
                color = lerp(c0, c1, frac);
            }
        }
    }
    else if (chasmTexId != 0u && worldY < -0.0001)
    {
        GpuTexInfo info = texTable[chasmTexId];
        float eyeAboveWater = max(pc.chasmPlaneParams.z, 12.0);
        float t = eyeAboveWater / (-worldY);
        float sinH = pc.chasmPlaneParams.w;
        float cosH = pc.chasmViewParams.y;
        float wx = pc.chasmPlaneParams.x + t * (worldFwd * sinH + nx * cosH);
        float wz = pc.chasmPlaneParams.y + t * (worldFwd * cosH - nx * sinH);
        uint effectiveRow = chasmShadeRow;

        if (isFogOverlay)
        {
            uint fogRow = useClassicFogGrid
                ? uint(round(sampleClassicFogGridRow(saturate(input.uv))))
                : uint(round(lerp(7.0, 11.0, saturate(t / 512.0))));
            effectiveRow = chasmShadeRow >= 15u ? fogRow : min(max(chasmShadeRow, fogRow), 13u);
        }

        color = sampleChasmWorldPlane(info, wx, wz, effectiveRow);

        float fadeEnd = pc.chasmViewParams.w;

        if (fadeEnd > 0.01)
        {
            float fadeStart = pc.chasmViewParams.z;
            float trueHoriz = max(length(float2(worldFwd, nx)), 0.0001);
            float rowBelow = (-worldY / trueHoriz) * 160.0;
            float vis = smoothstep(fadeStart, fadeEnd, rowBelow);
            float4 horizonFadeColor = (!isOutdoor && isFog && floorUsedNormalLight)
                ? readPaletteColor(112u)
                : fogColor;
            color = lerp(horizonFadeColor, color, vis);
        }
    }
    else if (!isOutdoor && isFog && floorUsedNormalLight)
    {
        color = readPaletteColor(112u);
    }

    if (pc.hurtTint.w > 0.001)
        color.rgb = lerp(color.rgb, pc.hurtTint.rgb, saturate(pc.hurtTint.w));

    return float4(color.rgb, 1.0);
}
