// Shared by everything in the world that is dithered, so that all of it has dots of the same size.
// MagicBarrier counts its dots across the doorway instead (32 over 3 m), which comes to the same.
#ifndef WORLD_DITHER_INCLUDED
#define WORLD_DITHER_INCLUDED

#define DITHER_DOT 0.09375 // meters: half a pixel of the 3 m, 16 pixel tiles

float Bayer2(float2 p) { return (p.x == p.y ? 0 : 2) + (p.y == 1 ? 1 : 0); }

// The usual 4x4 ordered dither, between 0 and 1. Takes whole numbers: which dot this is.
float Bayer4(float2 p)
{
    p -= floor(p / 4) * 4;
    return (Bayer2(p - floor(p / 2) * 2) * 4 + Bayer2(floor(p / 2)) + 0.5) / 16;
}

#endif
