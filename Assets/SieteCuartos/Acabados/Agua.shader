Shader "SieteCuartos/Agua"
{
    Properties
    {
        _Deep ("Agua profunda", Color) = (.025,.22,.29,1)
        _Shallow ("Agua clara", Color) = (.10,.54,.54,1)
        _Sky ("Reflejo del cielo", Color) = (.58,.74,.81,1)
        _Sun ("Direccion solar", Vector) = (-.6,.4,-.65,0)
        _Pool ("Piscina", Float) = 1
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Pass
        {
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"

            float4 _Deep, _Shallow, _Sky, _Sun;
            float _Pool;

            struct Input
            {
                float4 vertex : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 pos : SV_POSITION;
                float3 world : TEXCOORD0;
                UNITY_FOG_COORDS(1)
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Input input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_OUTPUT(Varyings, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.pos = UnityObjectToClipPos(input.vertex);
                output.world = mul(unity_ObjectToWorld, input.vertex).xyz;
                UNITY_TRANSFER_FOG(output, output.pos);
                return output;
            }

            fixed4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 p = input.world.xz;
                float t = _Time.y;
                float distanceToEye = length(_WorldSpaceCameraPos.xyz - input.world);
                float rippleFade = 1 - smoothstep(13, 53, distanceToEye);
                float speed = lerp(.90, 1.45, _Pool);
                float a = dot(p, float2(3.6, 2.9)) + t * speed;
                float b = dot(p, float2(-6.1, 3.3)) - t * speed * 1.3;
                float c = dot(p, float2(12.7, -9.4)) + t * speed * 1.7;
                float2 waves = float2(cos(a) * .060 - cos(b) * .048, cos(a) * .047 + cos(b) * .055);
                waves += float2(cos(c), -sin(c)) * .025 * rippleFade;
                waves *= lerp(rippleFade, 1, _Pool);
                float3 normal = normalize(float3(waves.x, 1, waves.y));
                float3 view = normalize(_WorldSpaceCameraPos.xyz - input.world);
                float fresnel = .035 + .75 * pow(1 - saturate(dot(normal, view)), 4);
                float edge = min(min(p.x + 7.75, -2.25 - p.x), min(p.y + 13.5, -6.5 - p.y));
                float ribbons = pow(saturate(1 - abs(sin(a * .9) + sin(b * .77 + cos(c * .4)))), 3);
                float shoal = saturate(.17 + .11 * lerp(rippleFade, 1, _Pool) * sin(a + cos(b)) + _Pool * (.43 * exp(-max(0, edge) * 1.6) + ribbons * .24));
                float3 water = lerp(_Deep.rgb, _Shallow.rgb, shoal);
                float3 reflected = reflect(-view, normal);
                float glint = pow(saturate(dot(reflected, normalize(_Sun.xyz))), 84);
                water = lerp(water, _Sky.rgb, fresnel) + glint * float3(.56, .40, .24) * lerp(rippleFade, 1, _Pool);
                water = lerp(water, float3(.69,.76,.77), (1 - _Pool) * smoothstep(35, 185, distanceToEye));
                fixed4 result = fixed4(water, 1);
                UNITY_APPLY_FOG(input.fogCoord, result);
                return result;
            }
            ENDCG
        }
    }
    FallBack Off
}

