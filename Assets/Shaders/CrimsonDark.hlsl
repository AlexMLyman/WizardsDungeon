// The starting staff's special (CrimsonBloom): while it gathers and runs, the level goes dark in dithered steps,
// so the staff, the enemies and the magic are what's left bright. Dark, not red: a red screen means pain. What
// makes it this staff's own: faint rings of dark crimson dots sweep in across the floor and walls towards the
// player, as if the staff is drawing the room's magic in.
// The book's special (RuneTorrent) uses the same dark with its own touch instead of the rings (_DarkStyle 1): rune rain,
// columns of gold runes falling down the walls like the Matrix's, each rune in one shade of gold.
// The crimson staff's veins (_DarkStyle 2, Alex 2026-12-28, in place of its rings): as it gathers, crimson veins
// shoot out from the player's feet, splitting as they go, across the floor and up the walls, with a heartbeat
// running out along them.
// The crimson staff's ball light (_DarkStyle 3, Alex 2026-12-28, after the veins felt wrong for a ball): the level goes
// dark and the ball is its only light, lighting walls and floor scarlet as it flies past, and where it has been
// keeps an afterglow for a moment, so its zigzag is painted across the room.
// The amulet's special (Constellation, _DarkStyle 4, Alex 2026-12-28): the level goes dark and fills with the amulet's
// own four-pointed sparkles on every surface, spreading out from the player, twinkling; and constellations, real ones
// (looked up) and made-up ones, draw themselves star by star and line by line across the ceiling and walls.
// Include after Dither.hlsl and PushRing.hlsl (it borrows PushNoise), and use while _CrimsonDark is above 0.
#ifndef CRIMSON_DARK_INCLUDED
#define CRIMSON_DARK_INCLUDED

// Set by CrimsonBloom: how dark, 0 to 1; where the player is, and a clock in real seconds (w).
float _CrimsonDark;
float4 _CrimsonAt;
half4 _CrimsonRing;
// Set by CrimsonBloom for its veins: where they grow from (the player's feet when it was cast) and how far out
// they've grown (m; negative once they're all out), and its three crimsons.
float4 _CrimsonVeins;
half4 _CrimsonLight, _CrimsonMid, _CrimsonDeep;
// Set by CrimsonBloom for its ball light: the ball (or the gem, while it gathers) and how far its light reaches (0 for
// none); where it has been (xyz) and when (w, real seconds; far in the past for none); the afterglow's reach and
// how long it lasts.
float4 _CrimsonBall;
float4 _CrimsonGlow[32];
float4 _CrimsonGlowShape;
// Its burns (Alex, 2026-12-28): the ball's path as it's flown, the points it turned at (xyz) and when it got there (w,
// real seconds), the last one the ball itself; then how many points, the burn's width (m), a white flash (0 to 1)
// at the release, and what's on the floor: 0 nothing, 1 boiling, 2 haze, 3 glowing seams.
float4 _CrimsonBurn[80];
float4 _CrimsonBurnShape;
// 0 the crimson staff's rings, 1 the book's rune rain, 2 the crimson staff's veins, 3 its ball light. Its runes: 10 glyphs of 5x7, side by side in a 50x7 texture.
float _DarkStyle;
TEXTURE2D(_RuneGlyphs);
// The book's ceiling while it rains (Alex, 2026-12-27, trying them): 0 rings of runes across it, turning, centred on
// the player; 1 runes twinkling in and out; 2 the ceiling's grid lines in gold.
float _CeilStyle;

// Set by Constellation: how far out from the player (_CrimsonAt) the sparkles have spread (m) and a white flash (0 to
// 1); its stars (xyz, w when they open, real seconds; far in the future for none) and how bright (x: 0 faint to 2
// brightest); its lines (x, y the two stars, z when it starts drawing); how many stars and lines.
float4 _StarSpread;
float4 _StarPts[256];
float4 _StarMag[64];   // four stars to each: star i is _StarMag[i / 4][i % 4]
float4 _StarLines[256];
float4 _StarCounts;     // stars, lines, figures
float4 _StarFigs[16];   // each constellation's bounding sphere: centre, radius
float4 _StarFigSpans[16];   // its stars [x, y) and lines [z, w)
float4 _StarWave;   // the amulet's wave: where it rings out from, and how far it's got (0: none yet)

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

