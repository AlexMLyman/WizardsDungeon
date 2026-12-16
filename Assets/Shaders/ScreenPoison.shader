// Poison around the edges of the screen, for ScreenFeedback: a dark layer over a light one, each with wide, slow
// waves that drift opposite ways. Pixels are the same size as ScreenEdge's, and opposite edges mirror each other.
Shader "Custom/ScreenPoison"
{
    Properties
    {
        [HideInInspector] _MainTex ("Texture", 2D) = "white" {}
        _Color ("Light", Color) = (0.345,0.745,0.204,1)
        _InnerColor ("Dark", Color) = (0.078,0.345,0.149,1)
        _Size ("How far in it comes (screen heights)", Float) = 0.05
        _Waves ("Waves: height, seconds to pass. Then how solid the dark layer is", Vector) = (0.45,3,0.5,0)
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

            fixed4 _Color, _InnerColor;
            float4 _Waves;
            float _Size, _Rows;

            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };

            v2f vert(appdata_img v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord;
                return o;
            }

            // Two wide waves that go opposite ways, so that the shape keeps changing. Between -1 and 1.
            float2 wave(float2 along, float time, float offset)
            {
                return 0.62 * sin(UNITY_TWO_PI * (along / 0.62 - time + offset))
                     + 0.38 * sin(UNITY_TWO_PI * (along / 0.41 + time * 0.5 + 0.3 + offset * 2));
            }

            // 1 at the edge of the screen, 0 where the layer ends.
            float layer(float2 fromEdge, float2 fromMiddle, float size, float time, float offset)
            {
                float2 reach = size * float2(1, 0.8) * (1 + _Waves.x * wave(fromMiddle.yx, time, offset + float2(0, 0.37)));
                float2 near = saturate(1 - fromEdge / max(reach, 0.0001));
                return 1 - (1 - near.x) * (1 - near.y);
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 cells = float2(floor(_Rows * _ScreenParams.x / _ScreenParams.y * 0.5) * 2 + 1, _Rows);
                float2 cell = min(floor(i.uv * cells), cells - 1);
                cell = min(cell, cells - 1 - cell); // mirrored, so count from the nearest edges
                float2 fromEdge = (cell + 0.5) / _Rows;
                float2 fromMiddle = ((cells - 1) * 0.5 - cell) / _Rows;
                float time = _Time.y / _Waves.y;

                float light = layer(fromEdge, fromMiddle, _Size * 1.5, time, 0);
                float dark = layer(fromEdge, fromMiddle, _Size, -time, 0.5);
                float dots = Bayer4(cell);
                clip(max(light - dots * 0.6, dark) - 0.0001);
                if (dark <= dots * 0.4) return _Color;
                clip(_Waves.z - dots); // the world shows through between the dots
                return _InnerColor;
            }
            ENDHLSL
        }
    }
}
