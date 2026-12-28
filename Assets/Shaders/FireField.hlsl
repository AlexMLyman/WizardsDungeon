// A fire potion's blast, drawn by every surface inside its sphere: EnvironmentTile and Lava.
// Include after Dither.hlsl and PushRing.hlsl (it borrows PushNoise), and use while _FireAt.w is above 0.
#ifndef FIRE_FIELD_INCLUDED
#define FIRE_FIELD_INCLUDED

// Set by FireBlast: the middle of its sphere and its radius (0 when there is none), then how strongly it burns
// (0 to 1), how far the whoosh has come (0 once it's out), a number that changes 12 times a second so the
// flames flicker, and the whoosh band's width.
float4 _FireAt, _FireShape;
half4 _FireLight, _FireMid, _FireDark;

// Flames on every surface inside the sphere: flickering patches on floors, tongues licking up walls (thinning
// with height), a ragged rim where the sphere meets the surface, and the whoosh racing out as it shatters.
// Surfaces with the middle well behind them (the far side of a wall) are left alone.
half3 FireField(half3 color, float3 ws, float3 n)
{
    const float size = DITHER_DOT;
    float3 cell = floor((ws + n * 0.01) / size);
    float3 off = (cell + 0.5) * size - _FireAt.xyz;
    float d = length(off);
    float reach = _FireAt.w;
    if (d >= reach) return color;
    if (dot(n, off) > 1.0) return color;
    bool floorish = abs(n.y) > 0.5;
    float2 grid = floorish ? cell.xz : float2(cell.x + cell.z, cell.y);

    float t = d / reach;
    float strength = _FireShape.x;
    float seed = _FireShape.z;
    // On walls it all thins with height, rim and whoosh included, as the frost does: it's where things burned,
    // not a sphere.
    float rise = 1;
    if (!floorish) rise = saturate(1.1 - (ws.y - (_FireAt.y - 0.3)) / 1.6);
    float amount;
    if (floorish)
    {
        // Patches that flare and die down, thinning towards the edge.
        float flick = PushNoise(grid * 0.4 + float2(seed * 1.7, seed * 2.9));
        float body = PushNoise(grid * 0.12 + 3.1);
        amount = strength * (flick * 1.3 - 0.2) * (1.15 - t * 0.6) * (body > 0.3 ? 1 : 0.55);
    }
    else
    {
        // Tongues licking up the wall: noise rising over time, fading out with height above the middle.
        float lick = PushNoise(float2(grid.x * 0.55, grid.y * 0.3 - seed * 0.9));
        amount = strength * (lick * 1.4 - 0.25) * rise * (1.1 - t * 0.5);
    }

    // The rim, ragged.
    if (t > 0.92 && PushNoise(float2(dot(off, float3(1, 0.7, 1.3)) * 9 + seed, d)) > 0.35) amount = max(amount, strength * 0.55 * rise * rise);

    // The whoosh as it shatters: a hot band racing out.
    float front = _FireShape.y;
    if (front > 0)
    {
        float k = 1 - (front - d) / _FireShape.w;
        if (k > 0 && k < 1) amount = max(amount, 1.1 * k * rise);
    }

    if (amount <= Bayer4(grid)) return color;
    return amount > 0.75 ? _FireLight.rgb : amount > 0.4 ? _FireMid.rgb : _FireDark.rgb;
}

#endif