float VeinHash(float x) { return frac(sin(x * 12.9898 + 4.1) * 43758.5453); }

// Which crimson a dot of vein is (0 none, 1 deep, 2 mid, 3 light). A tree: 10 roots from the feet, each splitting in
// two every time the distance doubles (3, 6, 12 and 24 m out), so the veins stay about as far apart all the way out.
// Some branches stop short. The path is measured along the floor and then up the wall, so they climb walls from the
// bottom, and each stops at its own height. Bent by noise so they wander. A bright head while they shoot out, and
// a heartbeat: a bright pulse running out along them, a little over once a second.
float Veins(float3 p, float3 n)
{
    if (n.y < -0.5) return 0;   // not the ceiling
    float3 off = p - _CrimsonVeins.xyz;
    float r = length(off.xz);
    bool wall = abs(n.y) <= 0.5;
    if (wall && dot(n, off) > 0.3) return 0;   // the far side of a wall
    float up = max(0, off.y);
    float d = r + up;
    float front = abs(_CrimsonVeins.w);   // negative once they're all out: no bright head
    if (d > front || r < 0.3) return 0;

    float u0 = atan2(off.z, off.x) / TWO_PI + 0.5;
    // Wander: the angle bent by noise along the way, in metres sideways, more for the big bends than the small.
    float bend = (PushNoise(float2(u0 * 9.0, d * 0.45)) - 0.5) * 1.4 + (PushNoise(float2(u0 * 31.0, d * 1.4)) - 0.5) * 0.35;
    float u = frac(u0 + bend / (TWO_PI * max(r, 1.0)));

    const float N0 = 10;
    float k = d < 3 ? 0 : min(floor(log2(d / 3)) + 1, 4);
    float Nk = N0 * exp2(k);
    float du, id;
    if (k < 0.5)
    {
        id = floor(u * N0);
        du = abs(u - (id + 0.5) / N0);
    }
    else
    {
        float lo = 3 * exp2(k - 1), hi = lo * 2;
        float Np = Nk * 0.5;
        float par = floor(u * Np);
        float pc = (par + 0.5) / Np;
        float spread = smoothstep(0, 1, (d - lo) / (0.7 * (hi - lo)));
        float o = 0.5 / Nk * spread;
        bool right = u > pc;
        id = par * 2 + (right ? 1 : 0);
        du = abs(u - (right ? pc + o : pc - o));
    }

    // Branches that stop short, and so do all that grow from them.
    [unroll] for (int l = 1; l <= 4; l++)
    {
        if (l > k) continue;
        float aid = floor(id / exp2(k - l));
        float lo = 3 * exp2(l - 1);
        float h = VeinHash(aid * 1.37 + l * 17.1);
        if (h < 0.22 && d > lo + lo * VeinHash(aid * 3.11 + l * 5.3)) return 0;
    }
    if (wall && up > 0.6 + 2.4 * VeinHash(id * 2.71 + k * 9.7)) return 0;   // each stops at its own height up the wall

    float across = du * TWO_PI * max(r, 0.5);
    float width = lerp(0.13, 0.07, k / 4);
    if (across > width) return 0;

    if (_CrimsonVeins.w > 0 && front - d < 0.7) return 3;   // the head, while it shoots out
    float beat = frac(_CrimsonAt.w * 1.2 - d / 16.0);
    if (beat < 0.045) return 3;
    return across < width * 0.4 && k < 1.5 ? 2 : 1;
}

