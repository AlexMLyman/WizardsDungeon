// URP unlit sprite shader for torches, braziers and lamps, like Sprite-Unlit-Default, with one addition:
// the 32 Rogues colors of the flame, the wood and the metal are swapped for the level's own (Alex, 2026-12-30).
// EnvironmentPalette sets the swap (_FlameFrom / _FlameTo / _FlameSwaps); with no palette the sprite is drawn as is.
// Colors are matched exactly (in sRGB, to within half a step), so the sprites must keep point filtering.
Shader "Custom/FlameProp"
{
    Properties
    {
        _MainTex ("Sprite Texture", 2D) = "white" {}
        [MaterialToggle] _ZWrite("ZWrite", Float) = 0
        [HideInInspector] _Color ("Tint", Color) = (1,1,1,1)
        [HideInInspector] PixelSnap ("Pixel snap", Float) = 0
        [HideInInspector] _RendererColor ("RendererColor", Color) = (1,1,1,1)
        [HideInInspector] _AlphaTex ("External Alpha", 2D) = "white" {}
        [HideInInspector] _EnableExternalAlpha ("Enable External Alpha", Float) = 0
    }

    SubShader
    {
        Tags {"Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
        Cull Off
        ZWrite [_ZWrite]

        Pass
        {
            HLSLPROGRAM
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"

            #pragma vertex UnlitVertex
            #pragma fragment UnlitFragment

            struct Attributes
            {
                COMMON_2D_INPUTS
                half4 color : COLOR;
                UNITY_SKINNED_VERTEX_INPUTS
            };

            struct Varyings
            {
                COMMON_2D_OUTPUTS
                half4 color : COLOR;
            };

            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/2DCommon.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

            #pragma multi_compile_instancing
            #pragma multi_compile _ DEBUG_DISPLAY SKINNED_SPRITE

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
            CBUFFER_END

            // Set by EnvironmentPalette, in sRGB 0-1.
            #define MAX_SWAPS 12
            float4 _FlameFrom[MAX_SWAPS];
            float4 _FlameTo[MAX_SWAPS];
            float _FlameSwaps;

            Varyings UnlitVertex(Attributes input)
            {
                UNITY_SKINNED_VERTEX_COMPUTE(input);
                SetUpSpriteInstanceProperties();
                input.positionOS = UnityFlipSprite(input.positionOS, unity_SpriteProps.xy);

                Varyings o = CommonUnlitVertex(input);
                o.color = input.color * _Color * unity_SpriteColor;
                return o;
            }

            half4 UnlitFragment(Varyings input) : SV_Target
            {
                half4 col = CommonUnlitFragment(input, half4(1, 1, 1, 1));
                clip(col.a - 0.01);

                #if UNITY_COLORSPACE_GAMMA
                    float3 s = col.rgb;
                #else
                    float3 s = LinearToSRGB(col.rgb);
                #endif
                int n = (int)_FlameSwaps;
                for (int i = 0; i < MAX_SWAPS; i++)
                {
                    if (i >= n) break;
                    float3 d = abs(s - _FlameFrom[i].rgb);
                    if (max(d.x, max(d.y, d.z)) < 0.5 / 255.0 + 0.002)
                    {
                        #if UNITY_COLORSPACE_GAMMA
                            col.rgb = _FlameTo[i].rgb;
                        #else
                            col.rgb = SRGBToLinear(_FlameTo[i].rgb);
                        #endif
                        break;
                    }
                }
                return col * input.color;
            }
            ENDHLSL
        }
    }
}
