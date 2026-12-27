// Swimming fish for the Built-in Render Pipeline (the bend itself is in FishSwimCore.cginc).
// The mesh is bent along a procedural spine computed every frame by SwimSpine (C#):
// the spine follows the path the head has travelled, so the body curves through turns,
// and carries a carangiform body wave (small head sway, large tail sweep) and a tail twist.
// Each vertex is mapped from its rest position onto the spine, normals included, so any
// static fish mesh (e.g. from Meshy) swims without a skeleton.
// Spines live in one float texture (SpineAtlas), a row per fish, and everything that differs
// between fish is an instanced property, so all fish sharing a mesh and material are drawn
// together with GPU instancing.
Shader "FishBreeder/FishSwim"
{
    Properties
    {
        _Color ("Tint", Color) = (1,1,1,1)
        _MainTex ("Albedo", 2D) = "white" {}
        [Normal] _BumpMap ("Normal Map", 2D) = "bump" {}
        _SmoothnessMap ("Smoothness Map (white = glossy)", 2D) = "white" {}
        _Glossiness ("Smoothness", Range(0,1)) = 0.6
        _TintStrength ("Gene Colour Strength", Range(0,1)) = 0
        // Per fish (instanced, set from a MaterialPropertyBlock):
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
        // No batching: batched meshes arrive pre-transformed to world space, and the spine
        // bends object-space vertices, so small batched parts (fins) were flung across the room.
        // GPU instancing keeps each fish's own object space, so it is fine.
        Tags { "RenderType"="Opaque" "DisableBatching"="True" }
        LOD 200

        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows vertex:vert addshadow
        #pragma target 3.0
        #pragma multi_compile_instancing
        #pragma instancing_options assumeuniformscaling

        sampler2D _MainTex;
        sampler2D _BumpMap;
        sampler2D _SmoothnessMap;
        fixed4 _Color;
        half _Glossiness;
        half _TintStrength;

        #include "FishSwimCore.cginc"

        struct Input
        {
            float2 uv_MainTex;
        };

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            fixed4 gene = UNITY_ACCESS_INSTANCED_PROP(Props, _GeneColor);
            fixed4 tint = UNITY_ACCESS_INSTANCED_PROP(Props, _Tint);
            fixed4 c = tex2D(_MainTex, IN.uv_MainTex) * _Color * lerp(fixed4(1,1,1,1), gene, _TintStrength) * tint;
            o.Albedo = c.rgb;
            o.Normal = UnpackNormal(tex2D(_BumpMap, IN.uv_MainTex));
            o.Metallic = 0;
            o.Smoothness = _Glossiness * tex2D(_SmoothnessMap, IN.uv_MainTex).r;
            o.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
