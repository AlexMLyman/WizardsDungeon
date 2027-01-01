// Unlit lava in dithered dots, the same size as the push spell's and the barrier's. Two copies of one noise
// texture slide past each other a whole dot at a time, and their sum blends through four colors. The dots
// themselves stay where they are, so only the shapes move.
// With Bubbles above 0 (the poison pool, Alex 2026-12-29) bubbles swell up on the surface in the same dots, then pop.
// Uses world position, so it needs no UVs and pools join up however the blocks are laid out.
Shader "Custom/Lava"
{
    Properties
    {
        [NoScaleOffset] _Noise ("Noise (64x64, repeats)", 2D) = "gray" {}
        _Hot ("Hot", Color) = (1, 0.69, 0.235, 1)
        _Body ("Body", Color) = (0.902, 0.329, 0.094, 1)
        _Rim ("Rim", Color) = (0.47, 0.11, 0.063, 1)
        _Crust ("Crust", Color) = (0, 0, 0, 1)
        [Header(Heat at which it is fully each color)]
        _CrustAt ("Crust", Range(0, 1)) = 0.08
        _RimAt ("Rim", Range(0, 1)) = 0.24
        _BodyAt ("Body", Range(0, 1)) = 0.5
        _HotAt ("Hot", Range(0, 1)) = 0.86
        _Speed ("Speed (tile pixels per second)", Range(0, 12)) = 3
        [Header(Bubbles poison pools)]
        _Bubbles ("Bubbles (share of spots bubbling)", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Dither.hlsl"
        #include "PushRing.hlsl"
        #include "ElectricField.hlsl"
        #include "FireField.hlsl"
        #include "PoisonField.hlsl"
        #include "FrostField.hlsl"
        #include "StormField.hlsl"
        #include "CrimsonDark.hlsl"

        TEXTURE2D(_Noise);
        SAMPLER(sampler_Noise);

        CBUFFER_START(UnityPerMaterial)
            half4 _Hot, _Body, _Rim, _Crust;
            float _CrustAt, _RimAt, _BodyAt, _HotAt, _Speed, _Bubbles;
        CBUFFER_END

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float2 dots : TEXCOORD0; // counted in dots
            float3 positionWS : TEXCOORD1;
            UNITY_VERTEX_OUTPUT_STEREO
        };

        Varyings Vert(Attributes input)
        {
            Varyings o = (Varyings)0;
            UNITY_SETUP_INSTANCE_ID(input);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
            float3 ws = TransformObjectToWorld(input.positionOS.xyz);
            o.positionWS = ws;
            o.positionCS = TransformWorldToHClip(ws);
            o.dots = (abs(input.normalOS.y) > 0.5 ? ws.xz : float2(ws.x + ws.z, ws.y)) / DITHER_DOT;
            return o;
        }
        ENDHLSL

        Pass
        {
            Name "Unlit"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            half Noise(float2 pixel)
            {
                return SAMPLE_TEXTURE2D_LOD(_Noise, sampler_Noise, (pixel + 0.5) / 64, 0).r;
            }

            // Blended between the texture's pixels, which are two dots wide.
            float Smooth(float2 dots)
            {
                float2 p = (dots + 0.5) / 2 - 0.5;
                float2 i = floor(p), f = p - i;
                f = f * f * (3 - 2 * f);
                return lerp(lerp(Noise(i), Noise(i + float2(1,0)), f.x), lerp(Noise(i + float2(0,1)), Noise(i + float2(1,1)), f.x), f.y);
            }

            float Between(float from, float to, float heat) { return saturate((heat - from) / max(to - from, 0.001)); }

            float BubbleHash(float2 p)
            {
                p = frac(p * float2(0.1031, 0.1030));
                p += dot(p, p.yx + 33.33);
                return frac((p.x + p.y) * p.x);
            }

            // A bubble in this dot's patch of the surface, if one is up: 0 none, 1 its skin, 2 its rim, 3 its shine, 4 its pop.
            // Each patch of 8x8 dots gets one at a time, somewhere new each time, swelling for most of its life and
            // then popping into a broken ring.
            int Bubble(float2 p)
            {
                const float patch = 8;
                float2 cell = floor(p / patch);
                float period = 1.6 + 1.6 * BubbleHash(cell + 0.5);
                float clock = _Time.y / period + BubbleHash(cell + 4.1);
                float round = floor(clock), age = frac(clock);
                float2 seed = cell + round * 7.31;
                if (BubbleHash(seed + 2.7) > _Bubbles) return 0;
                float biggest = 1.5 + 1.5 * BubbleHash(seed + 8.3);
                float2 centre = cell * patch + 3 + floor(float2(BubbleHash(seed + 1.3), BubbleHash(seed + 5.9)) * (patch - 5));
                float d = length(p - centre);
                if (age < 0.75)
                {
                    float r = floor(biggest * (0.35 + 0.65 * age / 0.75) + 0.5);
                    if (d > r + 0.5) return 0;
                    if (all(p - centre == float2(-1, 1)) && r >= 2) return 3;
                    return d > r - 0.5 ? 2 : 1;
                }
                if (age < 0.85)
                {
                    // The pop: a broken ring just past where the skin was.
                    float r = biggest + 1;
                    return abs(d - r) < 0.6 && BubbleHash(p + round) < 0.6 ? 4 : 0;
                }
                return 0;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 p = floor(input.dots + 0.001);
                float t = _Time.y * _Speed * 2;
                float heat = (Smooth(p + floor(float2(t, t * 0.5))) + Smooth(p.yx + floor(float2(t * 0.33, -t)))) * 0.5;

                // Far away, where the dots get smaller than the screen's pixels and would flicker, the colors get hard edges instead.
                float2 size = fwidth(input.dots);
                float dither = (Bayer4(p) - 0.5) * saturate(1.6 - max(size.x, size.y) * 0.8);

                // 0 to 3: crust, rim, body, hot.
                float color = Between(_CrustAt, _RimAt, heat) + Between(_RimAt, _BodyAt, heat) + Between(_BodyAt, _HotAt, heat);
                color = floor(color + 0.5 + dither);
                half4 lava = color < 0.5 ? _Crust : color < 1.5 ? _Rim : color < 2.5 ? _Body : _Hot;
                float3 n = normalize(cross(ddx(input.positionWS), ddy(input.positionWS)));
                n = dot(n, _WorldSpaceCameraPos - input.positionWS) < 0 ? -n : n;
                if (_Bubbles > 0 && abs(n.y) > 0.5)
                {
                    // A light skin with a dark rim, so a bubble reads on any part of the surface; the pop is light.
                    int b = Bubble(p);
                    if (b == 1 || b == 3) lava = _Hot;
                    else if (b == 2) lava = _Rim;
                    else if (b == 4) lava = _Hot;
                }
                if (_PushRing.w > 0) lava.rgb = PushRing(lava.rgb, input.positionWS, n);
                if (_ShockAt.w > 0) lava.rgb = ElectricField(lava.rgb, input.positionWS, n);
                if (_FireAt.w > 0) lava.rgb = FireField(lava.rgb, input.positionWS, n);
                if (_PoisonAt.w > 0) lava.rgb = PoisonField(lava.rgb, input.positionWS, n);
                if (_IceAt.w > 0) lava.rgb = FrostField(lava.rgb, input.positionWS, n);
                if (_StormAt.w > 0) lava.rgb = StormField(lava.rgb, input.positionWS, n);
                if (_CrimsonDark > 0) lava.rgb = CrimsonDark(lava.rgb, input.positionWS, n);
                return lava;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragDepth
            #pragma multi_compile_instancing

            half FragDepth(Varyings input) : SV_Target
            {
                return input.positionCS.z;
            }
            ENDHLSL
        }
    }
}
