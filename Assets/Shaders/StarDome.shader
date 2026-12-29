// The amulet's wave (Constellation, Alex 2026-12-29): a low ring wall of stars running out across the floor like the
// push, not a dome over you. Put it on the open cylinder Constellation builds (radius 1, height 0 to 1, and on
// down to -10 so it carries on off ledges); the script scales it and sets _Ring (feet xyz, radius in meters) and _Shape (height in meters, strength, how far the two
// layers have turned in radians, star cells round the ring) per renderer.
// Drawn in world-sized chunky pixels: a dither of deep teal thinning upwards, a star in every cell linked to its
// neighbour like a constellation, and a jagged crystal top edge. Cutout: unlit, nothing to sort.
Shader "Custom/StarDome"
{
    Properties
    {
        _Pale ("Pale", Color) = (0.84, 1, 0.92, 1)
        _Teal ("Teal", Color) = (0.02, 0.58, 0.41, 1)
        _Deep ("Deep", Color) = (0.006, 0.13, 0.10, 1)
        _Px ("Pixels a meter", Float) = 10
        _Cell ("Star cell, meters", Float) = 1.1
        _Ring ("Ring", Vector) = (0, 0, 0, 1)
        _Shape ("Shape", Vector) = (1.6, 1, 0, 0)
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
                half4 _Pale, _Teal, _Deep;
                float _Px, _Cell;
                float4 _Ring, _Shape;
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

            static const float BAYER[16] = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };

            // Where the star sits in a cell, in cells (around, up). Cells are counted around the ring, not measured in
            // meters, so the stars stay put as it grows and spread apart rather than sliding round (Alex, 2026-12-29: it
            // looked like it was whirling one way).
            float2 StarIn(float2 cell, float count, float seed)
            {
                float2 h = float2(fmod(cell.x + count * 8, count), cell.y) + seed;
                return cell + 0.2 + 0.6 * float2(Hash(h + 3.1), Hash(h + 9.7));
            }

            float SegDist(float2 p, float2 a, float2 b)
            {
                float2 ab = b - a;
                float t = saturate(dot(p - a, ab) / max(dot(ab, ab), 1e-4));
                return length(p - a - ab * t);
            }

            // One layer of linked stars, turned by 'turn' radians. Returns the distance to the nearest star and link,
            // in meters. 'scale' turns cells into meters (around, up).
            void Layer(float angle, float up, float count, float2 scale, float seed, out float star, out float link)
            {
                float2 p = float2(frac(angle / (2 * PI)) * count, up / scale.y);
                float2 cell = floor(p);
                star = 1e3; link = 1e3;
                for (int x = -1; x <= 1; x++)
                for (int y = -1; y <= 1; y++)
                {
                    float2 c = cell + float2(x, y);
                    float2 h = float2(fmod(c.x + count * 8, count), c.y) + seed;
                    float2 s = StarIn(c, count, seed);
                    star = min(star, length((p - s) * scale));
                    if (Hash(h + 0.37) < 0.7) link = min(link, SegDist(p * scale, s * scale, StarIn(c + float2(1, 0), count, seed) * scale));
                    if (Hash(h + 0.91) < 0.35) link = min(link, SegDist(p * scale, s * scale, StarIn(c + float2(0, 1), count, seed) * scale));
                }
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float height = _Shape.x, strength = _Shape.y, turn = _Shape.z, count = max(_Shape.w, 3);
                float radius = max(_Ring.w, 0.05);
                float2 d = i.ws.xz - _Ring.xz;
                float angle = atan2(d.y, d.x);
                float up = i.ws.y - _Ring.y;
                // Chunky world pixels, measured in meters around the ring and up.
                float2 q = floor(float2(angle * radius, up) * _Px) + 0.5;
                angle = q.x / _Px / radius;
                up = q.y / _Px;
                float v = saturate(up / height);
                // Below your feet (off a ledge, down into a pit) it keeps going down, fading out over 6 meters; on
                // level ground the floor hides that part.
                if (up < 0) strength *= saturate(1 + up / 6);
                float px = 1 / _Px;

                // A jagged crystal top: points of different heights round the ring, each a sharp triangle.
                float points = count * 2.5;
                float a01 = frac(angle / (2 * PI)) * points;
                float col = fmod(floor(a01), points);
                float f = frac(a01);
                float peak = height * (0.55 + 0.45 * Hash(float2(col, 1.7)));
                float top = peak * (1 - 0.5 * abs(f - 0.5) * 2 * (0.4 + 0.6 * Hash(float2(col, 5.3))));
                if (up > top || strength <= 0.02) discard;
                bool edge = up > top - 1.5 * px;

                int2 sp = (int2)q;
                float bayer = (BAYER[(sp.y & 3) * 4 + (sp.x & 3)] + 0.5) / 16.0;

                // Two layers of little constellations turning opposite ways, so it rolls out without spinning one way.
                float2 scale = float2(2 * PI * radius / count, _Cell);
                float starA, linkA, starB, linkB;
                Layer(angle + turn, up, count, scale, 0, starA, linkA);
                Layer(angle - turn, up, count, scale, 17.3, starB, linkB);
                float star = min(starA, starB), link = min(linkA, linkB);

                // Stars as little crosses: the centre pixel and its four neighbours.
                if (star < 1.2 * px && strength > 0.15) return _Pale;
                if (edge && bayer < strength * 1.2) return _Teal;
                if (link < 0.55 * px && bayer < strength * (1 - 0.4 * v)) return _Teal;
                float fill = strength * (0.3 * (1 - v) * (1 - v) + 0.04);
                if (bayer < fill) return _Deep;
                discard;
                return 0;
            }
            ENDHLSL
        }
    }
}
