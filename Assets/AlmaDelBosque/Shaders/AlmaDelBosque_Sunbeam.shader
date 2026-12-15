Shader "AlmaDelBosque/Sunbeam"
{
    Properties
    {
        [HDR] _BeamColor("Beam Color", Color) = (1.0, 0.94, 0.80, 0.14)
        _EdgeFade("Fresnel Edge Softness", Range(0.5, 6.0)) = 2.4
        _VerticalFade("Vertical Fade", Range(0.5, 4.0)) = 1.6
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+50"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Blend SrcAlpha One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BeamColor;
                half _EdgeFade;
                half _VerticalFade;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float3 viewDirWS  : TEXCOORD2;
                float3 posWS      : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                float3 pWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.posWS = pWS;
                OUT.positionCS = TransformWorldToHClip(pWS);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.viewDirWS = GetWorldSpaceNormalizeViewDir(pWS);
                OUT.uv = IN.uv;
                return OUT;
            }

            half4 Frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);
                half fresnel = pow(abs(dot(normalize(IN.normalWS), normalize(IN.viewDirWS))), _EdgeFade);
                // Smoothly fade near top skylight & near ground
                half vFade = pow(sin(saturate(IN.uv.y) * 3.14159265h), _VerticalFade);
                // Gentle shimmering dust variation
                half shimmer = 0.88h + 0.12h * sin(IN.uv.x * 18.84h + _Time.y * 0.45h + IN.posWS.x * 0.5h);
                half alpha = _BeamColor.a * fresnel * vFade * shimmer;
                return half4(_BeamColor.rgb, alpha);
            }
            ENDHLSL
        }
    }
}
