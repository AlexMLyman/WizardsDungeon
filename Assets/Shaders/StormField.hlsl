// The storm staff's special (StormCall): a storm cloud over everything around the player, drawn by every
// surface under it: EnvironmentTile and Lava.
// Include after Dither.hlsl and PushRing.hlsl (it borrows PushNoise), and use while _StormAt.w is above 0.
#ifndef STORM_FIELD_INCLUDED
#define STORM_FIELD_INCLUDED

// Set by StormCall: the middle of the storm (on the floor) and how far it has spread (0 when there is none); then
// how strong it is (0 to 1, fading at the end), the height of the cloud, the time, and 1 while it's still spreading.
float4 _StormAt, _StormShape;
// Where bolts landed, and how long ago (below 0 for none).
float4 _StormHits[6];
half4 _StormLight, _StormMid, _StormDark;

float StormHash(float2 c) { return frac(sin(dot(c, float2(27.17, 113.91))) * 43758.5453); }

// Ceilings under it churn with a dithered storm cloud, flickering with light. Floors and walls under it are
// dimmed, as if in its shadow. A bright front races out as it spreads, and the surfaces round each bolt flash.
// Surfaces facing away from the middle (the far side of a wall) are left alone.
half3 StormField(half3 color, float3 ws, float3 n)
{
    const float size = DITHER_DOT;
    float3 cell = floor((ws + n * 0.01) / size);
    float3 p = (cell + 0.5) * size;
    float2 off = p.xz - _StormAt.xz;
    float d = length(off);
    float reach = _StormAt.w;
    if (d >= reach) return color;
    float top = _StormShape.y;
    if (p.y < _StormAt.y - 1.5 || p.y > top + 2.0) return color;
    if (dot(n.xz, off) > 1.0) return color;
    bool floorish = n.y > 0.5, ceiling = n.y < -0.5;
    float2 grid = (floorish || ceiling) ? cell.xz : float2(cell.x + cell.z, cell.y);
    float t = d / reach;
    float strength = _StormShape.x;
    float time = _StormShape.z;
    float bayer = Bayer4(grid);

    // Where a bolt lands: a bright ring racing out, lighting what's inside it, then gone.
    for (int i = 0; i < 6; i++)
    {
        float4 h = _StormHits[i];
        if (h.w < 0 || h.w > 0.4) continue;
        float dd = distance(p, h.xyz);
        float r = 0.4 + h.w * 7.0;
        if (dd > r + 0.2) continue;
        float k = 1 - h.w / 0.4;
        if (abs(dd - r) < 0.2 && k > bayer * 0.6) return _StormLight.rgb;
        if (k * (1 - dd / (r + 0.2)) * 1.4 > bayer) return k > 0.6 ? _StormLight.rgb : _StormMid.rgb;
    }

    // The front, while it spreads.
    if (_StormShape.w > 0 && d > reach - 0.45)
        if (0.75 > bayer) return ceiling ? _StormLight.rgb : _StormMid.rgb;

    if (ceiling)
    {
        float churn = PushNoise(grid * 0.07 + float2(time * 0.6, time * 0.35)) * 0.6 + PushNoise(grid * 0.19 - time * 0.9) * 0.4;
        float edge = saturate((1 - t) * 5);
        float amount = strength * edge * (0.3 + churn * 0.9);
        if (amount <= bayer) return color;
        // Flickers of light in patches, deep in the cloud.
        if (churn > 0.55 && StormHash(floor(grid / 12) + floor(time * 14)) < 0.06) return _StormLight.rgb;
        return amount > 0.85 ? _StormMid.rgb : _StormDark.rgb;
    }

    // Its shadow: dimmer towards the middle.
    float shade = strength * 0.6 * (1 - t * t);
    if (shade <= bayer) return color;
    return color * 0.35 + _StormDark.rgb * 0.06;
}

#endif
