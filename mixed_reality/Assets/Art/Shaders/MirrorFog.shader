// Aangedampte, licht vuile schoolspiegel: een doorschijnende damplaag over het spiegelbeeld.
// Dikker aan de randen en onderaan, onregelmatig (condens en vegen), met een helderder plek waar het gezicht van de
// speler in de spiegel valt (_ClearCenter, gezet door MirrorFog.cs). Geen extra render-pass: licht genoeg voor de Quest.
Shader "VRSchool/MirrorFog"
{
    Properties
    {
        _FogColor ("Damp", Color) = (0.84, 0.87, 0.89, 1)
        _BaseAlpha ("Dekking midden", Range(0, 1)) = 0.1
        _EdgeAlpha ("Extra dekking randen", Range(0, 1)) = 0.3
        _NoiseAlpha ("Onregelmatigheid", Range(0, 1)) = 0.03
        _ClearCenter ("Heldere plek (wereld)", Vector) = (0, 0, 0, 0)
        _ClearRadius ("Heldere plek: straal (m)", Float) = 0.3
        _ClearAmount ("Heldere plek: hoeveel helderder", Range(0, 1)) = 0.8
        _QuadSize ("Afmeting spiegel (m)", Vector) = (1, 1, 0, 0)
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+10" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "MirrorFog"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _FogColor;
                half _BaseAlpha, _EdgeAlpha, _NoiseAlpha, _ClearRadius, _ClearAmount;
                float4 _ClearCenter, _QuadSize;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uv = input.uv;
                return o;
            }

            float hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }

            float noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(hash(i), hash(i + float2(1, 0)), u.x),
                            lerp(hash(i + float2(0, 1)), hash(i + float2(1, 1)), u.x), u.y);
            }

            half4 frag(Varyings i) : SV_Target
            {
                // Afstand tot de rand in meter (zodat de rand op een brede en een smalle spiegel even dik is)
                float2 m = i.uv * _QuadSize.xy;
                float edge = min(min(m.x, _QuadSize.x - m.x), min(m.y, _QuadSize.y - m.y));
                float edgeFog = 1.0 - smoothstep(0.0, 0.14, edge);
                float bottom = 1.0 - smoothstep(0.0, 0.25, m.y);   // damp zakt naar onder

                // Condens en vegen: twee lagen ruis, licht uitgerekt
                float n = noise(m * float2(18.0, 26.0)) * 0.6 + noise(m * float2(55.0, 47.0)) * 0.4;
                float streak = noise(float2(m.x * 40.0, m.y * 3.0));

                float a = _BaseAlpha + _EdgeAlpha * max(edgeFog, bottom * 0.7) + _NoiseAlpha * (n - 0.5) * 2.0
                          + _NoiseAlpha * 0.6 * (streak - 0.5);

                // Helderder waar het gezicht valt
                float d = distance(i.positionWS, _ClearCenter.xyz);
                a *= 1.0 - _ClearAmount * (1.0 - smoothstep(_ClearRadius * 0.4, _ClearRadius, d));

                return half4(_FogColor.rgb, saturate(a));
            }
            ENDHLSL
        }
    }
}
