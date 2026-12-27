// Shared by FishSwim.shader (bodies) and FishSwimFin.shader (see-through fins): the per-fish
// instanced properties, the mouth and fin movement and the bend along the spine.
#ifndef FISH_SWIM_CORE_INCLUDED
#define FISH_SWIM_CORE_INCLUDED

// Must match SwimSpine.SampleCount.
#define SPINE_SAMPLES 16

sampler2D _SpineTex;
float4 _SpineTexSize; // 1/width, 1/height, width, height

UNITY_INSTANCING_BUFFER_START(Props)
    UNITY_DEFINE_INSTANCED_PROP(float4, _GeneColor)
    UNITY_DEFINE_INSTANCED_PROP(float4, _Tint)
    UNITY_DEFINE_INSTANCED_PROP(float4, _SwimAxis)
    UNITY_DEFINE_INSTANCED_PROP(float4, _SwimSide)
    UNITY_DEFINE_INSTANCED_PROP(float4, _SwimUp)
    UNITY_DEFINE_INSTANCED_PROP(float4, _RestCenter)
    UNITY_DEFINE_INSTANCED_PROP(float4, _FinMotion)
    UNITY_DEFINE_INSTANCED_PROP(float4, _FinMotion2)
UNITY_INSTANCING_BUFFER_END(Props)

// Texel 4 * sample + k of the fish's row: k = 0 position, 1 forward, 2 side, 3 up.
float4 Spine(float row, float texel)
{
    return tex2Dlod(_SpineTex, float4((texel + 0.5) * _SpineTexSize.x, (row + 0.5) * _SpineTexSize.y, 0, 0));
}

// Mouth and fins (FishFinMotion): uv3.xyz is how far a vertex moves at full swing, uv3.w its
// motion (1 mouth, 2 pectorals, 3 dorsal/ventral, 4 tail, 5 gill covers) plus 0.9 * its lag.
// Fish without the channel, or whose motion is all zero, are left as they are.
void FinMotion(inout appdata_full v)
{
    float4 m = v.texcoord3;
    if (m.w < 0.5) return;
    float4 a = UNITY_ACCESS_INSTANCED_PROP(Props, _FinMotion);
    float4 b = UNITY_ACCESS_INSTANCED_PROP(Props, _FinMotion2);
    float channel = floor(m.w);
    float lag = frac(m.w) / 0.9 * 6.2831853;
    float k = channel < 1.5 ? a.x
        : channel < 2.5 ? a.z * (0.5 + 0.5 * sin(a.y - lag))
        : channel < 3.5 ? b.x * sin(a.w - lag)
        : channel < 4.5 ? b.y * sin(a.w - lag)
        : b.z;
    v.vertex.xyz += m.xyz * k;
}

void vert(inout appdata_full v)
{
    UNITY_SETUP_INSTANCE_ID(v);
    FinMotion(v);
    float4 axis4 = UNITY_ACCESS_INSTANCED_PROP(Props, _SwimAxis);
    float4 side4 = UNITY_ACCESS_INSTANCED_PROP(Props, _SwimSide);
    float4 up4 = UNITY_ACCESS_INSTANCED_PROP(Props, _SwimUp);
    float row = up4.w;
    if (row < 0) return;

    float3 axis = axis4.xyz;
    float3 side = side4.xyz;
    float3 up = up4.xyz;

    // Rest coordinates: distance along the body, and offset across it.
    float3 c = v.vertex.xyz - UNITY_ACCESS_INSTANCED_PROP(Props, _RestCenter).xyz;
    float along = dot(c, axis);
    float acrossSide = dot(c, side);
    float acrossUp = dot(c, up);

    float t = saturate((axis4.w - along) / max(side4.w, 1e-5)); // 0 nose, 1 tail tip
    float f = t * (SPINE_SAMPLES - 1);
    float i0 = min(floor(f), SPINE_SAMPLES - 2);
    float w = f - i0;
    float a = i0 * 4;
    float b = a + 4;

    float3 P = lerp(Spine(row, a).xyz, Spine(row, b).xyz, w);
    float3 F = normalize(lerp(Spine(row, a + 1).xyz, Spine(row, b + 1).xyz, w));
    float3 S = normalize(lerp(Spine(row, a + 2).xyz, Spine(row, b + 2).xyz, w));
    float3 U = normalize(lerp(Spine(row, a + 3).xyz, Spine(row, b + 3).xyz, w));

    v.vertex.xyz = P + S * acrossSide + U * acrossUp;

    float3 n = v.normal;
    v.normal = normalize(S * dot(n, side) + U * dot(n, up) + F * dot(n, axis));
    float3 tg = v.tangent.xyz;
    v.tangent.xyz = S * dot(tg, side) + U * dot(tg, up) + F * dot(tg, axis);
}

#endif
