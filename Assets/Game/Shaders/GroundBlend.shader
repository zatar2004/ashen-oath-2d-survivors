// Unlit infinite ground: blends up to three seamless tiles with large-scale world-space noise so
// the tile repeat is not visible (ART_BIBLE section 10). Drawn on a camera-following quad; the
// UVs come from world position, so the pattern stays anchored to the world.
Shader "AshenOath/GroundBlend"
{
    Properties
    {
        [MainTexture] _TexA ("Tile A", 2D) = "gray" {}
        _TexB ("Tile B", 2D) = "gray" {}
        _TexC ("Tile C", 2D) = "gray" {}
        _TileSize ("Tile Size (world units)", Float) = 4
        _NoiseScale ("Blend Noise Scale", Float) = 0.045
        _UseC ("Use Tile C", Float) = 0
        _Variation ("Value Variation", Range(0, 0.2)) = 0.05
        _Tint ("Tint", Color) = (1, 1, 1, 1)
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "PreviewType" = "Plane" }
        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off
        ZWrite Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        struct Attributes { float4 positionOS : POSITION; float4 color : COLOR; };
        struct Varyings { float4 positionCS : SV_POSITION; half4 color : COLOR; float2 world : TEXCOORD0; };

        TEXTURE2D(_TexA); SAMPLER(sampler_TexA);
        TEXTURE2D(_TexB); SAMPLER(sampler_TexB);
        TEXTURE2D(_TexC); SAMPLER(sampler_TexC);
        CBUFFER_START(UnityPerMaterial)
            float4 _TexA_ST;
            float4 _TexB_ST;
            float4 _TexC_ST;
            float _TileSize;
            float _NoiseScale;
            float _UseC;
            float _Variation;
            half4 _Tint;
        CBUFFER_END

        float Hash21(float2 p)
        {
            p = frac(p * float2(123.34, 456.21));
            p += dot(p, p + 45.32);
            return frac(p.x * p.y);
        }

        float ValueNoise(float2 p)
        {
            float2 i = floor(p);
            float2 f = frac(p);
            float2 u = f * f * (3.0 - 2.0 * f);
            float a = Hash21(i);
            float b = Hash21(i + float2(1, 0));
            float c = Hash21(i + float2(0, 1));
            float d = Hash21(i + float2(1, 1));
            return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
        }

        float Fbm(float2 p)
        {
            float v = ValueNoise(p) * 0.57;
            v += ValueNoise(p * 2.03 + 11.7) * 0.29;
            v += ValueNoise(p * 4.11 + 23.1) * 0.14;
            return v;
        }

        half Luma(half3 c) { return dot(c, half3(0.299, 0.587, 0.114)); }

        Varyings vert(Attributes v)
        {
            Varyings o;
            float3 world = TransformObjectToWorld(v.positionOS.xyz);
            o.positionCS = TransformWorldToHClip(world);
            o.color = v.color;
            o.world = world.xy;
            return o;
        }

        half4 frag(Varyings i) : SV_Target
        {
            float2 uv = i.world / max(_TileSize, 0.01);
            half3 a = SAMPLE_TEXTURE2D(_TexA, sampler_TexA, uv).rgb;
            // Offsets keep the tiles' repeat grids from lining up even when two slots share a texture.
            half3 b = SAMPLE_TEXTURE2D(_TexB, sampler_TexB, uv + float2(0.37, 0.61)).rgb;
            half3 c = SAMPLE_TEXTURE2D(_TexC, sampler_TexC, uv + float2(0.71, 0.19)).rgb;

            float2 np = i.world * _NoiseScale;
            // Height-style blend: the noise decides the region, the tiles' own value breaks the edge up.
            float n1 = Fbm(np);
            half wb = saturate((n1 - 0.5) * 7.0 + (Luma(b) - Luma(a)) * 1.6 + 0.5);
            half3 col = lerp(a, b, wb);
            float n2 = Fbm(np * 0.63 + 17.3);
            half wc = saturate((n2 - 0.62) * 8.0 + (Luma(c) - Luma(col)) * 1.6 + 0.5) * _UseC;
            col = lerp(col, c, wc);

            float v = Fbm(np * 2.7 + 5.1);
            col *= 1.0 + (v - 0.5) * 2.0 * _Variation;
            return half4(col * _Tint.rgb * i.color.rgb, 1.0);
        }
        ENDHLSL

        Pass
        {
            Tags { "LightMode" = "Universal2D" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            ENDHLSL
        }
    }
}
