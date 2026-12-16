// A see-through wall of magic, drawn in chunky dithered pixels that stream upwards. Put it on a Quad.
// Door lowers _Left from 1 to 0 to make it break up from the top.
Shader "Custom/MagicBarrier"
{
    Properties
    {
        _Bright ("Bright Color", Color) = (1, 0.667, 0.51, 1)
        _Color ("Color", Color) = (0.925, 0.235, 0.25, 1)
        _Dark ("Dark Color", Color) = (0.51, 0.07, 0.173, 1)
        _Pixels ("Pixels Across", Float) = 32
        _Speed ("Speed", Float) = 1
        _Thickness ("Thickness", Range(0, 2)) = 1.25
        _Left ("Left", Range(0, 1)) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Cull Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Bright, _Color, _Dark;
                float _Pixels, _Speed, _Thickness, _Left;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.uv = input.uv;
                return o;
            }

            float Hash(float2 p)
            {
                p = frac(p * float2(0.1031, 0.1030));
                p += dot(p, p.yx + 33.33);
                return frac((p.x + p.y) * p.x);
            }

            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1,0)), f.x), lerp(Hash(i + float2(0,1)), Hash(i + float2(1,1)), f.x), f.y);
            }

            float Bayer2(float2 p) { return (p.x == p.y ? 0 : 2) + (p.y == 1 ? 1 : 0); }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 cell = min(floor(input.uv * _Pixels), _Pixels - 1);
                float2 p = float2(cell.x + 0.5, _Pixels - cell.y - 0.5) * 32 / _Pixels; // 0 to 32, y from the top
                float time = fmod(floor(_Time.y * 12) / 12, 500) * _Speed;

                // Tall streaks, bent a little, with finer ones over them.
                float streaks = Noise(float2(p.x * 0.42 + 9, p.y * 0.11 + Noise(p * 0.2 + float2(0, time * 0.7)) * 1.5 + time * 1.3));
                float fine = Noise(float2(p.x * 0.9 + 30, p.y * 0.22 + 5 + time * 3));
                float amount = (0.1 + 0.75 * streaks * streaks + 0.25 * fine * streaks) * _Thickness;

                // Thicker towards the edges of the doorway.
                float edge = min(min(p.x, 32 - p.x), min(p.y, 32 - p.y));
                amount += saturate(1 - edge / 5) * 0.38;

                float gone = (1 - _Left) * (1 - _Left);
                amount -= gone * (1.5 + (Noise(p * 0.35 + 4) - 0.5) * 1.4) + (gone > 0 ? (1 - p.y / 32) * 0.45 * saturate(gone * 3) : 0);

                float2 grid = fmod(cell, 4);
                clip(amount - (Bayer2(fmod(grid, 2)) * 4 + Bayer2(floor(grid / 2)) + 0.5) / 16);
                return half4(amount > 0.8 ? _Bright.rgb : amount > 0.45 ? _Color.rgb : _Dark.rgb, 1);
            }
            ENDHLSL
        }
    }
}
