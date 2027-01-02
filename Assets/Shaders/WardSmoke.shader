// The rune ward's smoke (Alex, 2027-01-01: "more smoky and not just big squares"): a particle shader that draws each
// particle as a round, lumpy puff in chunky pixels, dithered thinner toward its edge and as it fades. The particle's
// color is the smoke color; its alpha (faded by the system's Color over Lifetime) sets how much of the puff is left.
// Cutout: unlit, nothing to sort.
Shader "Custom/WardSmoke"
{
    Properties
    {
        _Px ("Pixels across a puff", Float) = 8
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
                float _Px;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float4 color : COLOR; float3 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; float seed : TEXCOORD1; };

            Varyings Vert(Attributes i)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(i.positionOS.xyz);
                o.color = i.color;
                o.uv = i.uv.xy;
                // A different lump pattern per particle: RuneWard turns on the StableRandom.x vertex stream (uv.z).
                o.seed = floor(i.uv.z * 997);
                return o;
            }

            float Hash(float2 p)
            {
                p = frac(p * float2(0.1031, 0.1030));
                p += dot(p, p.yx + 33.33);
                return frac((p.x + p.y) * p.x);
            }

            static const float BAYER[16] = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };

            half4 Frag(Varyings i) : SV_Target
            {
                float px = max(_Px, 2);
                float2 q = floor(i.uv * px);
                float2 c = (q + 0.5) / px * 2 - 1;        // -1..1 across the puff, per pixel
                // Lumpy: three overlapping round lobes, placed by the seed.
                float s = i.seed;
                float2 l0 = float2(Hash(float2(s, 1)), Hash(float2(s, 2))) * 0.5 - 0.25;
                float2 l1 = float2(Hash(float2(s, 3)), Hash(float2(s, 4))) * 0.9 - 0.45;
                float2 l2 = float2(Hash(float2(s, 5)), Hash(float2(s, 6))) * 0.9 - 0.45;
                float d = min(length(c - l0) / 0.75, min(length(c - l1) / 0.55, length(c - l2) / 0.5));
                float dens = saturate(1 - d) * 1.6;
                dens *= i.color.a;
                int2 sp = (int2)q;
                float bayer = (BAYER[(sp.y & 3) * 4 + (sp.x & 3)] + 0.5) / 16.0;
                if (dens < bayer) discard;
                // A lighter top: the upper pixels catch a little more light.
                float lit = saturate(0.85 + 0.25 * c.y + 0.1 * (Hash(q + s) - 0.5));
                return half4(i.color.rgb * lit, 1);
            }
            ENDHLSL
        }
    }
}
