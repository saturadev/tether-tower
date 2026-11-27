// Tether Tower: simple neon shader. HDR colour (for bloom), optional fake lambert + rim,
// optional vertex colour and soft round/strip alpha for particles and trails. No keywords.
Shader "Tether/Neon"
{
    Properties
    {
        [HDR] _Color ("Color", Color) = (1,1,1,1)
        _Lit ("Lit", Range(0,1)) = 0
        _Rim ("Rim", Range(0,4)) = 0
        [HDR] _RimColor ("Rim Color", Color) = (0.4,0.9,1,1)
        _UseVC ("Use Vertex Color", Float) = 0
        _Soft ("Soft (0 none, 1 disc, 2 strip)", Float) = 0
        [Enum(UnityEngine.Rendering.BlendMode)] _Src ("Src", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _Dst ("Dst", Float) = 0
        _ZW ("ZWrite", Float) = 1
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForward" }
            Blend [_Src] [_Dst]
            ZWrite [_ZW]
            Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color; half _Lit; half _Rim; half4 _RimColor; half _UseVC; half _Soft;
            CBUFFER_END
            struct A { float4 pos : POSITION; float3 n : NORMAL; half4 col : COLOR; float2 uv : TEXCOORD0; };
            struct V { float4 pos : SV_POSITION; float3 n : TEXCOORD0; float3 wp : TEXCOORD1; half4 col : COLOR; float2 uv : TEXCOORD2; };
            V vert (A i)
            {
                V o;
                o.wp = TransformObjectToWorld(i.pos.xyz);
                o.pos = TransformWorldToHClip(o.wp);
                o.n = TransformObjectToWorldNormal(i.n);
                o.col = i.col; o.uv = i.uv;
                return o;
            }
            half4 frag (V i) : SV_Target
            {
                half4 c = _Color * lerp(half4(1,1,1,1), i.col, _UseVC);
                float3 n = normalize(i.n);
                float3 L = normalize(float3(-0.45, 0.75, -0.55));
                float d = saturate(dot(n, L)) * 0.7 + 0.3;
                float3 vd = normalize(GetCameraPositionWS() - i.wp);
                float rim = pow(1.0 - saturate(dot(n, vd)), 3.0) * _Rim;
                c.rgb = lerp(c.rgb, c.rgb * d, _Lit) + _RimColor.rgb * rim;
                float m = 1;
                if (_Soft > 1.5) m = saturate(1 - abs(i.uv.y - 0.5) * 2);
                else if (_Soft > 0.5) m = saturate(1 - length(i.uv - 0.5) * 2);
                m = m * m;
                c *= m;
                return c;
            }
            ENDHLSL
        }
    }
}