// How strongly the ball lights this dot, 0 to 1: brightest close by and on surfaces facing it, and the afterglow
// where it has been, dimmer and fading.
float BallLight(float3 p, float3 n)
{
    float best = 0;
    float3 to = _CrimsonBall.xyz - p;
    float d = length(to);
    if (_CrimsonBall.w > 0 && d < _CrimsonBall.w)
    {
        float face = saturate(dot(n, to / max(d, 0.001)) * 0.8 + 0.2);
        best = (1 - d / _CrimsonBall.w) * face;
    }
    float r = _CrimsonGlowShape.x, life = _CrimsonGlowShape.y;
    [loop] for (int i = 0; i < 32; i++)
    {
        float4 g = _CrimsonGlow[i];
        float age = _CrimsonAt.w - g.w;
        if (age < 0 || age > life) continue;
        float3 tg = g.xyz - p;
        float dg = length(tg);
        if (dg >= r) continue;
        float face = saturate(dot(n, tg / max(dg, 0.001)) * 0.8 + 0.2);
        best = max(best, (1 - dg / r) * face * 0.7 * (1 - age / life));
    }
    return best;
}

// A burn under the ball's path: along the floor beneath it, and a scorch line at its height on any wall it passed
// close to. (Up the wall from the floor to its height, at first, but a path along a wall then painted all of it.)
// White-hot where it has just been, cooling to scarlet then crimson, but staying. 0 none, 1 deep, 2 mid, 3 light, 4 white.
float Burn(float3 p, float3 n, float bayer)
{
    int count = (int)_CrimsonBurnShape.x;
    if (count < 2 || n.y < -0.5) return 0;
    float width = _CrimsonBurnShape.y;
    float best = 1e5, when = 0;
    [loop] for (int i = 0; i < count - 1; i++)
    {
        float4 a4 = _CrimsonBurn[i], b4 = _CrimsonBurn[i + 1];
        float2 ab = b4.xz - a4.xz;
        float t = saturate(dot(p.xz - a4.xz, ab) / max(dot(ab, ab), 0.0001));
        float3 q = lerp(a4.xyz, b4.xyz, t);
        float2 off = p.xz - q.xz;
        float d = length(off);
        if (abs(n.y) <= 0.5)
        {
            if (dot(n.xz, -off) < -0.05) continue;   // the far side of a wall
            d = length(float2(d, (p.y - q.y) * 1.5));   // a line at the height it flew past
        }
        else if (p.y > q.y + 0.15) continue;   // floors only below where it flew
        if (d >= best) continue;
        best = d;
        when = lerp(a4.w, b4.w, t);
    }
    if (best >= width) return 0;
    if (_CrimsonBurnShape.z > 0.5) return 4;
    float age = _CrimsonAt.w - when;
    float k = best / width;
    if (k < 0.35) return age < 0.12 ? 4 : age < 0.5 ? 3 : 2;
    return k < 0.7 || bayer > (k - 0.7) / 0.3 ? (age < 0.3 ? 2 : 1) : 0;
}

float BoilHash(float2 c) { return frac(sin(dot(c, float2(27.17, 61.93))) * 15731.743); }

// The floor boiling (Alex, 2026-12-28), like the staff's boiling shot: bubbles swelling and popping all over the floor and
// the bottoms of the walls, thicker and bigger near the ball. Each keeps its own steady pace, so nothing flickers as the
// ball moves. 0 none, 1 deep, 2 mid, 3 light.
float Boil(float3 p, float3 n, float2 grid, float bayer)
{
    if (n.y < -0.5) return 0;
    bool floorish = n.y > 0.5;
    float up = p.y - _CrimsonVeins.y;
    if (!floorish && (up > 0.8 || bayer < up / 0.8)) return 0;   // thinning out up the wall
    float near = _CrimsonBall.w > 0 ? saturate(1.0 - length(_CrimsonBall.xyz - p) / (_CrimsonBall.w * 1.3)) : 0;
    const float CELL = 7.0;
    float2 c = floor(grid / CELL);
    float h = BoilHash(c);
    if (h > 0.1 + 0.25 * near) return 0;   // a few, more near the ball (fewer since 2026-12-28: too busy)
    float2 at = (c + 0.25 + 0.5 * float2(frac(h * 7.31), BoilHash(c + 3.7))) * CELL;
    float speed = 0.3 + 0.4 * frac(h * 13.7);
    float phase = frac(_CrimsonAt.w * speed + h * 9.1);
    float d = length(grid + 0.5 - at);
    float big = 2.0 + 1.2 * near;
    if (phase < 0.8)
    {
        float r = phase / 0.8 * big;   // swelling
        if (abs(d - r) < 0.6) return phase > 0.55 ? 2 : 1;
        return 0;
    }
    // Popping: a broken ring of spatter flung out.
    float k = (phase - 0.8) / 0.2;
    float pr = big + k * 1.6;
    float a = atan2(grid.y + 0.5 - at.y, grid.x + 0.5 - at.x);
    if (abs(d - pr) < 0.6 && frac(a * 1.6 + h * 5.0) < 0.5) return k < 0.5 ? 3 : 2;
    return 0;
}

