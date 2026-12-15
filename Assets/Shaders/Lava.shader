// Unlit lava in chunky pixels, the same size as the ones on the tiles around it. Two copies of one noise
// texture slide past each other a whole pixel at a time, and their sum is split into four flat colors.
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
        _CrustAmount ("Crust Amount", Range(0, 0.5)) = 0.2
        _RimAmount ("Rim Width", Range(0, 0.2)) = 0.07
        _HotAmount ("Hot Amount", Range(0, 0.5)) = 0.25
        _Speed ("Speed (pixels per second)", Range(0, 12)) = 3
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_Noise);
        SAMPLER(sampler_Noise);

        CBUFFER_START(UnityPerMaterial)
            half4 _Hot, _Body, _Rim, _Crust;
            half _CrustAmount, _RimAmount, _HotAmount, _Speed;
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
            float2 pixel : TEXCOORD0; // counted in texture pixels
            UNITY_VERTEX_OUTPUT_STEREO
        };

        Varyings Vert(Attributes input)
        {
            Varyings o = (Varyings)0;
            UNITY_SETUP_INSTANCE_ID(input);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
            float3 ws = TransformObjectToWorld(input.positionOS.xyz);
            o.positionCS = TransformWorldToHClip(ws);
            o.pixel = (abs(input.normalOS.y) > 0.5 ? ws.xz : float2(ws.x + ws.z, ws.y)) / 0.1875; // 3 m tile / 16 pixels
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

            half4 Frag(Varyings input) : SV_Target
            {
                float2 p = floor(input.pixel + 0.001);
                float t = _Time.y * _Speed;
                half heat = (Noise(p + floor(float2(t, t * 0.5))) + Noise(p.yx + floor(float2(t * 0.33, -t)))) * 0.5;
                if (heat < _CrustAmount) return _Crust;
                if (heat < _CrustAmount + _RimAmount) return _Rim;
                return heat > 1 - _HotAmount ? _Hot : _Body;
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
