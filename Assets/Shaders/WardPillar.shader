// The rune ward's blast (Alex, 2027-01-01): a column of flame shooting up off the pentagram. Put it on the open
// cylinder RuneWard builds (radius 1, height 0 to 1); the script scales it and sets _Pillar (feet xyz, radius in meters)
// and _Burn (height in meters, age 0 to 1, time, unused) per renderer.
// Drawn in world-sized chunky pixels like the amulet's wave: a dither of the ward's colors, hottest low down and in
// the rising tongues, with a ragged top of flame licks. It shoots up fast, then burns down and thins away.
// Cutout: unlit, nothing to sort.
Shader "Custom/WardPillar"
{
    Properties
    {
        _Core ("Core", Color) = (1, 0.95, 0.76, 1)
        _Light ("Light", Color) = (1, 0.84, 0.47, 1)
        _Mid ("Mid", Color) = (0.94, 0.43, 0.16, 1)
        _Deep ("Deep", Color) = (0.55, 0.12, 0.08, 1)
        _Px ("Pixels a meter", Float) = 10
        _Pillar ("Pillar", Vector) = (0, 0, 0, 1)
        _Burn ("Burn", Vector) = (3, 0, 0, 0)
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
                half4 _Core, _Light, _Mid, _Deep;
                float _Px;
                float4 _Pillar, _Burn;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 ws : TEXCOORD0; };

            Varyings Vert(Attributes i)
            {
                Varyings o;
                o.ws = TransformObjectToWorld(i.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.ws);
                return o;
            }

            float Hash(float2 p)
            {
                p = frac(p * float2(0.1031, 0.1030));
                p += dot(p, p.yx + 33.33);
                return frac((p.x + p.y) * p.x);
            }

            // Value noise that wraps round the ring every 'wrap' cells.
            float Noise(float2 p, float wrap)
            {
                float2 c = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                float x0 = fmod(c.x + wrap * 8, wrap), x1 = fmod(c.x + 1 + wrap * 8, wrap);
                float a = Hash(float2(x0, c.y)), b = Hash(float2(x1, c.y));
                float d = Hash(float2(x0, c.y + 1)), e = Hash(float2(x1, c.y + 1));
                return lerp(lerp(a, b, f.x), lerp(d, e, f.x), f.y);
            }

            static const float BAYER[16] = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };

            half4 Frag(Varyings i) : SV_Target
            {
                float height = _Burn.x, age = saturate(_Burn.y), time = _Burn.z;
                float radius = max(_Pillar.w, 0.05);
                float2 d = i.ws.xz - _Pillar.xz;
                float angle = atan2(d.y, d.x);
                float up = i.ws.y - _Pillar.y;
                if (up < 0) discard;
                // Chunky world pixels, measured in meters round the column and up.
                float2 q = floor(float2(angle * radius, up) * _Px) + 0.5;
                float around = q.x / _Px, y = q.y / _Px;

                // Shoots up in the first fifth, then burns down from the top and thins.
                float rise = saturate(age / 0.2);
                float fade = saturate((age - 0.2) / 0.8);
                float reach = height * (1 - (1 - rise) * (1 - rise)) * (1 - 0.6 * fade);
                float v = y / max(reach, 0.01);

                // Flame tongues rushing upward: noise round the column, scrolling up fast.
                float wrapA = max(3, round(2 * PI * radius / 0.45));
                float a01 = frac(angle / (2 * PI));
                float n = Noise(float2(a01 * wrapA, y * 2.2 - time * 9), wrapA);
                float n2 = Noise(float2(a01 * wrapA * 2 + 5, y * 4 - time * 14), wrapA * 2);
                float flame = n * 0.65 + n2 * 0.35;

                // A ragged top: each lick reaches a different height.
                float top = 0.55 + 0.55 * flame + 0.2 * n2;
                if (v > top) discard;

                float heat = pow(saturate(1 - v / top), 0.6) * (0.45 + 0.9 * flame) * (1 - fade * fade);
                int2 sp = (int2)q;
                float bayer = (BAYER[(sp.y & 3) * 4 + (sp.x & 3)] + 0.5) / 16.0;
                float h = heat + (bayer - 0.5) * 0.35;
                if (h > 0.95) return _Core;
                if (h > 0.68) return _Light;
                if (h > 0.4) return _Mid;
                if (bayer < h * 2.2) return _Deep;
                discard;
                return 0;
            }
            ENDHLSL
        }
    }
}