// A faint crimson haze drifting over the floor and the bottoms of the walls, two ways at once so it rolls, brighter
// near the ball, and a much fainter one across the ceiling (Alex, 2026-12-28). 0 none, 1 deep, 2 mid.
float Haze(float3 p, float3 n, float2 grid, float bayer)
{
    bool ceiling = n.y < -0.5;
    bool floorish = n.y > 0.5;
    float up = p.y - _CrimsonVeins.y;
    if (!floorish && !ceiling && (up > 1.0 || bayer < up)) return 0;   // thinning out up the wall
    float near = _CrimsonBall.w > 0 ? saturate(1.0 - length(_CrimsonBall.xyz - p) / (_CrimsonBall.w * 1.3)) : 0;
    float t = _CrimsonAt.w;
    float a = PushNoise(grid * 0.06 + float2(t * 0.25, t * 0.15));
    float b = PushNoise(grid * 0.13 - float2(t * 0.2, -t * 0.3) + 5.1);
    float amount = (a * 0.7 + b * 0.5 - 0.55) * (0.6 + near * 0.9);
    if (ceiling) amount = (a * 0.7 + b * 0.5 - 0.7) * (0.45 + near * 0.6);   // fainter and sparser
    if (amount <= bayer * 0.6) return 0;
    return amount > 0.35 ? 2 : 1;
}

// The tiles' own light lines glowing crimson, as if the room were heating up: a slow pulse rolling out from you,
// brighter near the ball. 0 none, 1 deep, 2 mid.
float Seams(half3 color, float3 p, float bayer)
{
    if (dot(color, half3(0.3, 0.6, 0.1)) < 0.12) return 0;   // only the tile's light parts
    float near = _CrimsonBall.w > 0 ? saturate(1.0 - length(_CrimsonBall.xyz - p) / (_CrimsonBall.w * 1.3)) : 0;
    float d = length(p.xz - _CrimsonVeins.xz);
    float pulse = 0.5 + 0.5 * sin(_CrimsonAt.w * 2.2 - d * 0.6);
    float amount = 0.25 + 0.35 * pulse + 0.5 * near;
    if (amount <= bayer) return 0;
    return amount > 0.75 ? 2 : 1;
}

float StarHash(float2 c) { return frac(sin(dot(c, float2(41.37, 17.91))) * 24634.6345); }

// A surface's own 2D grid of dots, as CrimsonDark makes it, for a point on that surface.
float2 SurfaceGrid(float3 at, float3 n)
{
    float3 c = floor((at + n * 0.01) / DITHER_DOT);
    return abs(n.y) > 0.5 ? c.xz : float2(c.x + c.z, c.y);
}

// A four-pointed star of arm length `size` dots at offset d (in dots) from its middle: 0 none, else a shade
// (4 white middle, 3 pale, 2 teal, 1 deep tip).
float StarShape(int2 d, int size)
{
    if (d.x == 0 && d.y == 0) return 4;
    int a = abs(d.x), b = abs(d.y);
    if ((a == 0 && b <= size) || (b == 0 && a <= size))
    {
        int r = max(a, b);
        return r == size ? (size >= 2 ? 1 : 2) : r == 1 ? 3 : 2;
    }
    if (size >= 3 && a == 1 && b == 1) return 1;   // the long star's diagonal glints
    return 0;
}

