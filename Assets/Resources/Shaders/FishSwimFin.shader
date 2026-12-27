// See-through fins for fish whose kit asks for them (FishModelLibrary.Entry.translucentFins): the
// same swimming bend and fin movement as FishSwim (FishSwimCore.cginc), drawn after the opaque
// bodies with the albedo's alpha as how much of the fin you can't see through. Light coming from
// behind a fin shines through it, so a backlit tail glows the way thin goldfish fins do.
// Fins are thin closed shells, so the back face is culled and the far side is drawn by its own faces.
Shader "FishBreeder/FishSwimFin"
{
    Properties
    {
        _Color ("Tint", Color) = (1,1,1,1)
        _MainTex ("Albedo (alpha = opacity)", 2D) = "white" {}
        [Normal] _BumpMap ("Normal Map", 2D) = "bump" {}
        _SmoothnessMap ("Smoothness Map (white = glossy)", 2D) = "white" {}
        _Glossiness ("Smoothness", Range(0,1)) = 0.6
        _TintStrength ("Gene Colour Strength", Range(0,1)) = 0
        _Opacity ("Opacity", Range(0,2)) = 1
        _Transmission ("Light Through", Range(0,2)) = 0.8
        [HideInInspector] _GeneColor ("Gene Colour", Color) = (1,1,1,1)
        [HideInInspector] _Tint ("Illness Tint", Color) = (1,1,1,1)
        [HideInInspector] _SwimAxis ("Body Axis (towards nose), w = nose position", Vector) = (0,0,1,0.5)
        [HideInInspector] _SwimSide ("Side Axis, w = body length", Vector) = (1,0,0,1)
        [HideInInspector] _SwimUp ("Up Axis, w = spine row (-1 = rest pose)", Vector) = (0,1,0,-1)
        [HideInInspector] _RestCenter ("Rest Centre", Vector) = (0,0,0,0)
        [HideInInspector] _FinMotion ("Mouth open, pectoral phase, pectoral swing, fin phase", Vector) = (0,0,0,0)
        [HideInInspector] _FinMotion2 ("Dorsal/ventral swing, tail flex, gill covers", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "DisableBatching"="True" }
        LOD 200
        ZWrite Off

        CGPROGRAM
        #pragma surface surf Fin vertex:vert alpha:fade
        #pragma target 3.0
        #pragma multi_compile_instancing
        #pragma instancing_options assumeuniformscaling
        #include "UnityPBSLighting.cginc"

        sampler2D _MainTex;
        sampler2D _BumpMap;
        sampler2D _SmoothnessMap;
        fixed4 _Color;
        half _Glossiness;
        half _TintStrength;
        half _Opacity;
        half _Transmission;

        #include "FishSwimCore.cginc"

        struct Input
        {
            float2 uv_MainTex;
        };

        // Standard lighting, plus the light that passes through the thin fin from behind it.
        inline half4 LightingFin(SurfaceOutputStandard s, half3 viewDir, UnityGI gi)
        {
            half4 c = LightingStandard(s, viewDir, gi);
            half3 l = gi.light.dir;
            half behind = saturate(dot(-s.Normal, l));
            half towardsEye = pow(saturate(dot(viewDir, -l)), 2.0);
            c.rgb += s.Albedo * gi.light.color * _Transmission * (0.35 * behind + 0.65 * towardsEye * behind + 0.15);
            return c;
        }

        inline void LightingFin_GI(SurfaceOutputStandard s, UnityGIInput data, inout UnityGI gi)
        {
            LightingStandard_GI(s, data, gi);
        }

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            fixed4 gene = UNITY_ACCESS_INSTANCED_PROP(Props, _GeneColor);
            fixed4 tint = UNITY_ACCESS_INSTANCED_PROP(Props, _Tint);
            fixed4 tex = tex2D(_MainTex, IN.uv_MainTex);
            fixed4 c = tex * _Color * lerp(fixed4(1,1,1,1), gene, _TintStrength) * tint;
            o.Albedo = c.rgb;
            o.Normal = UnpackNormal(tex2D(_BumpMap, IN.uv_MainTex));
            o.Metallic = 0;
            o.Smoothness = _Glossiness * tex2D(_SmoothnessMap, IN.uv_MainTex).r;
            o.Alpha = saturate(tex.a * _Opacity);
        }
        ENDCG
    }
    FallBack Off
}
