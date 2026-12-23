// An ice potion's frost, drawn by every surface inside it: EnvironmentTile and Lava.
// Include after Dither.hlsl and PushRing.hlsl (it borrows PushNoise), and use while _IceAt.w is above 0.
#ifndef FROST_FIELD_INCLUDED
#define FROST_FIELD_INCLUDED

// Set by IceBurst: the middle of the frost and its radius (0 when there is none), then how strong it is (0 to 1,
// melting away at the end), how far the frost front has come while it spreads (0 once it's out), a number that
// changes now and then so glints come and go, and the front's width.
float4 _IceAt, _IceShape;
half4 _IceLight, _IceMid, _IceDark;

float FrostHash(float2 c) { return frac(sin(dot(c, float2(41.37, 289.11))) * 13758.5453); }

// Frost over everything inside: needles of ice radiating out from the middle on floors, feathering up walls and
// thinning with height, a crisp rim, glints winking on and off, and a bright front racing out as it spreads.
// Once it's out it holds still; it melts away from the edge in. Surfaces with the middle well behind them (the
// far side of a wall) are left alone.
half3 FrostField(half3 color, float3 ws, float3 n)
{
    const float size = DITHER_DOT;
    float3 cell = floor((ws + n * 0.01) / size);
    float3 off = (cell + 0.5) * size - _IceAt.xyz;
    float d = length(off);
    float reach = _IceAt.w;
    if (d >= reach) return color;
    if (dot(n, off) > 1.0) return color;
    bool floorish = abs(n.y) > 0.5;
    float2 grid = floorish ? cell.xz : float2(cell.x + cell.z, cell.y);
    float t = d / reach;
    float strength = _IceShape.x;

    // Needles: straight streaks, pointing out from the middle on floors and up on walls, each clump of them
    // turned a little its own way.
    float2 clump = floor(grid / 6.0);
    float turn = (FrostHash(clump) - 0.5) * 0.9;
    float2 way = floorish ? normalize(off.xz + 0.0001) : float2(0.25, 1.0);
    float c = cos(turn), s = sin(turn);
    way = float2(way.x * c - way.y * s, way.x * s + way.y * c);
    float2 across = float2(-way.y, way.x);
    float lane = dot(grid, across);
    float along = dot(grid, way);
    float needle = frac(lane * 0.34 + FrostHash(floor(lane * 0.34) + clump) * 3.0);
    float broken = PushNoise(float2(floor(lane * 0.34) * 1.7, along * 0.12) + clump);
    bool onNeedle = needle < 0.3 && broken > 0.35;

    // On walls it all thins with height, rim and front included: it's where things froze, not a sphere.
    float rise = 1;
    if (!floorish) rise = saturate(1.15 - (ws.y - (_IceAt.y - 0.3)) / 1.5);
    float amount = strength * (floorish ? 0.5 + (onNeedle ? 0.45 : 0.0) : (0.4 + (onNeedle ? 0.5 : 0.0)) * rise) * (1.1 - t * 0.35);

    // Melting: from the edge in.
    if (t > strength * 1.1) amount *= 0.25;

    // The rim, crisp.
    if (t > 0.94) amount = max(amount, strength * 0.7 * rise * rise);

    // The front racing out as it spreads.
    float front = _IceShape.y;
    if (front > 0)
    {
        if (d > front) return color;
        float k = 1 - (front - d) / _IceShape.w;
        if (k > 0) amount = max(amount, 1.2 * k * rise);
    }

    if (amount <= Bayer4(grid)) return color;
    // Glints winking on and off.
    if (onNeedle && FrostHash(cell.xz + cell.y * 3.1 + _IceShape.z) < 0.02) return _IceLight.rgb;
    return amount > 0.85 ? _IceLight.rgb : amount > 0.5 ? _IceMid.rgb : _IceDark.rgb;
}

#endif
