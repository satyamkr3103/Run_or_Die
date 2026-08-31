Shader "Underwater/Surface"
{
    Properties
    {
        _SurfaceColor ("Water Color", Color) = (0.2, 0.55, 0.75, 0.65)
        _SkyReflection ("Sky Glint Color", Color) = (0.8, 0.95, 1.0, 0.8)
        _WaveSpeed ("Wave Speed", Float) = 0.5
        _WaveScale ("Wave Scale", Float) = 2.0
        _FresnelPower ("Fresnel Power", Range(0.5, 5.0)) = 2.0
        _Alpha ("Overall Transparency", Range(0, 1)) = 0.6
    }

    SubShader
    {
        Tags 
        { 
            "RenderType" = "Transparent" 
            "Queue" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
        }

        Blend SrcAlpha OneMinusSrcAlpha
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
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 worldPos   : TEXCOORD1;
                float3 worldNormal: NORMAL;
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _SurfaceColor;
                float4 _SkyReflection;
                float _WaveSpeed;
                float _WaveScale;
                float _FresnelPower;
                float _Alpha;
            CBUFFER_END

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                output.worldPos = TransformObjectToWorld(input.positionOS.xyz);
                output.worldNormal = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            float4 frag(Varyings input) : SV_Target
            {
                float timeVal = _Time.y * _WaveSpeed;

                // Dual wave displacement
                float2 uv1 = input.uv * _WaveScale + float2(timeVal * 0.1, timeVal * 0.06);
                float2 uv2 = input.uv * (_WaveScale * 1.4) - float2(timeVal * 0.08, timeVal * 0.12);

                float wave1 = sin(uv1.x * 6.28 + uv1.y * 3.14);
                float wave2 = cos(uv2.x * 4.0 - uv2.y * 5.0);
                float combinedWave = (wave1 + wave2) * 0.5;

                // View direction & Fresnel
                float3 viewDir = normalize(GetCameraPositionWS() - input.worldPos);
                float3 normal = normalize(input.worldNormal + float3(wave1 * 0.08, 0, wave2 * 0.08));
                float NdotV = saturate(abs(dot(normal, viewDir)));
                float fresnel = pow(1.0 - NdotV, _FresnelPower);

                float4 baseColor = lerp(_SurfaceColor, _SkyReflection, saturate(fresnel * 0.8 + combinedWave * 0.2));
                baseColor.a = saturate(_Alpha * (0.4 + fresnel * 0.6));

                return baseColor;
            }
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
