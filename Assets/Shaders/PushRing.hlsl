// The ring of the push spell, drawn by every surface it crosses: EnvironmentTile and Lava.
// Include after Dither.hlsl, and use while _PushRing.w is above 0.
#ifndef PUSH_RING_INCLUDED
#define PUSH_RING_INCLUDED

// Set by PushWave: the player's feet and how far the ring has come (0 when there is none), then its
// width, how far it climbs walls, its strength and a random number.
float4 _PushRing, _PushShape;
half4 _PushFront, _PushMiddle, _PushBack;
// The floors around the player, from LevelNav.WriteGround, and the corner they start from with the cell size in w (0 when there are none).
TEXTURE2D_FLOAT(_PushGround);
float4 _PushGroundFrom;
#define GROUND_ACROSS 9
#define GROUND_LAYERS 4

float PushHash(float2 p)
{
    p = frac(p * float2(0.1031, 0.1030));
    p += dot(p, p.yx + 33.33);
    return frac((p.x + p.y) * p.x);
}

float PushNoise(float2 p)
{
    float2 i = floor(p), f = frac(p);
    f = f * f * (3 - 2 * f);
    return lerp(lerp(PushHash(i), PushHash(i + float2(1,0)), f.x), lerp(PushHash(i + float2(0,1)), PushHash(i + float2(1,1)), f.x), f.y);
}

float4 PushGround(int3 cell)
{
    if (any(cell < 0) || any(cell >= int3(GROUND_ACROSS, GROUND_LAYERS, GROUND_ACROSS))) return 0;
    return LOAD_TEXTURE2D_LOD(_PushGround, int2(cell.x, cell.y * GROUND_ACROSS + cell.z), 0);
}

// How strong the push ring is on this surface: full on floors, and fading up walls from the floor next to them.
float PushClimb(float3 p, float3 n)
{
    float above = p.y - _PushRing.y;
    if (n.y > 0.5) return above < 4.5 ? 1 : 0;
    if (_PushGroundFrom.w > 0 && above > 0)
    {
        float size = _PushGroundFrom.w;
        float3 at = (p - _PushGroundFrom.xyz) / size;
        // The side of a ledge it goes over.
        if (above < size && abs(n.y) < 0.5 && PushGround(int3(floor(at - n * 0.5)) + int3(0, 1, 0)).a > 0) return 1;
        int3 cell = int3(floor(at + n * 0.02));
        float4 ground = PushGround(cell);
        if (ground.a == 0) { cell.y--; ground = PushGround(cell); } // just above the top of a ramp
        if (ground.a == 0) return 0;
        float2 off = (at.xz - cell.xz - 0.5) * size;
        above = (at.y - cell.y) * size - ground.r - dot(off, ground.gb);
    }
    return pow(saturate(1 - max(above, 0) / _PushShape.y), 0.6);
}

// The ring of the push spell: brightest at the front, thinning out behind.
half3 PushRing(half3 color, float3 ws, float3 n)
{
    const float size = DITHER_DOT;
    float3 cell = floor((ws + n * 0.01) / size);
    float3 from = (cell + 0.5) * size - _PushRing.xyz;
    float dist = length(from.xz);
    float2 way = from.xz / max(dist, 0.001) + 1 + _PushShape.w;
    float front = _PushRing.w * (1 + (PushNoise(way * 2.5) - 0.5) * 0.2 + (PushNoise(way * 9) - 0.5) * 0.09);
    float k = 1 - (front - dist) / _PushShape.x;
    if (k <= 0 || k >= 1) return color;

    float amount = pow(abs(k), 1.3) * 1.05 * _PushShape.z;
    amount *= PushNoise(way * 6 + dist * 0.8) > 0.2 ? 1 : 0.45; // patchy
    amount *= PushClimb((cell + 0.5) * size, n);

    float2 grid = abs(n.y) > 0.5 ? cell.xz : float2(cell.x + cell.z, cell.y);
    if (amount <= Bayer4(grid)) return color;
    return amount > 0.72 ? _PushFront.rgb : amount > 0.34 ? _PushMiddle.rgb : _PushBack.rgb;
}

#endif
