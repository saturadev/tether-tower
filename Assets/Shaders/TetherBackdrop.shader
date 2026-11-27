// Tether Tower backdrop: the inside of an endless neon tower, drawn from world position.
Shader "Tether/Backdrop"
{
    Properties
    {
        _Bottom ("Bottom", Color) = (0.03,0.02,0.09,1)
        _Top ("Top", Color) = (0.10,0.04,0.22,1)
        [HDR] _Win ("Windows", Color) = (0.3,0.8,1.6,1)
        [HDR] _Win2 ("Windows 2", Color) = (1.6,0.35,1.2,1)
        [HDR] _Band ("Band", Color) = (0.8,0.3,1.4,1)
        _CamY ("Camera Y", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry-100" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForward" }
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Bottom; half4 _Top; half4 _Win; half4 _Win2; half4 _Band; float _CamY;
            CBUFFER_END
            struct A { float4 pos : POSITION; };
            struct V { float4 pos : SV_POSITION; float3 wp : TEXCOORD0; };
            V vert (A i) { V o; o.wp = TransformObjectToWorld(i.pos.xyz); o.pos = TransformWorldToHClip(o.wp); return o; }
            float hash (float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            half4 frag (V i) : SV_Target
            {
                float2 p = i.wp.xy;
                float g = saturate((p.y - _CamY + 16.0) / 34.0);
                float3 col = lerp(_Bottom.rgb, _Top.rgb, g);
                // slow hue drift with height
                float hue = p.y * 0.004;
                float3 tint = 0.5 + 0.5 * cos(6.2831 * (hue + float3(0.0, 0.33, 0.67)));
                // window grid
                float2 cell = p / float2(1.5, 1.9);
                float2 id = floor(cell); float2 f = frac(cell);
                float h = hash(id);
                float win = step(0.22, f.x) * step(f.x, 0.78) * step(0.28, f.y) * step(f.y, 0.78);
                float on = step(0.74, h);
                float flick = 0.55 + 0.45 * sin(_Time.y * (0.6 + h * 2.0) + h * 40.0);
                float3 wc = lerp(_Win.rgb, _Win2.rgb, step(0.88, h));
                col += win * on * flick * wc * lerp(0.35, 0.8, tint.b) * 0.2;
                col += win * (1 - on) * 0.015;
                // pillars
                float px = abs(frac(p.x / 6.0 + 0.5) - 0.5) * 6.0;
                float pil = smoothstep(0.55, 0.45, px);
                col = lerp(col, col * 0.35 + float3(0.02, 0.01, 0.05), pil);
                col += smoothstep(0.08, 0.0, abs(px - 0.5)) * _Band.rgb * 0.25;
                // floor bands every 10 m
                float by = abs(frac(p.y / 10.0) - 0.5) * 10.0;
                col += exp(-abs(by - 5.0) * 10.0) * _Band.rgb * (0.22 + 0.18 * tint.r);
                // vignette towards the sides
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}
