Shader "Underwater/Skybox"
{
    Properties
    {
        _TopColor ("Surface Water Tint (Top)", Color) = (0.08, 0.36, 0.48, 1.0)
        _HorizonColor ("Mid Water Tint (Horizon)", Color) = (0.05, 0.24, 0.34, 1.0)
        _BottomColor ("Abyss Tint (Bottom)", Color) = (0.02, 0.10, 0.16, 1.0)
        _Exponent ("Gradient Exponent", Range(0.2, 3.0)) = 1.0
        _Intensity ("Skybox Brightness", Range(0.1, 2.0)) = 0.85
    }

    SubShader
    {
        Tags 
        { 
            "Queue" = "Background" 
            "RenderType" = "Background" 
            "PreviewType" = "Skybox"
        }

        Cull Off 
        ZWrite Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float3 texcoord : TEXCOORD0;
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                float3 viewDir : TEXCOORD0;
            };

            fixed4 _TopColor;
            fixed4 _HorizonColor;
            fixed4 _BottomColor;
            float _Exponent;
            float _Intensity;

            v2f vert(appdata v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.viewDir = v.texcoord;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float3 dir = normalize(i.viewDir);
                float y = dir.y;

                fixed4 col;
                if (y > 0.0)
                {
                    float t = pow(y, _Exponent);
                    col = lerp(_HorizonColor, _TopColor, t);
                }
                else
                {
                    float t = pow(-y, _Exponent);
                    col = lerp(_HorizonColor, _BottomColor, t);
                }

                col.rgb *= _Intensity;
                return col;
            }
            ENDCG
        }
    }
    Fallback Off
}
