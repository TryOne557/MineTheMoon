// Leuchtender Atmosphären-Rand um den Planeten: je flacher man auf die Kugel schaut, desto heller (Fresnel).
// Additiv und ohne Tiefe schreiben, damit Planet und Sterne durchscheinen.
Shader "MineTheMars/Atmosphere"
{
    Properties
    {
        _Color ("Farbe", Color) = (1, 0.55, 0.35, 1)
        _Power ("Randschärfe", Float) = 3
        _Intensity ("Stärke", Float) = 1.2
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        Blend One One
        ZWrite Off
        Cull Back

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Power;
                half _Intensity;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; float3 viewWS : TEXCOORD1; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 posWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(posWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.viewWS = GetWorldSpaceViewDir(posWS);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float facing = saturate(dot(normalize(i.normalWS), normalize(i.viewWS)));
                float rim = pow(1 - facing, _Power) * _Intensity;
                return half4(_Color.rgb * rim, 1);
            }
            ENDHLSL
        }
    }
}
