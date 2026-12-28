// The starting staff's special (CrimsonBloom): while it gathers and runs, the level goes dark in dithered steps,
// so the staff, the enemies and the magic are what's left bright. Dark, not red: a red screen means pain. What
// makes it this staff's own: faint rings of dark crimson dots sweep in across the floor and walls towards the
// player, as if the staff is drawing the room's magic in.
// The book's special (RuneTorrent) uses the same dark with its own touch instead of the rings (_DarkStyle 1): rune rain,
// columns of gold runes falling down the walls like the Matrix's, each rune in one shade of gold.
// Include after Dither.hlsl, and use while _CrimsonDark is above 0.
#ifndef CRIMSON_DARK_INCLUDED
#define CRIMSON_DARK_INCLUDED

// Set by CrimsonBloom: how dark, 0 to 1; where the player is, and a clock in real seconds (w).
float _CrimsonDark;
float4 _CrimsonAt;
half4 _CrimsonRing;
// 0 the crimson staff's rings, 1 the book's rune rain. Its runes: 10 glyphs of 5x7, side by side in a 50x7 texture.
float _DarkStyle;
TEXTURE2D(_RuneGlyphs);
// The book's ceiling while it rains (Alex, 2026-12-27, trying them): 0 rings of runes across it, turning, centred on
// the player; 1 runes twinkling in and out; 2 the ceiling's grid lines in gold.
float _CeilStyle;

half GlyphOn(int glyph, int2 px) { return LOAD_TEXTURE2D(_RuneGlyphs, int2(glyph * 5 + px.x, px.y)).r; }

half4 RuneCeiling(half3 color, float3 cell)
{
    float t = _CrimsonAt.w;
    if (_CeilStyle < 0.5)
    {
        // Rings of big runes (two dots a pixel) across the ceiling, centred on the player, every 6 m from 3 m out,
        // each between two thin lines and turning the other way from its neighbours. One ring 3-8 m out could only
        // be seen looking straight up; with rings all the way out, some are always in view while you aim.
        float2 v = (cell.xz + 0.5) * DITHER_DOT - _CrimsonAt.xz;
        float d = length(v), px = DITHER_DOT * 2.0;
        int k = clamp((int)round((d - 3.0) / 6.0), 0, 4);
        float R = 3.0 + 6.0 * k;   // 6 m apart (was 4: Alex, too many)
        if (abs(d - (R + 1.0)) < DITHER_DOT * 0.5 || abs(d - (R - 1.0)) < DITHER_DOT * 0.5) return half4(0.55, 0.38, 0.09, 1);
        float radial = (d - (R - 3.5 * px)) / px;
        if (radial < 0 || radial >= 7) return 0;
        float N = floor(6.2831853 * R / (6.0 * px));   // runes round this ring, a whole number so it closes
        float turn = (k % 2 == 0 ? 1.0 : -1.0) * t * 0.5 / R;   // about the same pace along every ring
        float s = frac(atan2(v.y, v.x) / 6.2831853 + turn) * N * 6.0;
        int ci = (int)floor(s / 6.0);
        int ix = (int)floor(s - ci * 6);
        if (ix > 4) return 0;
        if (GlyphOn((ci + k * 3) % 10, int2(ix, (int)radial)) < 0.5) return 0;
        float glow = 0.75 + 0.25 * sin(t * 3.0 - ci * 0.6);   // a slow shimmer runs round it
        return half4(half3(0.98, 0.78, 0.28) * glow, 1);
    }
    if (_CeilStyle < 1.5)
    {
        // Twinkling: a scattering of runes fading in and out, like stars.
        int2 c = (int2)floor(cell.xz);
        int col = (int)floor(c.x / 6.0), row = (int)floor(c.y / 9.0);
        int2 inCell = int2(c.x - col * 6, c.y - row * 9);
        if (inCell.x > 4 || inCell.y > 6) return 0;
        float h = frac(sin(col * 27.13 + row * 61.7) * 43758.5453);
        if (h > 0.22) return 0;
        float phase = frac(t * lerp(0.25, 0.6, frac(h * 9.1)) + frac(h * 37.3));
        if (phase > 0.5) return 0;
        float b = sin(phase * 6.2831853);
        if (GlyphOn((int)floor(frac(h * 51.7) * 10.0) % 10, inCell) < 0.5) return 0;
        half3 shade = b > 0.75 ? half3(1.0, 0.88, 0.5) : b > 0.4 ? half3(0.7, 0.5, 0.14) : half3(0.36, 0.23, 0.05);
        return half4(shade, 1);
    }
    // The ceiling's own lines, in gold.
    half lum = dot(color, half3(0.333, 0.333, 0.333));
    // The lines are dim grey, and this is linear color, so they're only about 0.04: anything not black is a line.
    return lum > 0.002 ? half4(half3(0.85, 0.62, 0.18) * saturate(lum * 12.0), 1) : 0;
}

