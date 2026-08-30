Shader "UI/DrowningVignette"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _VignetteColor ("Vignette Color", Color) = (0.75, 0.05, 0.05, 0.95)
        _Coverage ("Coverage (0 = Clear, 1 = Full Closed)", Range(0, 1)) = 0.0
        _Softness ("Edge Softness", Range(0.01, 0.6)) = 0.35
        _Roundness ("Roundness Factor", Range(1.0, 3.0)) = 2.2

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
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
            "RenderType" = "Transparent"
            "PreviewType" = "Plane"
            "CanUseSpriteAtlas" = "True"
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
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata_t
            {
                float4 vertex : POSITION;
                float2 texcoord : TEXCOORD0;
                fixed4 color : COLOR;
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
            };

            sampler2D _MainTex;
            fixed4 _Color;
            fixed4 _VignetteColor;
            float _Coverage;
            float _Softness;
            float _Roundness;

            v2f vert(appdata_t v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord;
                o.color = v.color * _Color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 texColor = tex2D(_MainTex, i.uv);

                float2 coord = (i.uv - float2(0.5, 0.5)) * 2.0;

                float roundFactor = max(_Roundness, 1.2);
                float2 absCoord = abs(coord);
                float dist = pow(pow(absCoord.x, roundFactor) + pow(absCoord.y, roundFactor), 1.0 / roundFactor);

                float cornerDist = pow(2.0, 1.0 / roundFactor);

                float softness = clamp(_Softness, 0.05, 0.5);

                float maxHole = cornerDist + softness + 0.05;
                float minHole = -softness - 0.05;
                float holeRadius = lerp(maxHole, minHole, saturate(_Coverage));

                float alpha = smoothstep(holeRadius - softness, holeRadius + softness, dist);

                fixed4 finalColor = _VignetteColor;
                finalColor.rgb *= i.color.rgb;
                finalColor.a *= alpha * i.color.a * texColor.a;

                return finalColor;
            }
            ENDCG
        }
    }
}
