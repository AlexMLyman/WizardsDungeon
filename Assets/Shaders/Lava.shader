// Unlit lava in dithered dots, the same size as the push spell's and the barrier's. Two copies of one noise
// texture slide past each other a whole dot at a time, and their sum blends through four colors. The dots
// themselves stay where they are, so only the shapes move.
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
            float _CrustAt, _RimAt, _BodyAt, _HotAt, _Speed;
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
