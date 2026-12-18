[[vk::binding(0, 0)]]
Texture2D<float4> overlayImage;

struct OverlayPush
{
    float4 destRect;
    uint2 overlaySize;
    float hudTopFrac;
    uint flags;
    float4 wingTint;
};

[[vk::push_constant]]
ConstantBuffer<OverlayPush> push;

struct VsOut
{
    float4 position : SV_Position;
    float2 uv : TEXCOORD0;
};

[shader("vertex")]
VsOut vertexMain(uint vertexId : SV_VertexID)
{
    float2 uv = float2((vertexId & 1u) << 1, vertexId & 2u);
    VsOut output;
    output.position = float4(uv * 2.0 - 1.0, 0.0, 1.0);
    output.uv = uv;
    return output;
}

[shader("fragment")]
float4 fragmentMain(VsOut input) : SV_Target
{
    float2 uv = input.uv;
    bool inX = uv.x >= push.destRect.x && uv.x < push.destRect.z;
    bool inY = uv.y >= push.destRect.y && uv.y < push.destRect.w;

    if (inX && inY)
    {
        float2 localUv = (uv - push.destRect.xy) / max(push.destRect.zw - push.destRect.xy, float2(0.0001, 0.0001));
        uint2 texel = min(uint2(localUv * float2(push.overlaySize)), push.overlaySize - uint2(1u, 1u));
        float4 sample = overlayImage.Load(int3(int2(texel), 0));

        if (sample.a < 0.5)
            discard;

        return sample;
    }

    if ((push.flags & 1u) != 0u && inY)
    {
        float localY = (uv.y - push.destRect.y) / max(push.destRect.w - push.destRect.y, 0.0001);

        if (localY >= push.hudTopFrac)
        {
            float hudLocalY = saturate((localY - push.hudTopFrac) / max(1.0 - push.hudTopFrac, 0.001));
            float distFromCenter = uv.x < push.destRect.x ? (push.destRect.x - uv.x) : (uv.x - push.destRect.z);
            float edgeFade = saturate(1.0 - distFromCenter * 2.2);
            float borderLine = hudLocalY < 0.035 ? 1.35 : (hudLocalY < 0.07 ? 0.65 : 1.0);
            float seamBoost = distFromCenter < 0.003 ? 1.3 : 1.0;
            uint2 px = uint2(input.position.xy);
            float grain = (float(((px.x * 13u + px.y * 29u) ^ (px.x >> 1u)) & 15u) / 15.0 - 0.5) * 0.04;
            float3 baseCol = push.wingTint.rgb * (0.45 + 0.55 * edgeFade) * borderLine * seamBoost + grain;
            return float4(saturate(baseCol), 1.0);
        }
    }

    discard;
    return float4(0.0, 0.0, 0.0, 0.0);
}
