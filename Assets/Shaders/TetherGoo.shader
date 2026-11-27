// Tether Tower rising goo: wavy glowing top edge, deep colour below.
Shader "Tether/Goo"
{
    Properties
    {
        [HDR] _Edge ("Edge", Color) = (0.7,2.4,0.4,1)
        _Deep ("Deep", Color) = (0.05,0.25,0.06,1)
        _TopY ("Top Y", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry+10" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Edge; half4 _Deep; float _TopY;
            CBUFFER_END
            struct A { float4 pos : POSITION; };
            struct V { float4 pos : SV_POSITION; float3 wp : TEXCOORD0; };
            V vert (A i) { V o; o.wp = TransformObjectToWorld(i.pos.xyz); o.pos = TransformWorldToHClip(o.wp); return o; }
            half4 frag (V i) : SV_Target
            {
                float x = i.wp.x; float t = _Time.y;
                float wave = sin(x * 1.6 + t * 2.1) * 0.16 + sin(x * 3.3 - t * 3.2) * 0.07 + sin(x * 0.7 + t * 0.9) * 0.12;
                float top = _TopY + wave;
                float d = top - i.wp.y;
                clip(d);
                float3 col = lerp(_Edge.rgb * 0.5, _Deep.rgb, saturate(d / 2.5));
                col += _Edge.rgb * exp(-d * 9.0) * 1.3;
                // slow blobs
                float b = sin(x * 2.0 + i.wp.y * 1.5 + t) * sin(x * 1.3 - i.wp.y * 2.1 - t * 0.7);
                col += _Edge.rgb * 0.08 * saturate(b) * saturate(1 - d / 4);
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}
