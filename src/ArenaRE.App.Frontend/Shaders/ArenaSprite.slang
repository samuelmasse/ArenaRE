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
    [[vk::location(2)]] float2 worldCenterXZ : TEXCOORD1;
    [[vk::location(3)]] uint texId : TEXCOORD2;
    [[vk::location(4)]] uint flags : TEXCOORD3;
};

struct VsOut
{
    float4 position : SV_Position;
    float2 uv : TEXCOORD0;
    nointerpolation float2 worldCenterXZ : TEXCOORD1;
    nointerpolation uint texId : TEXCOORD2;
    nointerpolation uint flags : TEXCOORD3;
};

uint readTexelByte(GpuTexInfo info, int tx, int ty)
{
    uint linearIdx = info.offset + uint(ty) * info.width + uint(tx);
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

float evaluateSpriteShadeRow(float2 posXZ)
{
    float bestRow = pc.lightParams.x;
    uint count = pc.renderFlags.x;

    for (uint i = 0u; i < count; i++)
    {
        GpuPointLight light = pointLights[i];
        float2 delta = float2(light.x, light.z) - posXZ;
        float dist = length(delta);

        if (dist >= light.radius)
            continue;

        float halfR = max(light.radius * 0.5, 1.0);
        float row = dist <= halfR ? 0.0 : ((dist - halfR) / halfR) * 13.0;
        bestRow = min(bestRow, row);
    }

    return clamp(bestRow, 0.0, 14.0);
}

[shader("vertex")]
VsOut vertexMain(VsIn input)
{
    VsOut output;
    output.position = mul(pc.viewProj, float4(input.worldPos, 1.0));
    output.uv = input.texCoord;
    output.worldCenterXZ = input.worldCenterXZ;
    output.texId = input.texId;
    output.flags = input.flags;
    return output;
}

[shader("fragment")]
float4 fragmentMain(VsOut input) : SV_Target
{
    uint texel;

    if ((input.flags & 16u) != 0u)
    {
        texel = (input.flags >> 16u) & 255u;
    }
    else
    {
        GpuTexInfo info = texTable[input.texId];
        int tx = int(floor(input.uv.x));
        int ty = int(floor(input.uv.y));

        if (tx < 0 || tx >= int(info.width) || ty < 0 || ty >= int(info.height))
            discard;

        texel = readTexelByte(info, tx, ty);

        if (texel == 0u)
            discard;
    }

    float4 color;

    if ((input.flags & 1u) != 0u)
    {
        color = readPaletteColor(texel);
    }
    else if ((input.flags & 4u) != 0u)
    {
        uint fixedRow = (input.flags >> 8u) & 255u;
        color = readPaletteColor(readLightByte(fixedRow, texel));
    }
    else if (pc.renderFlags.z != 0u)
    {
        color = readPaletteColor(texel);
    }
    else
    {
        float shadeRow = evaluateSpriteShadeRow(input.worldCenterXZ);
        uint r0 = min(uint(floor(shadeRow)), 14u);
        uint r1 = min(r0 + 1u, 14u);
        float frac = shadeRow - float(r0);
        float4 c0 = readPaletteColor(readLightByte(r0, texel));
        float4 c1 = readPaletteColor(readLightByte(r1, texel));
        color = lerp(c0, c1, frac);

        if (shadeRow > 13.0)
        {
            float4 fogColor = readPaletteColor(pc.renderFlags.y);
            color = lerp(color, fogColor, saturate(shadeRow - 13.0));
        }
    }

    if ((input.flags & 8u) == 0u)
    {
        float viewDist = length(input.worldCenterXZ - pc.camPosAndMaxDist.xz);
        float fogStart = pc.lightParams.w;
        float maxDist = pc.camPosAndMaxDist.w;

        if (maxDist > fogStart && viewDist > fogStart)
        {
            float fogT = saturate((viewDist - fogStart) / max(maxDist - fogStart, 1.0));
            float4 fogColor = readPaletteColor(pc.renderFlags.y);
            color = lerp(color, fogColor, fogT * fogT);
        }
    }

    if (pc.hurtTint.w > 0.001)
        color.rgb = lerp(color.rgb, pc.hurtTint.rgb, saturate(pc.hurtTint.w));

    float alpha = (input.flags & 2u) != 0u ? 0.52 : 1.0;
    return float4(color.rgb, alpha);
}