// The amulet's sky on this dot: 0 none, else a shade as StarShape's.
float Stars(float3 p, float3 n, float2 grid, float bayer, out bool glowOnly)
{
    glowOnly = false;
    float t = _CrimsonAt.w;
    float best = 0;
    // The wave (Alex, 2026-12-29): where its dome cuts a surface, a band of bright stars. The sky stays up behind it.
    bool front = false;
    if (_StarWave.w > 0) front = abs(length(p - _StarWave.xyz) - _StarWave.w) < 0.9;
    // Constellations: only those whose bounding sphere holds this dot (Alex, 2026-12-28: looping every star and
    // line on every pixel ran the GPU hot). In each, its lines first, then its stars over them.
    int figs = (int)_StarCounts.z;
    [loop] for (int f = 0; f < figs; f++)
    {
        float4 F = _StarFigs[f];
        float3 dv = p - F.xyz;
        if (dot(dv, dv) > F.w * F.w) continue;
        float4 S = _StarFigSpans[f];
        [loop] for (int j = (int)S.z; j < (int)S.w; j++)
        {
            float4 L = _StarLines[j];
            float age = t - L.z;
            if (age < 0) continue;
            float3 a = _StarPts[(int)L.x].xyz, b = _StarPts[(int)L.y].xyz;
            if (abs(dot(n, p - a)) > DITHER_DOT * 1.5 || abs(dot(n, p - b)) > DITHER_DOT * 1.5) continue;   // on this surface
            float2 ga = SurfaceGrid(a, n), gb = SurfaceGrid(b, n);
            float2 ab = gb - ga;
            float len2 = max(dot(ab, ab), 0.0001);
            float q = dot(grid - ga, ab) / len2;
            float drawn = saturate(age / 0.22);   // drawing itself out from the first star
            if (q < 0 || q > drawn) continue;
            float2 off = grid - (ga + ab * q);
            float w = max(abs(off.x), abs(off.y));
            // Faint (Alex, 2026-12-28: a hint of something): a dithered core, deep teal at low strength, flashing as
            // it draws; the sides only when drawn strongly. Strength in _StarSpread.z.
            float k = _StarSpread.z;
            if (w < 0.5 && (age < 0.3 || bayer < k * 1.3)) best = max(best, age < 0.3 ? 3 : (k > 0.6 ? 2 : 1));
            else if (w < 1.0 && bayer < (k - 0.6) * 0.9) best = max(best, 1);
        }
        [loop] for (int i = (int)S.x; i < (int)S.y; i++)
        {
            float4 P = _StarPts[i];
            float age = t - P.w;
            if (age < 0) continue;
            if (abs(dot(n, p - P.xyz)) > DITHER_DOT * 1.5) continue;
            float mag = _StarMag[i >> 2][i & 3];
            if (mag < 0) continue;   // an unseen point a line folds through, at the edge between two surfaces
            int2 d = (int2)(grid - SurfaceGrid(P.xyz, n));
            if (abs(d.x) > 12 || abs(d.y) > 12) continue;
            // Opening: a burst a size bigger for a moment, then breathing.
            float breathe = sin(t * (2.0 + i * 0.37) + i) > 0.6 ? 1 : 0;
            float k = _StarSpread.z;
            int size = (int)(1 + mag * (0.5 + k)) + (age < 0.15 ? 2 : breathe);
            float s = StarShape(d, size);
            if (s > 0) return max(age < 0.15 ? s : min(s, k < 0.5 ? 3 : 4), best);   // faint: no white middle once open
            // A dithered glow round the bright ones, fading with the strength.
            float r = length((float2)d), R = (4 + 3 * mag) * k;
            if (r < R && bayer < 0.45 * (1 - r / R) * k + 0.03) glowOnly = true;
        }
    }
    if (best > 0) return best;

    // The sparkles all over: one maybe in each 6x6 block of dots, once the spread has reached it.
    float dist = length(p - _CrimsonAt.xyz);
    if (dist > _StarSpread.x) return 0;
    const float CELL = 6.0;
    float2 c = floor(grid / CELL);
    float h = StarHash(c + floor(n.xz * 3.0) * 17.0);
    float density = front ? 0.85 : n.y < -0.5 ? 0.42 : 0.3;
    if (h > density) return 0;
    float2 at = c * CELL + 1 + floor(float2(frac(h * 7.31), StarHash(c + 5.3)) * (CELL - 2));
    int2 d = (int2)(grid - at);
    float phase = frac(t * lerp(0.4, 1.1, frac(h * 13.7)) + frac(h * 91.3));
    float tw = sin(phase * 6.2831853);
    bool big = frac(h * 53.1) < 0.18;
    // Just reached by the spread: opens bright.
    bool fresh = front || _StarSpread.x - dist < 1.2;
    int size = fresh ? 2 : tw > 0.75 ? (big ? 2 : 1) : tw > 0.2 ? (big ? 1 : 0) : -1;
    if (size < 0) return d.x == 0 && d.y == 0 && tw > -0.3 ? 1 : 0;   // a faint dot between twinkles
    if (size == 0) return d.x == 0 && d.y == 0 ? 2 : 0;
    return StarShape(d, size);
}

