Shader "Underwater/LightRays"
{
    Properties
    {
        _Color ("Ray Tint", Color) = (0.75, 0.92, 1.0, 0.25)
        _Intensity ("Ray Intensity", Range(0, 3)) = 1.0
        _ShimmerSpeed ("Shimmer Speed", Float) = 0.6
        _ShimmerScale ("Shimmer Scale", Float) = 4.0
        _Softness ("Edge Softness", Range(0.1, 1.0)) = 0.5
    }

    SubShader
    {
        Tags 
        { 
            "RenderType" = "Transparent" 
            "Queue" = "Transparent+5"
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
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float _Intensity;
                float _ShimmerSpeed;
                float _ShimmerScale;
                float _Softness;
            CBUFFER_END

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                output.color = input.color;
                return output;
            }

            float4 frag(Varyings input) : SV_Target
            {
                float timeVal = _Time.y * _ShimmerSpeed;

                // Horizontal beam falloff (soft edges on left and right)
                float horiz = 1.0 - abs(input.uv.x - 0.5) * 2.0;
                horiz = smoothstep(0.0, _Softness, horiz);

                // Vertical shaft gradient: bright at top (uv.y == 1), gently decaying downwards (uv.y == 0)
                float vertGradient = pow(saturate(input.uv.y), 1.35);

                // Animated gentle shimmer ribbons
                float shimmer1 = sin(input.uv.x * _ShimmerScale + timeVal * 1.5 + input.uv.y * 2.0);
                float shimmer2 = cos(input.uv.x * (_ShimmerScale * 1.6) - timeVal * 0.9 - input.uv.y * 3.0);
                float shimmer = 0.75 + 0.25 * (shimmer1 * 0.5 + shimmer2 * 0.5);

                float alpha = horiz * vertGradient * shimmer * _Intensity * input.color.a * _Color.a;

                float4 finalColor = _Color * input.color * _Intensity * shimmer;
                finalColor.rgb *= (horiz * vertGradient);
                finalColor.a = saturate(alpha);

                return finalColor;
            }
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
