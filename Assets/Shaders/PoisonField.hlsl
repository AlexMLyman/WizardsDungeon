// A poison potion's cloud, drawn by every surface under it: EnvironmentTile and Lava.
// Include after Dither.hlsl and PushRing.hlsl (it borrows PushNoise), and use while _PoisonAt.w is above 0.
#ifndef POISON_FIELD_INCLUDED
#define POISON_FIELD_INCLUDED

// Set by PoisonCloud: the middle of the cloud on the floor and its radius (0 when there is none), then how
// thick it is (0 to 1), a number that changes a few times a second so it churns, the time, and how high the
// cloud reaches. Then the splats where its globs landed: where, and how big (0 for none).
float4 _PoisonAt, _PoisonShape;
half4 _PoisonLight, _PoisonMid, _PoisonDark;
float4 _PoisonSplats[8];

float PoisonHash(float2 c) { return frac(sin(dot(c, float2(12.9898, 78.233))) * 43758.5453); }

// Under the cloud: a thick dithered haze drifting slowly over floors, creeping up the bottom of walls, with
// bubbles welling up and popping on the floor, and a ragged rim. Splats where the globs landed, solid.
half3 PoisonField(half3 color, float3 ws, float3 n)
{
    const float size = DITHER_DOT;
    float3 cell = floor((ws + n * 0.01) / size);
    float3 centre = (cell + 0.5) * size;
    bool floorish = abs(n.y) > 0.5;
    float2 grid = floorish ? cell.xz : float2(cell.x + cell.z, cell.y);
    float strength = _PoisonShape.x;

    // The splats: blobs with a darker, ragged edge and a few bright flecks.
    [unroll] for (int i = 0; i < 8; i++)
    {
        float4 s = _PoisonSplats[i];
        if (s.w <= 0) continue;
        float3 o = centre - s.xyz;
        if (abs(dot(o, n)) > 0.3) continue;   // only on the surface it landed on
        float d = length(o - n * dot(o, n));
        float edge = s.w * (0.8 + 0.35 * PushNoise(grid * 0.5 + i * 7.3));
        if (d < edge)
        {
            float k = d / edge;
            bool dried = k > 0.8 * strength + 0.2 && Bayer4(grid) > strength;   // dries up from the edge
            if (!dried) return PoisonHash(grid + i) < 0.06 ? _PoisonLight.rgb : k > 0.75 ? _PoisonDark.rgb : _PoisonMid.rgb;
        }
    }

    float3 off = centre - _PoisonAt.xyz;
    float reach = _PoisonAt.w;
    float across = length(off.xz);
    if (across >= reach) return color;
    float up = ws.y - _PoisonAt.y;
    if (up > _PoisonShape.w + 0.3 || up < -0.6) return color;
    if (dot(n, off) > 1.0) return color;   // the far side of a wall

    float t = across / reach;
    float time = _PoisonShape.z;
    float amount;
    if (floorish)
    {
        // Haze drifting two ways at once, so it rolls.
        float a = PushNoise(grid * 0.09 + float2(time * 0.35, time * 0.2));
        float b = PushNoise(grid * 0.16 - float2(time * 0.25, -time * 0.3) + 5.1);
        amount = strength * (a * 0.7 + b * 0.6 - 0.15) * (1.1 - t * 0.7);

        // Bubbles welling up and popping: a ring that grows and is gone.
        float2 bub = floor(grid / 7.0);
        float h = PoisonHash(bub);
        float2 at = (bub + 0.25 + 0.5 * float2(h, PoisonHash(bub + 3.7))) * 7.0;
        float phase = frac(time * (0.5 + 0.4 * h) + h);
        if (phase < 0.3)
        {
            float ring = length(grid - at) - phase / 0.3 * 2.5;
            if (abs(ring) < 0.6 && h < 0.7 * strength + 0.1) return phase < 0.2 ? _PoisonLight.rgb : _PoisonMid.rgb;
        }
    }
    else
    {
        // Creeping up the bottom of walls, thinning with height.
        float lick = PushNoise(float2(grid.x * 0.12 + time * 0.3, grid.y * 0.2 - time * 0.15));
        amount = strength * (lick * 1.2 - 0.1) * saturate(1.0 - up / max(_PoisonShape.w, 0.1)) * (1.1 - t * 0.6);
    }

    // The rim, ragged, and on walls thinning with height like the haze.
    float rise = floorish ? 1 : saturate(1.0 - up / max(_PoisonShape.w, 0.1));
    if (t > 0.9 && PushNoise(float2(atan2(off.z, off.x) * 6.0 + time * 0.5, _PoisonShape.y * 0.1)) > 0.45) amount = max(amount, strength * 0.5 * rise * rise);

    if (amount <= Bayer4(grid)) return color;
    return amount > 0.85 ? _PoisonLight.rgb : amount > 0.45 ? _PoisonMid.rgb : _PoisonDark.rgb;
}

#endif