half3 CrimsonDark(half3 color, float3 ws, float3 n)
{
    float3 cell = floor((ws + n * 0.01) / DITHER_DOT);
    bool flat = abs(n.y) > 0.5;
    float2 grid = flat ? cell.xz : float2(cell.x + cell.z, cell.y);
    float bayer = Bayer4(grid);
    float3 p = (cell + 0.5) * DITHER_DOT;

    if (_DarkStyle > 3.5)
    {
        bool glowOnly;
        float star = Stars(p, n, grid, bayer, glowOnly);
        if (star > 0 && bayer < _CrimsonDark * 1.1)
        {
            if (_StarSpread.y > 0.5) return half3(1, 1, 1);
            // The amulet's own colors (linear): white, pale teal, teal, deep teal.
            return star > 3.5 ? half3(0.84, 1.0, 0.92) : star > 2.5 ? half3(0.30, 0.79, 0.64) : star > 1.5 ? half3(0.02, 0.58, 0.41) : half3(0.006, 0.13, 0.10);
        }
        if (glowOnly && bayer < _CrimsonDark) return half3(0.006, 0.13, 0.10);
        if (_CrimsonDark * 0.95 > bayer) return color * 0.08;
        return color * lerp(1.0, 0.35, saturate(_CrimsonDark));
    }

    if (_DarkStyle > 2.5)
    {
        float burn = Burn(p, n, bayer);
        if (burn > 0 && bayer < _CrimsonDark * 1.2)
            return burn > 3.5 ? half3(1, 1, 1) : burn > 2.5 ? _CrimsonLight.rgb : burn > 1.5 ? _CrimsonMid.rgb : _CrimsonDeep.rgb;
        float floorTouch = _CrimsonBurnShape.w;
        if (floorTouch > 0.5)
        {
            float f = floorTouch < 1.5 ? Boil(p, n, grid, bayer) : floorTouch < 2.5 ? Haze(p, n, grid, bayer) : Seams(color, p, bayer);
            if (f > 0 && bayer < _CrimsonDark * 1.2)
                return f > 2.5 ? _CrimsonLight.rgb : f > 1.5 ? _CrimsonMid.rgb : _CrimsonDeep.rgb;
        }
        // Lit by the ball: the surface's own pattern in scarlet, paler close in, dithered away at the edge.
        float lit = BallLight(p, n);
        if (lit > bayer * 0.8 + 0.03)
        {
            // Keeps the tile's pattern: its light parts lit, its dark parts (mortar) only just.
            half3 tint = lit > 0.55 ? _CrimsonLight.rgb : lit > 0.25 ? _CrimsonMid.rgb : _CrimsonDeep.rgb;
            return tint * saturate(dot(color, half3(0.3, 0.6, 0.1)) * 2.5 + 0.15);
        }
        if (_CrimsonDark * 0.95 > bayer) return color * 0.05;
        return color * lerp(1.0, 0.25, saturate(_CrimsonDark));
    }

    if (_DarkStyle > 1.5)
    {
        float vein = Veins(p, n);
        if (vein > 0 && bayer < _CrimsonDark * 1.5) return vein > 2.5 ? _CrimsonLight.rgb : vein > 1.5 ? _CrimsonMid.rgb : _CrimsonDeep.rgb;
        if (_CrimsonDark * 0.95 > bayer) return color * 0.08;
        return color * lerp(1.0, 0.35, saturate(_CrimsonDark));
    }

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
