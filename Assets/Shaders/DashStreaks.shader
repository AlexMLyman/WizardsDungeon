// Streaks of light flying past the camera during a dash (see DashStreakVisual, which builds the mesh
// and sets the values marked "script"). They are 3D lines, so perspective makes each direction look
// different: outward from the middle going forward, inward going back, and across the screen going
// sideways. They follow the view, not the world, so the middle is always the middle of the screen. No transparency: hard pixels with a black outline.
Shader "Custom/DashStreaks"
{
    Properties
    {
        _Color ("Color", Color) = (1, 0.96, 0.88, 1)
        _Width ("Width (m)", Float) = 0.026
        _ClearForward ("Clear Circle, Forward/Back", Range(0, 1)) = 0.52
        _ClearSide ("Clear Band, Sideways", Range(0, 1)) = 0.3
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Transparent+100" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Cull Off
        ZWrite Off
        ZTest Always // never hidden by a nearby wall

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            #define SPAN 14.0 // meters of streaks along the dash, before they repeat

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Width;
                float _ClearForward;
                float _ClearSide;
            CBUFFER_END

            // script
            float4 _DashDir;      // x: towards the right of the view, y: towards the front. Length 1
            float _DashTravel;    // meters moved so far
            float _DashLength;    // streak length in meters
            float _DashAmount;    // 0..1, share of the streaks showing

            struct Attributes
            {
                float3 positionOS : POSITION; // x: 0 front end, 1 tail. y: -1 or 1 across
                float4 seed : TEXCOORD0;      // random, the same for a whole streak
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 streak : TEXCOORD0;             // pixels along, -1..1 across, streak length in pixels
                nointerpolation float clearRadius : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                float4 r = input.seed;
                bool sideways = abs(_DashDir.x) > 0.5;

                // The view without its lean, so the streaks tilt with the room when the camera leans.
                float3 front = -UNITY_MATRIX_V[2].xyz;
                float3 right = cross(float3(0, 1, 0), front);
                right = dot(right, right) > 0.001 ? normalize(right) : UNITY_MATRIX_V[0].xyz;
                float3 up = cross(front, right);
                float3 dir = right * _DashDir.x + front * _DashDir.y;
                float3 beside = front * abs(_DashDir.x) - right * _DashDir.y * (_DashDir.x < 0 ? -1 : 1);

                // Where the line passes the camera. Forward and back: a tube around it. Sideways:
                // in front of it, above and below eye level, which leaves a clear band in between.
                float angle = r.x * 6.2832;
                float radius = lerp(0.8, 2.6, r.y);
                float3 tube = (beside * cos(angle) + up * sin(angle)) * radius;
                float depth = lerp(1.2, 3.4, r.y);
                float slope = lerp(_ClearSide, 1, abs(r.x * 2 - 1)) * (r.x < 0.5 ? -1 : 1);
                float3 sheet = (beside + up * slope) * depth;
                float3 offset = sideways ? sheet : tube;

                float along = frac(r.z - _DashTravel / SPAN) * SPAN - SPAN * 0.5 + _DashDir.y * 5;
                float len = _DashLength * lerp(0.6, 1.3, r.w);
                float3 p = offset + dir * (along + input.positionOS.x * len); // relative to the camera
                float3 across = normalize(cross(dir, p));
                p += across * input.positionOS.y * _Width;

                o.positionCS = TransformWorldToHClip(_WorldSpaceCameraPos + p);
                if (frac(r.w * 7.31 + r.x * 3.17) >= _DashAmount * (sideways ? 0.6 : 1)) o.positionCS = float4(0, 0, 0, 1); // hidden
                o.streak = float3(input.positionOS.x * len / _Width, input.positionOS.y, len / _Width);
                // A ragged edge: most streaks stop well short of the middle and a few reach further in.
                float reach = sqrt(frac(r.w * 13.7 + r.y * 5.1));
                o.clearRadius = sideways ? 0 : _ClearForward * lerp(0.55, 1.4, reach);
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                // Forward and back: keep the middle of the screen clear for aiming.
                float2 screen = (input.positionCS.xy / _ScaledScreenParams.xy * 2 - 1);
                screen.x *= _ScaledScreenParams.x / _ScaledScreenParams.y;
                clip(length(screen) - input.clearRadius);

                // Solid at the front, then broken into shorter and shorter dashes towards the tail.
                float pixel = floor(input.streak.x);
                float t = input.streak.x / input.streak.z;
                float in12 = pixel - floor(pixel / 12) * 12;
                float on = t < 0.55 ? 12 : t < 0.75 ? 9 : t < 0.9 ? 6 : 3;
                clip(on - 0.5 - in12);

                half inside = step(abs(input.streak.y), 0.55);
                return half4(_Color.rgb * inside, 1);
            }
            ENDHLSL
        }
    }
}
