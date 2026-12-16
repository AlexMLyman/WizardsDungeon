// Chunky colored pixels around the edges of the screen, for ScreenFeedback. Dithered rather than faded, and
// only drawn where there is something to see, so the middle of the view stays clear.
Shader "Custom/ScreenEdge"
{
    Properties
    {
        [HideInInspector] _MainTex ("Texture", 2D) = "white" {}
        _Color ("Color", Color) = (1,0,0,1)
        _InnerColor ("Inner Color", Color) = (0.5,0,0,1)
        _Reach ("Reach: left, right, top, bottom (screen heights)", Vector) = (0.2,0.2,0.2,0.2)
        _Strength ("Strength", Range(0,1)) = 1
        _Rows ("Pixel Rows (odd, so opposite edges match)", Float) = 101
        _Flames ("Flames", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off ZWrite Off ZTest Always
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _Color, _InnerColor;
            float4 _Reach;
            float _Strength, _Rows, _Flames;

            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };

            v2f vert(appdata_img v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord;
                return o;
            }

            float hash(float2 p)
            {
                p = frac(p * float2(0.1031, 0.1030));
                p += dot(p, p.yx + 33.33);
                return frac((p.x + p.y) * p.x);
            }

            float noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(hash(i), hash(i + float2(1,0)), f.x), lerp(hash(i + float2(0,1)), hash(i + float2(1,1)), f.x), f.y);
            }

            // The usual 4x4 ordered dither, made from two 2x2 ones.
            float bayer2(float2 p) { p = fmod(p, 2); return (p.x == p.y ? 0 : 2) + (p.y == 1 ? 1 : 0); }
            float bayer(float2 p) { return (bayer2(p) * 4 + bayer2(floor(p / 2)) + 0.5) / 16; }

            // Solid, then checkered, then even dots. The ordered dither makes S shapes in a band only a few pixels wide.
            float steps(float2 p, float amount)
            {
                p = fmod(p, 2);
                if (amount > 0.75) return 1;
                if (amount > 0.3) return p.x == p.y ? 1 : -1;
                return amount > 0 && p.x + p.y == 0 ? 1 : -1;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float aspect = _ScreenParams.x / _ScreenParams.y;
                // An odd number of columns too. With an even one, every other pixel can't fall the same way on both sides.
                float2 cells = float2(floor(_Rows * aspect * 0.5) * 2 + 1, _Rows);
                float2 cell = min(floor(i.uv * cells), cells - 1);
                float2 p = (cell + 0.5) / _Rows; // in screen heights
                float2 q = (cells - cell - 0.5) / _Rows; // the same, from the right and the top
                float time = floor(_Time.y * 20) / 20;

                float4 reach = max(_Reach, 0.0001);
                float tongues = noise(float2(cell.x * 0.13, cell.y * 0.07 - time * 4));
                reach.w *= lerp(1, 0.35 + 1.1 * tongues, _Flames);

                float4 near = saturate(1 - float4(p.x, q.x, q.y, p.y) / reach);
                float amount = (1 - (1 - near.x) * (1 - near.y) * (1 - near.z) * (1 - near.w)) * _Strength;

                // Embers rising out of the flames.
                float2 ember = float2(cell.x, cell.y - floor(time * (25 + 20 * hash(cell.xx))));
                bool isEmber = _Flames > 0 && hash(ember + 7) > 0.99 && p.y < _Reach.w * 1.6 && hash(cell.xx + 3) < _Strength;

                bool flame = _Flames > 0 && near.w >= max(near.x, near.y);
                clip(isEmber ? 1 : flame ? amount - bayer(cell) : steps(cell, amount));
                fixed4 color = isEmber || amount > 0.55 ? _Color : _InnerColor;
                return color;
            }
            ENDCG
        }
    }
}
