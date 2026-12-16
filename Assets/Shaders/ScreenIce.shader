// Shards of ice around the edges of the screen, for ScreenFeedback. They get longer and lean inwards towards the
// corners. They grow, hold still, and melt away in dots. Pixels are the same size as ScreenEdge's, and opposite
// edges mirror each other.
Shader "Custom/ScreenIce"
{
    Properties
    {
        [HideInInspector] _MainTex ("Texture", 2D) = "white" {}
        _Color ("Edges of the shards", Color) = (0.808,0.949,1,1)
        _MidColor ("Light side", Color) = (0.439,0.722,0.91,1)
        _InnerColor ("Dark side", Color) = (0.204,0.408,0.69,1)
        _Ice ("Grown, not melted, how solid, length of the corners", Vector) = (1,1,0.75,9)
        _Rows ("Pixel Rows (odd, so opposite edges match)", Float) = 101
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off ZWrite Off ZTest Always

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "Dither.hlsl"

            #define SPACING 7.6 // pixels from one shard to the next

            fixed4 _Color, _MidColor, _InnerColor;
            float4 _Ice;
            float _Rows;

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

            // The shards along one edge. Short ones are in front of long ones.
            void shards(float along, float fromEdge, float edge, inout float shortest, inout float side)
            {
                float nearest = floor((along + 2) / SPACING);
                for (int j = -3; j <= 2; j++)
                {
                    float i = nearest + j;
                    if (i < 0) continue;
                    float2 seed = float2(i * 7 + 3, edge * 31 + 11);
                    float start = i * SPACING - 2;
                    float corner = exp(-pow(max(start, 0) / 15, 2));
                    float size = lerp(3, 7.5, hash(seed)) + _Ice.w * corner;
                    float length = size * _Ice.x;
                    if (size >= shortest || fromEdge >= length || length < 1) continue;

                    float width = lerp(7, 12, hash(seed + 1)) * (1 + 0.25 * corner);
                    float lean = lerp(lerp(-0.1, 0.3, hash(seed + 2)), 0.45, corner);
                    float middle = start + width * 0.5 + lean * fromEdge;
                    float off = along - middle, halfWidth = width * 0.5 * (1 - fromEdge / length);
                    if (abs(off) > halfWidth) continue;
                    shortest = size;
                    side = off >= 0 ? 0 : -off > halfWidth - 1 ? 2 : 1;
                }
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 cells = float2(floor(_Rows * _ScreenParams.x / _ScreenParams.y * 0.5) * 2 + 1, _Rows);
                float2 cell = min(floor(i.uv * cells), cells - 1);
                cell = min(cell, cells - 1 - cell); // mirrored, so count from the nearest edges
                clip(7.5 + _Ice.w - min(cell.x, cell.y)); // nothing reaches further in than this

                float dots = Bayer4(cell);
                clip(_Ice.y - dots);
                float shortest = 1000, side = 0;
                shards(cell.x, cell.y, 0, shortest, side);
                shards(cell.y, cell.x, 1, shortest, side);
                clip(999 - shortest);
                if (side > 1.5) return _Color;
                clip(_Ice.z - dots); // the world shows through between the dots
                return side > 0.5 ? _MidColor : _InnerColor;
            }
            ENDHLSL
        }
    }
}
