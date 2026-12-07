// Versleten oppervlak voor de school: URP PBR met herhaalbare texture, masker (slijtage, AO, glans),
// randslijtage via vertexkleur en, voor architectuur, projectie in wereldmeters (_WORLDUV).
// Vertexkleur (uit build_modular_kit.py): R = randslijtage, G = occlusie, A = 0.5 als markering dat de data er is.
// Alleen _WORLDUV gebruiken op niet-bewegende delen, anders "zwemt" de texture.
Shader "VRSchool/Surface"
{
    Properties
    {
        _BaseColor ("Kleur", Color) = (1,1,1,1)
        _BaseMap ("Albedo (neutraal)", 2D) = "white" {}
        [Normal] _BumpMap ("Normal", 2D) = "bump" {}
        _MaskMap ("Masker (R slijtage, G AO, A glans)", 2D) = "white" {}
        _Metallic ("Metallic", Range(0,1)) = 0
        _Smoothness ("Smoothness", Range(0,1)) = 0.5
        _BumpScale ("Normal-sterkte", Range(0,2)) = 1
        _DetailGain ("Helderheidscompensatie", Range(0.5,2)) = 1.33
        _Tile ("Herhaling (m)", Float) = 1
        _WearColor ("Kleur onder de slijtage", Color) = (0.5,0.5,0.5,1)
        _WearStrength ("Slijtage", Range(0,1)) = 0.5
        [Toggle(_WORLDUV)] _WorldUV ("Wereldprojectie (architectuur)", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half4 _WearColor;
            half _Metallic;
            half _Smoothness;
            half _BumpScale;
            half _DetailGain;
            half _WearStrength;
            float _Tile;
            float _WorldUV;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag

            #pragma shader_feature_local _WORLDUV
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile _ LIGHTMAP_SHADOW_MIXING
            #pragma multi_compile _ SHADOWS_SHADOWMASK
            #pragma multi_compile _ DIRLIGHTMAP_COMBINED
            #pragma multi_compile _ LIGHTMAP_ON
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
            TEXTURE2D(_MaskMap); SAMPLER(sampler_MaskMap);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 tangentOS : TANGENT;
                float2 uv : TEXCOORD0;
                float2 lightmapUV : TEXCOORD1;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half4 tangentWS : TEXCOORD2;
                float2 uv : TEXCOORD3;
                half4 wear : TEXCOORD4;      // x randslijtage, y occlusie, z fogfactor
                DECLARE_LIGHTMAP_OR_SH(lightmapUV, vertexSH, 5);
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                VertexPositionInputs pos = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs nrm = GetVertexNormalInputs(input.normalOS, input.tangentOS);
                o.positionCS = pos.positionCS;
                o.positionWS = pos.positionWS;
                o.normalWS = nrm.normalWS;

                #if defined(_WORLDUV)
                    // Eén projectie per vlak op basis van de wereldnormaal (architectuur is as-uitgelijnd).
                    float3 n = abs(nrm.normalWS);
                    float3 p = pos.positionWS;
                    float3 t, b;
                    float2 uv;
                    if (n.y >= n.x && n.y >= n.z) { uv = p.xz; t = float3(1, 0, 0); b = float3(0, 0, 1); }
                    else if (n.x >= n.z)          { uv = p.zy; t = float3(0, 0, 1); b = float3(0, 1, 0); }
                    else                          { uv = p.xy; t = float3(1, 0, 0); b = float3(0, 1, 0); }
                    o.uv = uv / _Tile;
                    float sgn = dot(cross(nrm.normalWS, t), b) < 0 ? -1.0 : 1.0;
                    o.tangentWS = half4(t, sgn);
                #else
                    o.uv = input.uv / _Tile;
                    o.tangentWS = half4(nrm.tangentWS, input.tangentOS.w * GetOddNegativeScale());
                #endif

                // Meshes zonder slijtagedata (alpha niet 0.5) blijven ongemoeid.
                half hasData = step(abs(input.color.a - 0.5h), 0.1h);
                o.wear = half4(input.color.r * hasData, input.color.g * hasData, ComputeFogFactor(pos.positionCS.z), 0);

                OUTPUT_LIGHTMAP_UV(input.lightmapUV, unity_LightmapST, o.lightmapUV);
                OUTPUT_SH(o.normalWS, o.vertexSH);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

                half3 detail = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb;
                half4 mask = SAMPLE_TEXTURE2D(_MaskMap, sampler_MaskMap, i.uv);
                half3 normalTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv), _BumpScale);

                // Randslijtage op afschuiningen (vertexkleur), opgebroken door het masker, plus losse schilfers.
                half edge = i.wear.x * saturate(0.45 + mask.r * 1.6);
                half wear = saturate((edge + mask.r * 0.65) * _WearStrength);

                half3 albedo = _BaseColor.rgb * detail * _DetailGain;
                albedo = lerp(albedo, _WearColor.rgb * detail * _DetailGain, wear);

                // Architectuur negeert de vertex-occlusie: anders verschillen opnieuw geëxporteerde muren van de andere.
                #if defined(_WORLDUV)
                    half occlusion = mask.g;
                #else
                    half occlusion = mask.g * (1 - 0.5 * i.wear.y);
                #endif

                half3 bitangent = i.tangentWS.w * cross(i.normalWS, i.tangentWS.xyz);
                half3 normalWS = NormalizeNormalPerPixel(
                    TransformTangentToWorld(normalTS, half3x3(i.tangentWS.xyz, bitangent, i.normalWS)));

                InputData inputData = (InputData)0;
                inputData.positionWS = i.positionWS;
                inputData.positionCS = i.positionCS;
                inputData.normalWS = normalWS;
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.positionWS);
                inputData.shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                inputData.fogCoord = InitializeInputDataFog(float4(i.positionWS, 1), i.wear.z);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                inputData.bakedGI = SAMPLE_GI(i.lightmapUV, i.vertexSH, normalWS);
                inputData.shadowMask = SAMPLE_SHADOWMASK(i.lightmapUV);

                SurfaceData surface = (SurfaceData)0;
                surface.albedo = albedo;
                surface.metallic = _Metallic;
                surface.smoothness = saturate(_Smoothness * mask.a);
                surface.normalTS = normalTS;
                surface.occlusion = occlusion;
                surface.alpha = 1;

                half4 color = UniversalFragmentPBR(inputData, surface);
                color.rgb = MixFog(color.rgb, inputData.fogCoord);
                return color;
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float4 vert(Attributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 lightDir = normalize(_LightPosition - positionWS);
                #else
                    float3 lightDir = _LightDirection;
                #endif
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDir));
                return ApplyShadowClamping(positionCS);
            }

            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return o;
            }

            half4 frag(Varyings input) : SV_Target { return input.positionCS.z; }
            ENDHLSL
        }
    }

    Fallback "Universal Render Pipeline/Lit"
}
