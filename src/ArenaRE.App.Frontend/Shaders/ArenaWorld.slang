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

float evaluateWorldShadeRow(float2 posXZ, float2 normalXZ)
{
    float bestRow = pc.lightParams.x;
    float penalty = pc.lightParams.y;
    float darkRow = pc.lightParams.z;
    uint count = pc.renderFlags.x;
    bool hasNormal = dot(normalXZ, normalXZ) > 0.25;

    for (uint i = 0u; i < count; i++)
    {
        GpuPointLight light = pointLights[i];
        float2 delta = float2(light.x, light.z) - posXZ;
        float dist = length(delta);

        if (dist >= light.radius)
            continue;

        float halfR = max(light.radius * 0.5, 1.0);
        float row = dist <= halfR ? 0.0 : ((dist - halfR) / halfR) * 13.0;

        if (hasNormal)
        {
            float facing = dot(delta, normalXZ);
            float behind = saturate((-facing + 2.0) / 10.0);
            row = min(darkRow, row + penalty * behind);
        }

        bestRow = min(bestRow, row);
    }

    return clamp(bestRow, 0.0, 14.0);
}

[shader("vertex")]
VsOut vertexMain(VsIn input)
{
    VsOut output;
    output.position = mul(pc.viewProj, float4(input.worldPos, 1.0));
    output.worldPos = input.worldPos;
    output.uv = input.texCoord;
    output.normalXZ = input.normalXZ;
    output.texId = input.texId;
    output.flags = input.flags;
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
    int tx = wrapCoord(int(floor(input.uv.x)), texW);
    int ty = (input.flags & 16u) != 0u
        ? clamp(int(floor(input.uv.y)), 0, texH - 1)
        : wrapCoord(int(floor(input.uv.y)), texH);

    uint texel = readTexelByte(info, tx, ty);

    if ((input.flags & 1u) != 0u && texel == 0u)
        discard;

    float4 color;

    if ((input.flags & 2u) != 0u)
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
        float shadeRow = evaluateWorldShadeRow(input.worldPos.xz, input.normalXZ);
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

    float viewDist = length(input.worldPos.xz - pc.camPosAndMaxDist.xz);
    float fogStart = pc.lightParams.w;
    float maxDist = pc.camPosAndMaxDist.w;

    if (maxDist > fogStart && viewDist > fogStart)
    {
        float fogT = saturate((viewDist - fogStart) / max(maxDist - fogStart, 1.0));
        float4 fogColor = readPaletteColor(pc.renderFlags.y);
        color = lerp(color, fogColor, fogT * fogT);
    }

    if (pc.hurtTint.w > 0.001)
        color.rgb = lerp(color.rgb, pc.hurtTint.rgb, saturate(pc.hurtTint.w));

    return float4(color.rgb, 1.0);
}
