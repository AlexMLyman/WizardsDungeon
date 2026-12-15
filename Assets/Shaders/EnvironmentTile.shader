// Unlit shader for the 1-bit wall/floor tiles. The texture is only used as a mask: black texels
// stay black and every other texel is drawn in one shared color. That color comes from the
// EnvironmentPalette component in the scene, or from _TileColor if the scene has none.
Shader "Custom/EnvironmentTile"
{
    Properties
    {
        [MainTexture] _BaseMap ("Tile (black = background)", 2D) = "white" {}
        _Shade ("Shade", Range(0, 1)) = 1
        _TileColor ("Fallback Color (no EnvironmentPalette)", Color) = (0.808, 0.776, 0.722, 1)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _TileColor;
            half _Shade;
        CBUFFER_END

        // Set by EnvironmentPalette. w is 0 when no palette is active.
        half4 _EnvironmentColor;

        struct Attributes
        {
            float4 positionOS : POSITION;
            float2 uv : TEXCOORD0;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float2 uv : TEXCOORD0;
            UNITY_VERTEX_OUTPUT_STEREO
        };

        Varyings Vert(Attributes input)
        {
            Varyings o = (Varyings)0;
            UNITY_SETUP_INSTANCE_ID(input);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
            o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
            o.uv = TRANSFORM_TEX(input.uv, _BaseMap);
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

            half4 Frag(Varyings input) : SV_Target
            {
                half3 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb;
                half mask = step(0.05, max(tex.r, max(tex.g, tex.b)));
                half3 color = lerp(_TileColor.rgb, _EnvironmentColor.rgb, _EnvironmentColor.w);
                return half4(color * mask * _Shade, 1);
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
