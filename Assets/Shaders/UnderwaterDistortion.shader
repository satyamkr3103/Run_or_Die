Shader "Underwater/Distortion"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _DistortionStrength ("Distortion Strength", Range(0, 0.05)) = 0.012
        _DistortionSpeed ("Distortion Speed", Float) = 0.8
        _DistortionScale ("Distortion Frequency", Float) = 5.0
        _VignetteAmount ("Edge Dim", Range(0, 1)) = 0.15

        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent+100"
            "IgnoreProjector" = "True"
            "RenderType" = "Transparent"
            "PreviewType" = "Plane"
            "CanUseSpriteAtlas" = "True"
            "RenderPipeline" = "UniversalPipeline"
        }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            Name "Default"
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 vertex   : POSITION;
                float2 texcoord : TEXCOORD0;
                float4 color    : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float4 color      : COLOR;
                float4 screenPos  : TEXCOORD1;
            };

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            TEXTURE2D_X(_CameraOpaqueTexture);
            SAMPLER(sampler_CameraOpaqueTexture);

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float _DistortionStrength;
                float _DistortionSpeed;
                float _DistortionScale;
                float _VignetteAmount;
            CBUFFER_END

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.vertex.xyz);
                output.uv = input.texcoord;
                output.color = input.color * _Color;
                output.screenPos = ComputeScreenPos(output.positionCS);
                return output;
            }

            float4 frag(Varyings input) : SV_Target
            {
                float timeVal = _Time.y * _DistortionSpeed;

                // Subtle organic dual-frequency waves
                float waveX = sin(input.uv.y * _DistortionScale + timeVal) * 0.5 + 
                              cos(input.uv.y * (_DistortionScale * 1.7) - timeVal * 0.7) * 0.5;
                float waveY = cos(input.uv.x * _DistortionScale - timeVal * 0.9) * 0.5 + 
                              sin(input.uv.x * (_DistortionScale * 1.5) + timeVal * 0.6) * 0.5;

                float2 offset = float2(waveX, waveY) * _DistortionStrength;

                float2 screenUV = input.screenPos.xy / input.screenPos.w;
                float2 distortedScreenUV = screenUV + offset;

                // Try sampling camera opaque texture for true optical refraction
                float4 sceneColor = SAMPLE_TEXTURE2D_X(_CameraOpaqueTexture, sampler_CameraOpaqueTexture, distortedScreenUV);

                // Check if texture is valid; if not, provide a soft refractive overlay tint
                float hasSceneTex = step(0.001, dot(sceneColor.rgb, sceneColor.rgb));

                // Subtle edge softening
                float2 distFromCenter = abs(input.uv - 0.5) * 2.0;
                float edgeVignette = length(distFromCenter);
                float edgeDarken = 1.0 - smoothstep(0.7, 1.4, edgeVignette) * _VignetteAmount;

                float4 overlayColor = float4(0.04, 0.22, 0.32, 0.12 * saturate(_DistortionStrength * 40.0));
                overlayColor.rgb *= edgeDarken;

                float4 finalColor;
                if (hasSceneTex > 0.5)
                {
                    finalColor = sceneColor * float4(0.95, 1.0, 1.05, 1.0) * edgeDarken;
                    finalColor.a = saturate(overlayColor.a + 0.05);
                }
                else
                {
                    finalColor = overlayColor * input.color;
                }

                return finalColor;
            }
            ENDHLSL
        }
    }
    FallBack "UI/Default"
}
