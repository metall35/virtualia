Shader "SieteCuartos/Cielo costero"
{
    Properties
    {
        _Zenith ("Cenit", Color) = (.27,.50,.63,1)
        _Horizon ("Horizonte", Color) = (.74,.80,.80,1)
        _Sun ("Direccion solar", Vector) = (-.6,.4,-.65,0)
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"

            float4 _Zenith, _Horizon, _Sun;
            struct Input
            {
                float4 vertex : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 pos : SV_POSITION;
                float3 ray : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Input input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_OUTPUT(Varyings, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.pos = UnityObjectToClipPos(input.vertex);
                output.ray = input.vertex.xyz;
                return output;
            }

            float Band(float2 p)
            {
                float q = sin(p.x * 3.3 + p.y * 2.7) + sin(p.y * 7.0 - p.x * 1.7)
                    + .4 * sin(p.y * 13.9 + p.x * 5.3);
                return smoothstep(.52, 1.76, q);
            }

            fixed4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float3 ray = normalize(input.ray);
                float height = max(ray.y, 0);
                float3 sky = lerp(_Horizon.rgb, _Zenith.rgb, smoothstep(0, .78, sqrt(height)));
                float2 cloudUV = ray.xz / (height + .39);
                float clouds = Band(cloudUV * float2(2.0, 4.9));
                clouds *= smoothstep(.06, .16, height) * (1 - smoothstep(.41, .73, height));
                sky = lerp(sky, float3(.88,.87,.82), clouds * .22);
                float towardSun = saturate(dot(ray, normalize(_Sun.xyz)));
                float halo = pow(towardSun, 15) * .22 + pow(towardSun, 140) * .19;
                sky = lerp(sky, float3(1,.78,.53), halo);
                sky += smoothstep(.99970, .99986, towardSun) * float3(.5,.43,.30);
                return float4(sky, 1);
            }
            ENDCG
        }
    }
    FallBack Off
}
