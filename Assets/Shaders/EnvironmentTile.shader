// Unlit shader for the 1-bit wall/floor tiles. The texture is only used as a mask: black texels
// stay black and every other texel is drawn in one shared color. That color comes from the
// EnvironmentPalette component in the scene, or from _TileColor if the scene has none.
// Tiles near a GlowSource (torch, shot, charging enemy...) are tinted towards its color in chunky steps.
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
        #include "Dither.hlsl"
        #include "PushRing.hlsl"
        #include "ElectricField.hlsl"
        #include "FireField.hlsl"
        #include "PoisonField.hlsl"
        #include "FrostField.hlsl"
        #include "StormField.hlsl"
        #include "CrimsonDark.hlsl"

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _TileColor;
            half _Shade;
        CBUFFER_END

        // Set by EnvironmentPalette. w is 0 when no palette is active.
        half4 _EnvironmentColor;

        // Torch color and, in w, 1 + overall strength (0 when no palette is active).
        half4 _GlowColor;

        // Set by GlowSource. xyz is the flame, w how far it reaches.
        #define MAX_GLOWS 16
        #define TEXEL 0.1875 // 3 m tile / 16 pixels
        float4 _GlowPos[MAX_GLOWS];
        float4 _GlowColors[MAX_GLOWS]; // w is the strength, negative to use the torch color
        float _GlowCount;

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
            float3 positionWS : TEXCOORD1;
            UNITY_VERTEX_OUTPUT_STEREO
        };

        Varyings Vert(Attributes input)
        {
            Varyings o = (Varyings)0;
            UNITY_SETUP_INSTANCE_ID(input);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
            o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
            o.positionCS = TransformWorldToHClip(o.positionWS);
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

            // Color, and 0..1 in five steps in w. One value per tile pixel.
            half4 Glow(float3 ws, float3 n)
            {
                // Nudged off the surface so rounding can't land on either side of it.
                float3 p = (floor((ws + n * 0.01) / TEXEL) + 0.5) * TEXEL;
                half glow = 0;
                half4 sum = 0;
                int count = (int)_GlowCount;
                for (int i = 0; i < MAX_GLOWS; i++)
                {
                    if (i >= count) break;
                    float3 toFlame = _GlowPos[i].xyz - p;
                    half g = saturate(1 - length(toFlame) / _GlowPos[i].w);
                    // Surfaces facing away stay dark, such as the far side of the wall.
                    g = dot(toFlame, n) > 0 ? ceil(g * 5) * 0.2 * abs(_GlowColors[i].w) : 0;
                    glow = max(glow, g);
                    sum += half4(_GlowColors[i].w < 0 ? _GlowColor.rgb : _GlowColors[i].rgb, 1) * g;
                }
                return half4(sum.rgb / max(sum.a, 0.001), glow); // where lights overlap, colors mix
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half3 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb;
                half mask = step(0.05, max(tex.r, max(tex.g, tex.b)));
                half3 color = lerp(_TileColor.rgb, _EnvironmentColor.rgb, _EnvironmentColor.w);
                color *= _Shade;

                float3 n = normalize(cross(ddx(input.positionWS), ddy(input.positionWS)));
                n = dot(n, _WorldSpaceCameraPos - input.positionWS) < 0 ? -n : n;
                if (mask > 0 && _GlowCount > 0 && _GlowColor.w > 1)
                {
                    half4 glow = Glow(input.positionWS, n);
                    half3 warm = glow.rgb * (0.4 + 0.6 * glow.a) * lerp(_Shade, 1, 0.25);
                    color = lerp(color, warm, glow.a * (_GlowColor.w - 1));
                }
                color *= mask;
                if (_PushRing.w > 0) color = PushRing(color, input.positionWS, n);
                if (_ShockAt.w > 0) color = ElectricField(color, input.positionWS, n);
                if (_FireAt.w > 0) color = FireField(color, input.positionWS, n);
                if (_PoisonAt.w > 0) color = PoisonField(color, input.positionWS, n);
                if (_IceAt.w > 0) color = FrostField(color, input.positionWS, n);
                if (_StormAt.w > 0) color = StormField(color, input.positionWS, n);
                if (_CrimsonDark > 0) color = CrimsonDark(color, input.positionWS, n);
                return half4(color, 1);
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
