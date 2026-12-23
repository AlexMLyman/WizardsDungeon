// The electric bomb's field, drawn by every surface inside its reach: EnvironmentTile and Lava.
// Include after Dither.hlsl and PushRing.hlsl (it borrows PushNoise), and use while _ShockAt.w is above 0.
#ifndef ELECTRIC_FIELD_INCLUDED
#define ELECTRIC_FIELD_INCLUDED

// Set by ElectricBomb: the middle of its sphere (just off where it splatted) and its radius (0 when there is none), then its strength (0 to 1),
// how far the landing shockwave has come (0 when it's over), a number that changes 20 times a second so the
// cracks jump around, and the shockwave's width.
// Then the glass: how strongly surfaces seen through the sphere are tinted, the sphere's radius as it grows,
// and 1 to leave out the cracks.
float4 _ShockAt, _ShockShape, _ShockGlass;
half4 _ShockLight, _ShockMid, _ShockDark;

// Every surface inside the sphere: jagged cracks running out from the point nearest the middle over a
// dithered haze, all of it crackling, with a bright rim where the sphere cuts the surface. Surfaces with the
// middle well behind them (the far side of a wall) are left alone; the sides of a column it hit are not.
half3 ElectricField(half3 color, float3 ws, float3 n)
{
    const float size = DITHER_DOT;
    const float TAU = 6.2831853;
    float3 cell = floor((ws + n * 0.01) / size);
    float3 off = (cell + 0.5) * size - _ShockAt.xyz;
    float d = length(off);
    float reach = _ShockAt.w;

    // The tint: how much of the line of sight to this surface runs through the sphere.
    if (_ShockGlass.x > 0)
    {
        float3 toWs = ws - _WorldSpaceCameraPos;
        float len = length(toWs);
        float3 dir = toWs / len;
        float3 oc = _ShockAt.xyz - _WorldSpaceCameraPos;
        float along = dot(oc, dir);
        float r = _ShockGlass.y;
        float b2 = dot(oc, oc) - along * along;
        if (b2 < r * r)
        {
            float h = sqrt(r * r - b2);
            float chord = clamp(along + h, 0, len) - clamp(along - h, 0, len);
            color = lerp(color, _ShockDark.rgb, saturate(_ShockGlass.x * chord / (2 * r)));
        }
    }

    if (d >= reach) return color;
    if (dot(n, off) > 1.0) return color;   // the middle is more than a meter behind this surface: the far side of a wall
    float2 grid = abs(n.y) > 0.5 ? cell.xz : float2(cell.x + cell.z, cell.y);

    float t = d / reach;
    float strength = _ShockShape.x;
    float seed = _ShockShape.z;
    // Angle around the point of this surface nearest the middle, in the surface's own plane, so the cracks
    // spread across walls and the sides of columns as well as floors.
    float3 side = abs(n.y) > 0.5 ? float3(1, 0, 0) : normalize(cross(float3(0, 1, 0), n));
    float3 other = cross(n, side);
    float a = atan2(dot(off, other), dot(off, side)) / TAU + 0.5;

    // Haze: patchy, thinning out towards the edge.
    float amount = strength * 0.5 * pow(1 - t, 0.6) * (PushNoise(grid * 0.35 + seed * 7.3) > 0.35 ? 1 : 0.45);

    // Main cracks: wobbling spokes about two dots wide, broken up here and there.
    const float spokes = 9;
    float wob = (PushNoise(float2(d * 1.6 + seed * 3.1, a * 4 + seed * 1.7)) - 0.5) * 1.1;
    float u = frac(a * spokes + wob + seed * 0.37);
    float halfWidth = clamp(0.1 * spokes / (TAU * max(d, 0.25)), 0.003, 0.25);
    bool cracks = _ShockGlass.z < 0.5;
    if (cracks && abs(u - 0.5) < halfWidth && PushNoise(float2(a * 50 + seed * 5, d * 2.5)) > 0.22)
        amount = max(amount, strength * (1.05 - 0.4 * t));

    // Finer branches further out.
    const float twigs = 23;
    float wob2 = (PushNoise(float2(d * 3 + seed * 2.3, a * 9 - seed)) - 0.5) * 1.4;
    float u2 = frac(a * twigs + wob2 + seed * 0.61);
    float halfWidth2 = clamp(0.06 * twigs / (TAU * max(d, 0.25)), 0.003, 0.2);
    if (cracks && t > 0.3 && abs(u2 - 0.5) < halfWidth2 && PushNoise(float2(a * 90 - seed * 3, d * 4)) > 0.45)
        amount = max(amount, strength * 0.6);

    // The rim: where the sphere cuts the surface, so its size reads in 3D.
    if (t > 0.93 && PushNoise(float2(a * 70 + seed * 2, d)) > 0.3) amount = max(amount, strength * 0.85);

    // The shockwave as it lands: a bright band racing out to the edge.
    float front = _ShockShape.y;
    if (front > 0)
    {
        float k = 1 - (front - d) / _ShockShape.w;
        if (k > 0 && k < 1) amount = max(amount, 1.1 * k * (PushNoise(float2(a * 30, seed)) > 0.15 ? 1 : 0.5));
    }

    if (amount <= Bayer4(grid)) return color;
    return amount > 0.72 ? _ShockLight.rgb : amount > 0.34 ? _ShockMid.rgb : _ShockDark.rgb;
}

#endif
