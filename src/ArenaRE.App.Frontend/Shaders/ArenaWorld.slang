struct GpuTexInfo
{
    uint offset;
    uint width;
    uint height;
    uint flags;
};

struct GpuPointLight
{
    float x;
    float z;
    float radius;
    float pad;
};

[[vk::binding(0, 0)]] StructuredBuffer<uint> texelPool;
[[vk::binding(1, 0)]] StructuredBuffer<GpuTexInfo> texTable;
[[vk::binding(2, 0)]] StructuredBuffer<uint> lightTable;
[[vk::binding(3, 0)]] StructuredBuffer<uint> paletteData;
[[vk::binding(4, 0)]] StructuredBuffer<GpuPointLight> pointLights;

struct PushConstants
{
    column_major float4x4 viewProj;
    float4 camPosAndMaxDist;
    float4 lightParams;
    uint4 renderFlags;
    float4 hurtTint;
};

[[vk::push_constant]]
PushConstants pc;

struct VsIn
{
    [[vk::location(0)]] float3 worldPos : POSITION;
    [[vk::location(1)]] float2 texCoord : TEXCOORD0;
    [[vk::location(2)]] float2 normalXZ : TEXCOORD1;
    [[vk::location(3)]] uint texId : TEXCOORD2;
    [[vk::location(4)]] uint flags : TEXCOORD3;
};

struct VsOut
{
    float4 position : SV_Position;
    float3 worldPos : TEXCOORD0;
    float2 uv : TEXCOORD1;
    nointerpolation float2 normalXZ : TEXCOORD2;
    nointerpolation uint texId : TEXCOORD3;
    nointerpolation uint flags : TEXCOORD4;
    float4 clipPos : TEXCOORD5;
    noperspective float classicShade : TEXCOORD6;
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
    uint linearIdx = min(row, 30u) * 256u + (index & 255u);
    uint word = lightTable[linearIdx >> 2u];
    return (word >> ((linearIdx & 3u) * 8u)) & 255u;
}

uint readFogGridByte(uint idx)
{
    uint linearIdx = 8192u + min(idx, 999u);
    uint word = lightTable[linearIdx >> 2u];
    return (word >> ((linearIdx & 3u) * 8u)) & 255u;
}

