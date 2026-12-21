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

float4 readPaletteColor(uint index)
{
    uint packed = paletteData[index & 255u];
    return float4(
        float(packed & 255u) / 255.0,
        float((packed >> 8u) & 255u) / 255.0,
        float((packed >> 16u) & 255u) / 255.0,
        1.0);
}

int wrapCoord(int value, int size)
{
    int m = value % size;
    return m < 0 ? m + size : m;
}

float4 sampleChasmColor(GpuTexInfo info, int tx, int ty, uint shadeRow)
{
    uint texel = readTexelByte(info, tx, ty);
    uint shadedIdx = (shadeRow > 0u && shadeRow < 15u) ? readLightByte(shadeRow, texel) : texel;
    return readPaletteColor(shadedIdx);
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
    uint chasmTexId = (packedMeta >> 8u) & 0xFFFu;
    uint chasmShadeRow = (packedMeta >> 20u) & 0xFFu;
    uint ditherTexId = pc.paletteParams.y;

    float sinPitch = pc.pitchParams.x;
    float cosPitch = pc.pitchParams.y;
    float focalY = max(pc.pitchParams.z, 0.01);
    float equivUvY = input.uv.y;

    if (abs(sinPitch) > 0.00001)
    {
        float ny = (1.0 - 2.0 * input.uv.y) / focalY;
        float worldY = ny * cosPitch + sinPitch;
        float worldHoriz = cosPitch - ny * sinPitch;
        equivUvY = worldHoriz <= 0.0001
            ? (worldY >= 0.0 ? 0.0 : 2.0)
            : (0.5 - 0.5 * focalY * (worldY / worldHoriz));
    }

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
    else if (chasmTexId != 0u)
    {
        GpuTexInfo info = texTable[chasmTexId];
        int texW = max(int(info.width), 1);
        int texH = max(int(info.height), 1);
        float classicRow = (equivUvY - horizonY) * 147.0;
        float focalX = max(pc.chasmViewParams.x, 0.01);
        float uClassic = (input.uv.x - 0.5) / focalX + 0.5;
        int rawX = int(floor(uClassic * float(texW) + pc.chasmViewParams.y));
        int overlap = min(32, texW / 4);
        int period = max(texW - overlap, 1);
        int mx = wrapCoord(rawX, period);
        int ty = clamp(int(floor(classicRow)), 0, texH - 1);
        color = sampleChasmColor(info, mx, ty, chasmShadeRow);
        if (mx < overlap)
        {
            float blend = float(mx) / float(overlap);
            float4 tailColor = sampleChasmColor(info, mx + period, ty, chasmShadeRow);
            color = lerp(tailColor, color, blend);
        }

        float fadeEnd = pc.chasmViewParams.w;
        if (fadeEnd > 0.01)
        {
            float fadeStart = pc.chasmViewParams.z;
            float vis = smoothstep(fadeStart, fadeEnd, classicRow);
            color = lerp(fogColor, color, vis);
        }
    }

    if (pc.hurtTint.w > 0.001)
        color.rgb = lerp(color.rgb, pc.hurtTint.rgb, saturate(pc.hurtTint.w));

    return float4(color.rgb, 1.0);
}
