// The starting staff's special (CrimsonBloom): while it gathers and runs, the level goes dark in dithered steps,
// so the staff, the enemies and the magic are what's left bright. Dark, not red: a red screen means pain. What
// makes it this staff's own: faint rings of dark crimson dots sweep in across the floor and walls towards the
// player, as if the staff is drawing the room's magic in.
// Include after Dither.hlsl, and use while _CrimsonDark is above 0.
#ifndef CRIMSON_DARK_INCLUDED
#define CRIMSON_DARK_INCLUDED

// Set by CrimsonBloom: how dark, 0 to 1; where the player is, and a clock in real seconds (w).
float _CrimsonDark;
float4 _CrimsonAt;
half4 _CrimsonRing;

half3 CrimsonDark(half3 color, float3 ws, float3 n)
{
    float3 cell = floor((ws + n * 0.01) / DITHER_DOT);
    bool flat = abs(n.y) > 0.5;
    float2 grid = flat ? cell.xz : float2(cell.x + cell.z, cell.y);
    float bayer = Bayer4(grid);
    float3 p = (cell + 0.5) * DITHER_DOT;

    // Rings rushing inwards: 2 m apart, a ring every third of a second.
    float d = length(p.xz - _CrimsonAt.xz);
    float phase = frac(d * 0.5 + _CrimsonAt.w * 1.5);
    float fade = saturate(d / 3.0) * saturate(1.0 - d / 25.0);   // not right under your feet, nor far off
    if (phase < 0.07 && bayer < 0.55 * _CrimsonDark * fade) return _CrimsonRing.rgb;

    // Two steps: most dots go very dim, and at full dark the rest go dim too.
    if (_CrimsonDark * 0.95 > bayer) return color * 0.08;
    return color * lerp(1.0, 0.35, saturate(_CrimsonDark));
}

#endif
