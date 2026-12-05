Shader "Arkon/ToonOutline"
{
    Properties
    {
        _BaseColor ("Base Color", Color) = (1,1,1,1)
        _Color ("Base Color (Legacy)", Color) = (1,1,1,1)
        _BaseMap ("Texture", 2D) = "white" {}
        _MainTex ("Texture (Legacy)", 2D) = "white" {}
        _OutlineColor ("Outline Color", Color) = (0.03, 0.03, 0.05, 1)
        _OutlineWidth ("Outline Width", Range(0.0, 0.08)) = 0.022
        _ShadowTint ("Shadow Tint", Color) = (0.55, 0.57, 0.65, 1)
        _Emission ("Emission", Color) = (0,0,0,0)
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }

        // Pass 1: Cel-Shaded Forward + Additional Point Lights (URP)
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 worldNormal : TEXCOORD1;
                float3 worldPos : TEXCOORD2;
            };

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _Color;
                half4 _OutlineColor;
                float _OutlineWidth;
                half4 _ShadowTint;
                half4 _Emission;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(IN.normalOS);
                OUT.positionHCS = posInputs.positionCS;
                OUT.worldPos = posInputs.positionWS;
                OUT.worldNormal = normInputs.normalWS;
                OUT.uv = TRANSFORM_TEX(IN.uv, _MainTex);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, IN.uv) * _Color;
                float3 normal = normalize(IN.worldNormal);

                Light mainLight = GetMainLight();
                float ndotl = dot(normal, mainLight.direction);
                float toon = smoothstep(0.05, 0.18, ndotl);
                half3 lit = lerp(tex.rgb * _ShadowTint.rgb, tex.rgb * mainLight.color, toon);

                // Point lights (Postes, Braseiros, Cristal Verde, Despertar)
                #ifdef _ADDITIONAL_LIGHTS
                uint lightCount = GetAdditionalLightsCount();
                for (uint li = 0u; li < lightCount; ++li)
                {
                    Light addLight = GetAdditionalLight(li, IN.worldPos);
                    float addNdotL = max(0.0, dot(normal, addLight.direction));
                    float addToon = smoothstep(0.02, 0.28, addNdotL);
                    lit += tex.rgb * addLight.color * addLight.distanceAttenuation * addToon;
                }
                #endif

                half3 ambient = SampleSH(normal) * tex.rgb * 0.55;
                half3 finalCol = lit + ambient + _Emission.rgb;
                return half4(finalCol, 1.0);
            }
            ENDHLSL
        }

        // Pass 2: Comic Black Ink Outline
        Pass
        {
            Name "Outline"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Front

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _Color;
                half4 _OutlineColor;
                float _OutlineWidth;
                half4 _ShadowTint;
                half4 _Emission;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 extruded = IN.positionOS.xyz + normalize(IN.normalOS) * _OutlineWidth;
                OUT.positionHCS = TransformObjectToHClip(extruded);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                return _OutlineColor;
            }
            ENDHLSL
        }
    }
    Fallback "Universal Render Pipeline/Lit"
}
