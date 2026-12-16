// Points at whatever just hit the player: an arc around the crosshair, and a streak in from the screen's edge.
// Solid square pixels, drawn by ScreenFeedback on an image covering the whole screen.
Shader "Custom/HitDirection"
{
    Properties
    {
        [HideInInspector] _MainTex ("Texture", 2D) = "white" {}
        _Color ("Color", Color) = (1,0,0,1)
        _Outline ("Outline", Color) = (0.3,0,0,1)
        _Direction ("Direction on screen", Vector) = (0,1,0,0)
        _Arc ("Arc: radius, half width, half angle, size", Vector) = (0.24,0.014,0.45,1)
        _Slash ("Slash: length, half width at the edge, size", Vector) = (0.3,0.07,1,0)
        _Rows ("Pixel Rows", Float) = 180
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

            fixed4 _Color, _Outline;
            float4 _Direction, _Arc, _Slash;
            float _Rows;

            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };

            v2f vert(appdata_img v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float aspect = _ScreenParams.x / _ScreenParams.y;
                float2 p = (i.uv - 0.5) * float2(aspect, 1);
                p = (floor(p * _Rows) + 0.5) / _Rows; // square pixels, in screen heights from the middle
                float2 d = _Direction.xy;
                float along = dot(p, d), across = abs(p.x * d.y - p.y * d.x);

                // Negative is inside. The arc is thickest in the middle and narrows to points.
                float angle = atan2(across, along) / _Arc.z;
                float arc = _Arc.w > 0 && angle < 1
                    ? abs(length(p) - _Arc.x) - _Arc.y * _Arc.w * sqrt(1 - angle) : 1;

                // The streak starts wide at the edge of the screen and narrows towards the middle.
                float edge = min(0.5 * aspect / max(abs(d.x), 0.0001), 0.5 / max(abs(d.y), 0.0001));
                float inner = edge - max(_Slash.x * _Slash.z, 0.0001);
                float t = (along - inner) / (edge - inner);
                float slash = _Slash.z > 0 && t > 0 ? across - _Slash.y * _Slash.z * t : 1;

                float inside = min(arc, slash);
                clip(-inside);
                return inside > -1 / _Rows ? _Outline : _Color;
            }
            ENDCG
        }
    }
}
