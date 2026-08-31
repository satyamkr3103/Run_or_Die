Shader "Underwater/Caustics"
{
    Properties
    {
        _Color ("Caustics Tint", Color) = (0.75, 0.95, 1.0, 0.4)
        _Intensity ("Caustics Intensity", Range(0, 2)) = 0.6
        _Scale ("Caustics Scale", Float) = 3.5
        _Speed ("Animation Speed", Float) = 0.45
        _Distortion ("Wave Distortion", Range(0, 1)) = 0.25
        _FadeRadius ("Edge Fade Radius", Range(0.1, 2.0)) = 0.85
    }

    SubShader
    {
        Tags 
        { 
            "RenderType" = "Transparent" 
            "Queue" = "Transparent+10"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Blend SrcAlpha One
        ZWrite Off
        Cull Off

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS   : POSITION;
                float2 uv           : TEXCOORD0;
                float4 color        : COLOR;
            };

            struct Varyings
            {
                float4 positionCS   : SV_POSITION;
                float2 uv           : TEXCOORD0;
                float4 color        : COLOR;
                float3 worldPos     : TEXCOORD1;
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float _Intensity;
                float _Scale;
                float _Speed;
                float _Distortion;
                float _FadeRadius;
            CBUFFER_END

            // Procedural dual-layer Voronoi caustics simulation
            float2 Hash2D(float2 p)
            {
                p = float2(dot(p, float2(127.1, 311.7)), dot(p, float2(269.5, 183.3)));
                return frac(sin(p) * 43758.5453123);
            }

            float Voronoi(float2 uv, float timeVal)
            {
                float2 g = floor(uv);
                float2 f = frac(uv);
                float minDist = 1.0;

                for (int y = -1; y <= 1; y++)
                {
                    for (int x = -1; x <= 1; x++)
                    {
                        float2 lattice = float2(x, y);
                        float2 offset = Hash2D(g + lattice);
                        offset = 0.5 + 0.5 * sin(timeVal + 6.2831 * offset);
                        float2 diff = lattice + offset - f;
                        float d = length(diff);
                        minDist = min(minDist, d);
                    }
                }
                return minDist;
            }

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                output.color = input.color;
                output.worldPos = TransformObjectToWorld(input.positionOS.xyz);
                return output;
            }

            float4 frag(Varyings input) : SV_Target
            {
                float timeVal = _Time.y * _Speed;

                // Circular mask to fade caustics toward outer edges
                float2 centerUV = (input.uv - 0.5) * 2.0;
                float distFromCenter = length(centerUV);
                float edgeFade = 1.0 - smoothstep(_FadeRadius * 0.5, _FadeRadius, distFromCenter);

                float2 uv1 = input.uv * _Scale + float2(timeVal * 0.15, timeVal * 0.08);
                float2 uv2 = input.uv * (_Scale * 1.35) - float2(timeVal * 0.1, timeVal * 0.18);

                // Add slight sine warping
                uv1 += float2(sin(uv2.y * 4.0 + timeVal), cos(uv2.x * 4.0 + timeVal)) * (_Distortion * 0.1);
                uv2 += float2(cos(uv1.y * 3.0 - timeVal), sin(uv1.x * 3.0 + timeVal)) * (_Distortion * 0.1);

                float c1 = Voronoi(uv1, timeVal * 0.8);
                float c2 = Voronoi(uv2, timeVal * 1.1 + 1.5);

                // Invert and sharpen network pattern
                c1 = pow(1.0 - c1, 2.8);
                c2 = pow(1.0 - c2, 2.8);

                float causticPattern = (c1 + c2 * 0.75) * _Intensity * edgeFade;

                float4 finalColor = _Color * causticPattern * input.color;
                finalColor.a = saturate(causticPattern * _Color.a);

                return finalColor;
            }
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
