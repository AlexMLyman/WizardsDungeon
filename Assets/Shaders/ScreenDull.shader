// Drains the color out of the finished picture and tints it, for ScreenDullPass. Black stays black.
Shader "Hidden/Custom/ScreenDull"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off Blend Off

        Pass
        {
            Name "ScreenDull"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            half4 _Tint; // as picked, not linear
            half _ColorLoss;

            half4 Frag(Varyings input) : SV_Target
            {
                half4 color = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_PointClamp, input.texcoord);
                half3 c = saturate(color.rgb);
                #ifndef UNITY_COLORSPACE_GAMMA
                c = LinearToSRGB(c);
                #endif
                c = lerp(c, dot(c, 1.0 / 3.0), _ColorLoss) * _Tint.rgb;
                #ifndef UNITY_COLORSPACE_GAMMA
                c = SRGBToLinear(c);
                #endif
                return half4(c, color.a);
            }
            ENDHLSL
        }
    }
}