float sampleClassicFogGridRow(float4 clipPos)
{
    float2 ndc = clipPos.xy / max(abs(clipPos.w), 0.0001);
    float2 suv = saturate(float2(ndc.x * 0.5 + 0.5, 0.5 - ndc.y * 0.5));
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

int wrapCoord(int value, int size)
{
    int m = value % size;
    return m < 0 ? m + size : m;
}

bool passBayerDissolve(float2 fragPos, uint frameThreshold)
{
    static const uint bayer[16] =
    {
        0u, 8u, 2u, 10u,
        12u, 4u, 14u, 6u,
        3u, 11u, 1u, 9u,
        15u, 7u, 13u, 5u,
    };
    uint2 cell = (uint2(fragPos) >> 1u) & 3u;
    return bayer[(cell.y << 2u) | cell.x] <= frameThreshold;
}

float arenaOctDist(float2 delta)
{
    float2 ad = abs(delta);
    return max(ad.x, ad.y) + 0.25 * min(ad.x, ad.y);
}

float evaluateWorldShadeRow(float2 posXZ, float2 normalXZ)
{
    float lightRowLimit = pc.lightParams.x;
    float penalty = pc.lightParams.y;
    float darkRow = pc.lightParams.z;
    uint count = pc.renderFlags.x & 255u;
    bool hasNormal = dot(normalXZ, normalXZ) > 0.25;
    bool isIndoorFogFloor = !hasNormal && (pc.renderFlags.w & 3u) == 2u;
    float bestRow = hasNormal ? lightRowLimit : darkRow;

    for (uint i = 0u; i < count; i++)
    {
        GpuPointLight light = pointLights[i];
        float radius = (isIndoorFogFloor && i == 0u) ? min(light.radius, 320.0) : light.radius;
        float2 delta = float2(light.x, light.z) - posXZ;
        float dist = arenaOctDist(delta);

        if (dist >= radius)
            continue;

        float halfR = max(floor(radius * 0.5), 1.0);
        float step = max(floor(halfR / 13.0), 1.0);
        float row = dist < halfR
            ? 0.0
            : (hasNormal ? ((dist - halfR) / step) + 0.5 : ((dist - halfR) * 13.0) / halfR);

        if (hasNormal)
        {
            float facing = dot(delta, normalXZ);
            float behind = saturate((-facing + 6.0) / 10.0);
            row = min(darkRow, row + penalty * behind);
        }

        bestRow = min(bestRow, row);
    }

    float finalRow = bestRow >= lightRowLimit ? darkRow : bestRow;

    if (hasNormal && finalRow < darkRow)
    {
        float camDist = length(posXZ - pc.camPosAndMaxDist.xz);
        float ditherBias = 0.625 * (1.0 - smoothstep(224.0, 320.0, camDist));
        finalRow = min(darkRow, finalRow + ditherBias);
    }

    return clamp(finalRow, 0.0, hasNormal ? 14.0 : 13.0);
}

float sampleFogNoiseBilinear(uint noiseTexId, float2 uvTexels)
{
    GpuTexInfo info = texTable[noiseTexId];
    int w = max(int(info.width), 1);
    int h = max(int(info.height), 1);
    float2 f = floor(uvTexels);
    float2 t = uvTexels - f;
    int x0 = wrapCoord(int(f.x), w);
    int y0 = wrapCoord(int(f.y), h);
    int x1 = wrapCoord(x0 + 1, w);
    int y1 = wrapCoord(y0 + 1, h);
    float v00 = float(readTexelByte(info, x0, y0)) / 255.0;
    float v10 = float(readTexelByte(info, x1, y0)) / 255.0;
    float v01 = float(readTexelByte(info, x0, y1)) / 255.0;
    float v11 = float(readTexelByte(info, x1, y1)) / 255.0;
    return lerp(lerp(v00, v10, t.x), lerp(v01, v11, t.x), t.y);
}

float interleavedGradientNoise(float2 xy)
{
    return frac(52.9829189 * frac(dot(xy, float2(0.06711056, 0.00583715))));
}

float evaluateVolumetricFog(float3 camPos, float3 surfPos, float2 fragXY, bool isHorizontal)
{
    uint noiseTexId = (pc.renderFlags.x >> 8u) & 0x1FFFu;

    if (noiseTexId == 0u)
        return 0.0;

    float3 ray = surfPos - camPos;
    float rayLen = max(length(ray), 1.0);
    float nearFade = isHorizontal
        ? (0.30 + 0.70 * smoothstep(30.0, 260.0, rayLen))
        : (0.62 + 0.38 * saturate(rayLen / 180.0));
    float totalDist = clamp(rayLen, 48.0, 768.0);
    float3 dir = ray / rayLen;
    float2 scroll = float2(
        float((pc.renderFlags.y >> 8u) & 0xFFFu),
        float((pc.renderFlags.y >> 20u) & 0xFFFu)) * 2.0;
    const int steps = 8;
    float stepLen = totalDist / float(steps);
    float jitter = interleavedGradientNoise(fragXY);
    float opticalDepth = 0.0;

    for (int i = 0; i < steps; i++)
    {
        float t = (float(i) + jitter) * stepLen;
        float3 p = camPos + dir * t;
        float groundW = exp(-max(p.y, 0.0) / 48.0);
        float airW = exp(-max(p.y - 12.0, 0.0) / 130.0);
        float nGround = sampleFogNoiseBilinear(noiseTexId, (p.xz + scroll * 1.4) * (1.0 / 8.0));
        float nAir = sampleFogNoiseBilinear(
            noiseTexId, (p.xz * 0.55 + float2(-scroll.y * 0.75, scroll.x * 0.6)) * (1.0 / 14.0));
        float wispGround = pow(smoothstep(0.22, 0.86, nGround), 1.25);
        float wispAir = pow(smoothstep(0.24, 0.88, nAir), 1.2);
        float density = 0.0024 * wispGround * groundW + 0.0014 * wispAir * airW + 0.00055;
        opticalDepth += density * stepLen;
    }

    float nVeil = sampleFogNoiseBilinear(noiseTexId, (surfPos.xz * 0.35 + scroll * 1.1) * (1.0 / 8.0));
    float baseVeil = isHorizontal
        ? (0.24 + 0.28 * smoothstep(0.14, 0.88, nVeil)) * nearFade
        : (0.30 + 0.32 * smoothstep(0.14, 0.88, nVeil)) * nearFade;
    float volT = (1.0 - exp(-opticalDepth)) * nearFade;
    return clamp(max(volT, baseVeil), 0.0, 0.74);
}

[shader("vertex")]
VsOut vertexMain(VsIn input)
{
    VsOut output;
    output.position = mul(pc.viewProj, float4(input.worldPos, 1.0));
    output.clipPos = output.position;

    if ((input.flags & 32u) != 0u)
        output.position.z = output.position.w * 0.99999;

    output.worldPos = input.worldPos;
    output.uv = input.texCoord;
    output.normalXZ = input.normalXZ;
    output.texId = input.texId;
    output.flags = input.flags;
    output.classicShade = float((input.flags >> 8u) & 15u);
    return output;
}

[shader("fragment")]
float4 fragmentMain(VsOut input) : SV_Target
{
    if ((input.flags & 8u) != 0u)
    {
        uint dissolveFrame = (input.flags >> 16u) & 255u;
        if (!passBayerDissolve(input.position.xy, dissolveFrame))
            discard;
    }

    GpuTexInfo info = texTable[input.texId];
    int texW = max(int(info.width), 1);
    int texH = max(int(info.height), 1);
    int rawTx = int(floor(input.uv.x));
    int tx = ((input.flags & (1u << 24u)) != 0u && (rawTx < 0 || rawTx >= texW))
        ? (texW - 1)
        : wrapCoord(rawTx, texW);
    int ty = (input.flags & 16u) != 0u
        ? clamp(int(floor(input.uv.y)), 0, texH - 1)
        : wrapCoord(int(floor(input.uv.y)), texH);

    uint texel = readTexelByte(info, tx, ty);

    if ((input.flags & 1u) != 0u && texel == 0u)
        discard;

    bool isHorizontal = dot(input.normalXZ, input.normalXZ) < 0.01;
    bool floorUsesNormal = isHorizontal && (pc.renderFlags.w & 8u) != 0u;
    bool isFogOverlay = (pc.renderFlags.w & 4u) != 0u;
    bool useClassicFogGrid = (pc.renderFlags.w & 16u) != 0u;
    float viewDist = length(input.worldPos.xz - pc.camPosAndMaxDist.xz);
    float fogStart = pc.lightParams.w;
    float maxDist = pc.camPosAndMaxDist.w;
    float distFogT = (maxDist > fogStart && viewDist > fogStart)
        ? saturate((viewDist - fogStart) / max(maxDist - fogStart, 1.0))
        : 0.0;
    float volT = (isFogOverlay && !useClassicFogGrid)
        ? evaluateVolumetricFog(pc.camPosAndMaxDist.xyz, input.worldPos, input.position.xy, isHorizontal)
        : 0.0;

    float4 color;

    if (isFogOverlay && useClassicFogGrid)
    {
        uint litIdx = texel;

        if ((input.flags & 2u) == 0u)
        {
            if ((input.flags & 4u) != 0u)
            {
                uint fixedRow = (input.flags >> 8u) & 255u;
                litIdx = readLightByte(fixedRow, texel);
            }
            else if (pc.renderFlags.z == 0u)
            {
                if ((input.flags & 64u) != 0u)
                {
                    bool isNearSpan = (input.flags & 4096u) != 0u;
                    float cs = clamp(input.classicShade, 0.0, 14.0);
                    float avgRow = (cs <= 0.001 && !isNearSpan) ? 0.0 : min(cs + (isNearSpan ? 0.5 : 0.25), 13.0);
                    litIdx = readLightByte(min(uint(round(avgRow)), 14u), texel);
                }
                else
                {
                    float baseRow = evaluateWorldShadeRow(input.worldPos.xz, input.normalXZ);
                    litIdx = readLightByte(min(uint(round(baseRow)), 14u), texel);
                }
            }
        }

        float fogRow = sampleClassicFogGridRow(input.clipPos);
        uint fr0 = min(uint(floor(fogRow)), 13u);
        uint fr1 = min(fr0 + 1u, 13u);
        float ffrac = fogRow - float(fr0);
        float4 c0 = readPaletteColor(readLightByte(fr0, litIdx));
        float4 c1 = readPaletteColor(readLightByte(fr1, litIdx));
        color = lerp(c0, c1, ffrac);
    }
    else if ((input.flags & 2u) != 0u)
    {
        color = readPaletteColor(texel);
    }
    else if ((input.flags & 4u) != 0u)
    {
        uint fixedRow = (input.flags >> 8u) & 255u;
        color = readPaletteColor(readLightByte(fixedRow, texel));
    }
    else if (isFogOverlay)
    {
        float baseRow = pc.renderFlags.z != 0u ? 0.0 : evaluateWorldShadeRow(input.worldPos.xz, input.normalXZ);
        float combinedT = 1.0 - (1.0 - volT) * (1.0 - distFogT * distFogT);
        float foggedRow = clamp(baseRow + combinedT * (13.0 - baseRow), 0.0, 13.0);
        uint r0 = min(uint(floor(foggedRow)), 13u);
        uint r1 = min(r0 + 1u, 13u);
        float frac = foggedRow - float(r0);
        float4 c0 = readPaletteColor(readLightByte(r0, texel));
        float4 c1 = readPaletteColor(readLightByte(r1, texel));
        color = lerp(c0, c1, frac);
    }
    else if (pc.renderFlags.z != 0u)
    {
        color = readPaletteColor(texel);
    }
    else if ((input.flags & 64u) != 0u)
    {
        bool isNearSpan = (input.flags & 4096u) != 0u;
        float cs = clamp(input.classicShade, 0.0, 14.0);
        uint rA;
        uint rB;

        if (cs >= 13.0)
        {
            rA = min(uint(floor(cs)), 14u);
            rB = rA;
        }
        else if (cs <= 0.001 && !isNearSpan)
        {
            rA = 0u;
            rB = 0u;
        }
        else
        {
            rA = min(uint(floor(cs)), 13u);
            rB = min(uint(floor(cs + 1.25)), 13u);
        }

        float4 cA = readPaletteColor(readLightByte(rA, texel));
        float4 cB = readPaletteColor(readLightByte(rB, texel));
        color = 0.5 * (cA + cB);
    }
    else
    {
        float2 lightPosXZ = input.worldPos.xz;

        if ((input.flags & 128u) != 0u)
        {
            float lightScale = float((input.flags >> 8u) & 255u) / 255.0;
            lightPosXZ = pc.camPosAndMaxDist.xz + (input.worldPos.xz - pc.camPosAndMaxDist.xz) * lightScale;
        }

        float shadeRow = evaluateWorldShadeRow(lightPosXZ, input.normalXZ);
        uint rowBase = floorUsesNormal ? 16u : 0u;
        uint r0 = min(uint(floor(shadeRow)), 14u);
        uint r1 = min(r0 + 1u, 14u);
        float frac = shadeRow - float(r0);
        float4 c0 = readPaletteColor(readLightByte(rowBase + r0, texel));
        float4 c1 = readPaletteColor(readLightByte(rowBase + r1, texel));
        color = lerp(c0, c1, frac);

        if (!isHorizontal && shadeRow > 13.0)
        {
            float4 fogColor = readPaletteColor(pc.renderFlags.y & 255u);
            color = lerp(color, fogColor, saturate(shadeRow - 13.0));
        }
    }

    if (!isFogOverlay && distFogT > 0.0)
    {
        float4 fogColor = floorUsesNormal
            ? readPaletteColor(112u)
            : readPaletteColor(pc.renderFlags.y & 255u);
        color = lerp(color, fogColor, distFogT * distFogT);
    }

    if (pc.hurtTint.w > 0.001)
        color.rgb = lerp(color.rgb, pc.hurtTint.rgb, saturate(pc.hurtTint.w));

    return float4(color.rgb, 1.0);
}
