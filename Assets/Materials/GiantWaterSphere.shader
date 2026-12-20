Shader "Custom/GiantWaterSphere"
{
    Properties
    {
        [Header(Water Color and Transparency)]
        _WaterColor ("Water Color (Shallow / Rim)", Color) = (0.15, 0.55, 0.75, 1.0)
        _DeepWaterColor ("Deep Water Color", Color) = (0.02, 0.18, 0.32, 1.0)
        _WaterAlpha ("Water Alpha (Center Transparency)", Range(0.0, 1.0)) = 0.18

        [Header(Fresnel and Silhouette)]
        _FresnelPower ("Fresnel Power", Range(0.5, 10.0)) = 3.5
        _FresnelStrength ("Fresnel Strength", Range(0.0, 2.0)) = 1.0
        _RimColor ("Rim Color", Color) = (0.45, 0.85, 1.0, 1.0)
        _RimStrength ("Rim Strength", Range(0.0, 3.0)) = 1.2

        [Header(Animated Water Normals)]
        [NoScaleOffset] _NormalMap1 ("Normal Map 1", 2D) = "bump" {}
        [NoScaleOffset] _NormalMap2 ("Normal Map 2", 2D) = "bump" {}
        _NormalStrength ("Normal Strength", Range(0.0, 2.0)) = 0.8
        _Tiling1 ("Tiling 1", Vector) = (12.0, 12.0, 0, 0)
        _Tiling2 ("Tiling 2", Vector) = (16.0, 16.0, 0, 0)
        _Speed1 ("Speed 1", Vector) = (0.025, 0.015, 0, 0)
        _Speed2 ("Speed 2", Vector) = (-0.018, 0.022, 0, 0)

        [Header(Refraction and Distortion)]
        _DistortionStrength ("Distortion Strength", Range(0.0, 0.1)) = 0.012
        _DistortionScale ("Distortion Scale", Range(0.1, 10.0)) = 1.0
        _DistortionSpeed ("Distortion Speed", Range(0.0, 5.0)) = 1.0

        [Header(Scene Depth and Soft Intersection)]
        _DepthFadeDistance ("Depth Fade Distance", Range(0.01, 15.0)) = 2.5
        _IntersectionStrength ("Intersection Strength", Range(0.0, 2.0)) = 0.7
        _FoamColor ("Foam Color", Color) = (0.75, 0.95, 1.0, 1.0)
        _FoamStrength ("Foam Strength", Range(0.0, 2.0)) = 0.6

        [Header(Sphere Wobble)]
        _WobbleStrength ("Wobble Strength", Range(0.0, 2.0)) = 0.15
        _WobbleScale ("Wobble Scale", Range(0.01, 2.0)) = 0.1
        _WobbleSpeed ("Wobble Speed", Range(0.0, 5.0)) = 0.6

        [Header(Iridescence)]
        _IridescenceStrength ("Iridescence Strength", Range(0.0, 1.0)) = 0.25
        _IridescenceScale ("Iridescence Scale", Range(0.1, 10.0)) = 2.0

        [Header(Caustic and Light Movement)]
        _CausticStrength ("Caustic Strength", Range(0.0, 1.0)) = 0.2
        _CausticScale ("Caustic Scale", Range(0.1, 20.0)) = 6.0
        _CausticSpeed ("Caustic Speed", Range(0.0, 5.0)) = 0.5

        [Header(Smoothness and Specular)]
        _Smoothness ("Smoothness", Range(0.0, 1.0)) = 0.92
        _SpecularStrength ("Specular Highlight Strength", Range(0.0, 3.0)) = 1.5
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+100"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "UniversalForward"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _SHADOWS_SOFT
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _WaterColor;
                float4 _DeepWaterColor;
                float4 _RimColor;
                float4 _FoamColor;
                float4 _Tiling1;
                float4 _Tiling2;
                float4 _Speed1;
                float4 _Speed2;
                float _WaterAlpha;
                float _FresnelPower;
                float _FresnelStrength;
                float _RimStrength;
                float _NormalStrength;
                float _DistortionStrength;
                float _DistortionScale;
                float _DistortionSpeed;
                float _DepthFadeDistance;
                float _IntersectionStrength;
                float _FoamStrength;
                float _WobbleStrength;
                float _WobbleScale;
                float _WobbleSpeed;
                float _IridescenceStrength;
                float _IridescenceScale;
                float _CausticStrength;
                float _CausticScale;
                float _CausticSpeed;
                float _Smoothness;
                float _SpecularStrength;
            CBUFFER_END

            TEXTURE2D(_NormalMap1);
            SAMPLER(sampler_NormalMap1);
            TEXTURE2D(_NormalMap2);
            SAMPLER(sampler_NormalMap2);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 tangentOS : TANGENT;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 tangentWS : TEXCOORD3;
                float3 bitangentWS : TEXCOORD4;
                float2 uv : TEXCOORD5;
                float4 screenPos : TEXCOORD6;
                float fogFactor : TEXCOORD7;
            };

            Varyings vert(Attributes input)
            {
                Varyings output = (Varyings)0;

                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);

                // Subtle Giant-Sphere Wobble
                if (_WobbleStrength > 0.0001)
                {
                    float time = _Time.y * _WobbleSpeed;
                    float wave1 = sin(positionWS.x * _WobbleScale + time) * cos(positionWS.z * _WobbleScale * 0.8 + time * 0.7);
                    float wave2 = sin(positionWS.y * _WobbleScale * 1.2 - time * 0.9) * 0.5;
                    float displacement = (wave1 + wave2) * _WobbleStrength;
                    positionWS += normalWS * displacement;
                }

                output.positionWS = positionWS;
                output.positionCS = TransformWorldToHClip(positionWS);
                output.normalWS = normalWS;

                float3 tangentWS = TransformObjectToWorldDir(input.tangentOS.xyz);
                float3 bitangentWS = cross(normalWS, tangentWS) * input.tangentOS.w;
                output.tangentWS = tangentWS;
                output.bitangentWS = bitangentWS;

                output.uv = input.uv;
                output.screenPos = ComputeScreenPos(output.positionCS);
                output.fogFactor = ComputeFogFactor(output.positionCS.z);

                return output;
            }

            half4 frag(Varyings input, half facing : VFACE) : SV_Target
            {
                float3 positionWS = input.positionWS;
                float3 viewDirWS = SafeNormalize(GetCameraPositionWS() - positionWS);

                // Flip normal when camera is inside the bubble looking out
                float3 geoNormalWS = SafeNormalize(input.normalWS);
                if (facing < 0.0)
                {
                    geoNormalWS = -geoNormalWS;
                }

                // 1. Dual Animated Water Normals
                float time = _Time.y * _DistortionSpeed;
                float2 uv1 = input.uv * _Tiling1.xy + _Speed1.xy * time;
                float2 uv2 = input.uv * _Tiling2.xy + _Speed2.xy * time;

                half3 normalSample1 = UnpackNormal(SAMPLE_TEXTURE2D(_NormalMap1, sampler_NormalMap1, uv1));
                half3 normalSample2 = UnpackNormal(SAMPLE_TEXTURE2D(_NormalMap2, sampler_NormalMap2, uv2));

                normalSample1.xy *= _NormalStrength;
                normalSample2.xy *= _NormalStrength;

                half3 blendedNormalTS = normalize(half3(normalSample1.xy + normalSample2.xy, normalSample1.z * normalSample2.z));

                float3 tangentWS = SafeNormalize(input.tangentWS);
                float3 bitangentWS = SafeNormalize(input.bitangentWS);
                float3x3 tangentToWorld = float3x3(tangentWS, bitangentWS, geoNormalWS);
                float3 normalWS = SafeNormalize(mul(blendedNormalTS, tangentToWorld));

                // 2. Fresnel & View Angle
                float NdotV = saturate(dot(normalWS, viewDirWS));
                float rawFresnel = 1.0 - NdotV;
                float fresnel = pow(rawFresnel, _FresnelPower) * _FresnelStrength;

                // 3. Screen UV & Depth Fade
                float2 screenUV = input.screenPos.xy / max(input.screenPos.w, 0.00001);
                float surfaceDepth = input.screenPos.w;
                float rawSceneDepth = SampleSceneDepth(screenUV);
                float sceneEyeDepth = LinearEyeDepth(rawSceneDepth, _ZBufferParams);
                float depthDiff = max(0.0, sceneEyeDepth - surfaceDepth);

                float intersection = 1.0 - saturate(depthDiff / max(_DepthFadeDistance, 0.001));
                float foam = pow(intersection, 2.0) * _FoamStrength * _IntersectionStrength;

                // 4. Refraction / Distortion
                float2 distortionOffset = blendedNormalTS.xy * _DistortionStrength * saturate(depthDiff * 0.5);
                float2 distortedScreenUV = screenUV + distortionOffset;

                float distortedRawDepth = SampleSceneDepth(distortedScreenUV);
                float distortedEyeDepth = LinearEyeDepth(distortedRawDepth, _ZBufferParams);
                if (distortedEyeDepth < surfaceDepth)
                {
                    distortedScreenUV = screenUV;
                }

                half3 sceneColor = SampleSceneColor(distortedScreenUV).rgb;

                // 5. Water Colors & Deep Gradient
                half3 waterBodyColor = lerp(_DeepWaterColor.rgb, _WaterColor.rgb, saturate(depthDiff / 10.0));
                waterBodyColor = lerp(waterBodyColor, _RimColor.rgb, fresnel * _RimStrength);

                // 6. Subtle Iridescence
                if (_IridescenceStrength > 0.001)
                {
                    float3 iridPattern = 0.5 + 0.5 * cos(6.28318 * (_IridescenceScale * fresnel + float3(0.0, 0.33, 0.67)));
                    waterBodyColor = lerp(waterBodyColor, waterBodyColor + iridPattern * _IridescenceStrength, fresnel);
                }

                // 7. Caustics
                if (_CausticStrength > 0.001)
                {
                    float cTime = _Time.y * _CausticSpeed;
                    float c1 = sin(input.uv.x * _CausticScale + cTime) * cos(input.uv.y * _CausticScale * 1.2 + cTime * 0.8);
                    float c2 = cos(input.uv.x * _CausticScale * 1.4 - cTime * 0.9) * sin(input.uv.y * _CausticScale * 0.9 - cTime * 1.1);
                    float caustic = saturate((c1 + c2 + 1.5) * 0.4) * _CausticStrength;
                    waterBodyColor += caustic * _RimColor.rgb;
                }

                // 8. Specular Highlight
                Light mainLight = GetMainLight();
                float3 lightDirWS = SafeNormalize(mainLight.direction);
                float3 halfDir = SafeNormalize(lightDirWS + viewDirWS);
                float NdotH = saturate(dot(normalWS, halfDir));
                float specularExponent = exp2(10.0 * _Smoothness + 1.0);
                float specular = pow(NdotH, specularExponent) * _SpecularStrength * mainLight.color.rgb;

                // 9. Intersection Foam Blending
                waterBodyColor = lerp(waterBodyColor, _FoamColor.rgb, foam);

                // 10. Final Composite
                float alpha = saturate(_WaterAlpha + fresnel * 0.75 + foam * 0.5);
                half3 finalRGB = lerp(sceneColor, waterBodyColor, alpha) + specular;

                finalRGB = MixFog(finalRGB, input.fogFactor);

                return half4(finalRGB, alpha);
            }
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
