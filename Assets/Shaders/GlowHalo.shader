// The translucent disc around a flame (see GlowSource). Put it on a Quad; the size is the object's X
// scale. It turns itself to face the camera and moves slightly towards it, so the wall behind a torch
// doesn't cut it in half. Drawn in chunky steps to match the pixel art.
Shader "Custom/GlowHalo"
{
    Properties
    {
        _Color ("Fallback Color (no EnvironmentPalette)", Color) = (1, 0.6, 0.25, 1)
        _Opacity ("Opacity", Range(0, 1)) = 0.25
        _Pixels ("Pixels Across", Float) = 33
        [HideInInspector] _OwnColor ("Own Color", Vector) = (0, 0, 0, 0)
        [HideInInspector] _Intensity ("Intensity", Float) = 1
        _Pull ("Pull Towards Camera (m)", Float) = 0.8
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Opacity;
                float _Pixels;
                float _Pull;
                half4 _OwnColor;  // set by GlowSource. w is 1 when used instead of the torch color
                half _Intensity;  // set by GlowSource
            CBUFFER_END

            half4 _GlowColor; // set by EnvironmentPalette. w is the overall strength, plus 1 when set.

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                float3 center = TransformObjectToWorld(float3(0, 0, 0));
                float size = length(TransformObjectToWorldDir(float3(1, 0, 0), false));
                float3 toCamera = _WorldSpaceCameraPos - center;
                float dist = max(length(toCamera), 0.001);
                float pull = min(_Pull, dist * 0.5);
                // Shrunk by as much as it moved closer, so it looks the same size.
                float2 corner = input.positionOS.xy * size * (1 - pull / dist);
                float3 right = UNITY_MATRIX_I_V._m00_m10_m20, up = UNITY_MATRIX_I_V._m01_m11_m21;
                float3 ws = center + toCamera / dist * pull + right * corner.x + up * corner.y;
                o.positionCS = TransformWorldToHClip(ws);
                o.uv = input.uv;
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 p = (floor(input.uv * _Pixels) + 0.5) / _Pixels * 2 - 1;
                float d = length(p);
                half a = d > 1 ? 0 : d > 0.75 ? 0.2 : d > 0.48 ? 0.4 : d > 0.25 ? 0.7 : 1;
                half set = step(0.5, _GlowColor.w);
                half strength = lerp(1, _GlowColor.w - 1, set);
                half3 color = lerp(lerp(_Color.rgb, _GlowColor.rgb, set), _OwnColor.rgb, _OwnColor.w);
                return half4(color, saturate(a * _Opacity * strength * _Intensity));
            }
            ENDHLSL
        }
    }
}
