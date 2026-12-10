Shader "Subject22/Location Veil"
{
    Properties
    {
        _VeilSize ("Veil Size", Vector) = (1,1,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _VeilSize;
            CBUFFER_END

            struct Attributes { float3 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float2 uv : TEXCOORD1; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.uv = input.uv;
                return output;
            }

            float Noise(float2 cell)
            {
                return frac(sin(dot(cell, float2(127.1, 311.7))) * 43758.5453);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float distanceToPlayer = distance(input.positionWS, _WorldSpaceCameraPos);
                float approach = 1.0 - smoothstep(3.0, 15.0, distanceToPlayer);
                clip(approach - 0.002);
                float2 metres = input.uv * _VeilSize.xy;
                float2 grid = metres * float2(9.0, 12.0) + float2(0.0, -_Time.y * 1.35);
                grid.x += 0.36 * sin(metres.y * 6.0 + _Time.y * 0.8);
                float2 cell = floor(grid);
                float seed = Noise(cell);
                float2 grain = frac(grid) - float2(0.17 + 0.66 * seed, 0.17 + 0.66 * Noise(cell + 17.0));
                float radius = lerp(0.045, 0.21, seed);
                float speck = (1.0 - smoothstep(radius * 0.55, radius, length(grain * float2(0.85, 1.2))))
                    * step(0.61, seed);
                float pulse = 0.62 + 0.38 * sin(_Time.y * 2.0 + seed * 28.0);
                float drift = 0.5 + 0.5 * sin(metres.x * 2.4 + sin(metres.y * 1.6 + _Time.y * 0.8));
                float edges = smoothstep(0.0, 0.36, min(metres.y, _VeilSize.y - metres.y));
                half3 tint = lerp(half3(0.28, 0.59, 0.58), half3(0.79, 0.96, 0.84), speck);
                return half4(tint, approach * edges * (0.10 + drift * 0.11 + speck * pulse * 0.62));
            }
            ENDHLSL
        }
    }
}