// A rune falling down a wall at this point, or alpha 0. Runes are 5x7 dither dots with a gap, in columns.
half4 RuneRain(float3 ws, float3 n)
{
    if (abs(n.y) > 0.5) return 0;   // walls only
    // Along the wall, left to right as you face it, so the runes aren't mirrored.
    float u = abs(n.x) > 0.5 ? ws.z * sign(n.x) : -ws.x * sign(n.z);
    int2 cellDot = (int2)floor(float2(u, ws.y) / DITHER_DOT + 0.001);
    int col = (int)floor(cellDot.x / 6.0), row = (int)floor(cellDot.y / 9.0);
    int2 inCell = int2(cellDot.x - col * 6, cellDot.y - row * 9);
    if (inCell.x > 4 || inCell.y > 6) return 0;   // the gap between runes

    float h = frac(sin(col * 12.9898 + floor(abs(n.x) * 2 + n.z * 3) * 78.233) * 43758.5453);
    if (frac(h * 13.7) > 0.6) return 0;                   // only some columns fall: the rest stay dark (Alex: too busy)
    float speed = lerp(3.0, 7.0, h);                       // rows a second
    float head = _CrimsonAt.w * speed + h * 40.0;          // falling: rows count down
    float k = fmod(head + row + 1000.0, 22.0);             // rows behind the head, repeating every 22
    float trail = lerp(4.0, 9.0, frac(h * 7.31));
    if (k > trail) return 0;

    float cellHash = frac(sin(col * 3.17 + row * 91.7 + floor(_CrimsonAt.w * lerp(1.5, 4.0, h)) * 0.37) * 9137.31);
    int glyph = (int)floor(cellHash * 10.0) % 10;
    half on = GlyphOn(glyph, inCell);
    if (on < 0.5) return 0;

    // One shade per rune: pale at the head, then gold, then dark gold down the trail.
    float b = 1.0 - k / trail;
    // Only the head is bright; the trail is dim, so the walls aren't covered in light.
    half3 shade = k < 1.0 ? half3(1.0, 0.92, 0.62) : b > 0.6 ? half3(0.62, 0.44, 0.12) : b > 0.3 ? half3(0.42, 0.28, 0.07) : half3(0.26, 0.16, 0.04);
    return half4(shade, 1);
}

half3 CrimsonDark(half3 color, float3 ws, float3 n)
{
    float3 cell = floor((ws + n * 0.01) / DITHER_DOT);
    bool flat = abs(n.y) > 0.5;
    float2 grid = flat ? cell.xz : float2(cell.x + cell.z, cell.y);
    float bayer = Bayer4(grid);
    float3 p = (cell + 0.5) * DITHER_DOT;

    if (_DarkStyle > 0.5)
    {
        half4 rune = n.y < -0.5 ? RuneCeiling(color, cell) : RuneRain(ws, n);
        if (rune.a > 0 && bayer < _CrimsonDark * 1.1) return rune.rgb;
        if (_CrimsonDark * 0.95 > bayer) return color * 0.08;
        return color * lerp(1.0, 0.35, saturate(_CrimsonDark));
    }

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
