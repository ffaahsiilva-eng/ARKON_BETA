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
        _RimColor ("Rim Color", Color) = (0,0,0,1)
        _RimPower ("Rim Power", Range(0.5, 8.0)) = 3.0
        // Vidro/luz: as áreas claras da textura viram uma cor quente emissiva.
        _GlowTint ("Glow Tint", Color) = (0,0,0,1)
        _GlowStart ("Glow Start", Range(0.0, 1.0)) = 0.72
        _GlowBoost ("Glow Boost", Range(0.0, 4.0)) = 0.0
        _Saturation ("Saturation", Range(0.0, 2.5)) = 1.0
    }

    // SubShader 1: Universal Render Pipeline (URP)
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }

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
                half4 _RimColor;
                float _RimPower;
                half4 _GlowTint;
                float _GlowStart;
                float _GlowBoost;
                float _Saturation;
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

                // Saturação opcional: personagens em cartoon pedem cor mais viva.
                half lum = dot(tex.rgb, half3(0.299, 0.587, 0.114));
                tex.rgb = lerp(half3(lum, lum, lum), tex.rgb, _Saturation);

                Light mainLight = GetMainLight();
                float ndotl = dot(normal, mainLight.direction);
                float toon = smoothstep(0.05, 0.18, ndotl);
                half3 lit = lerp(tex.rgb * _ShadowTint.rgb, tex.rgb * mainLight.color, toon);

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
                float3 viewDir = normalize(GetWorldSpaceViewDir(IN.worldPos));
                float rim = pow(1.0 - saturate(dot(normal, viewDir)), max(0.5, _RimPower));
                half3 finalCol = lit + ambient + _Emission.rgb + _RimColor.rgb * rim;

                // Vidro do lampião: trechos claros da textura recebem a cor da luz,
                // com brilho acima de 1 para o bloom desenhar o halo amarelo.
                float texLum = dot(tex.rgb, float3(0.299, 0.587, 0.114));
                float glow = smoothstep(_GlowStart, 1.0, texLum) * saturate(_GlowBoost);
                finalCol = lerp(finalCol, _GlowTint.rgb * max(1.0, _GlowBoost), glow);
                return half4(finalCol, 1.0);
            }
            ENDHLSL
        }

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

    // SubShader 2: Fallback para Built-In caso URP ainda não tenha sido ativado
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }

        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            Cull Back

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "Lighting.cginc"

            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 worldNormal : TEXCOORD1; };

            sampler2D _MainTex;
            float4 _MainTex_ST;
            fixed4 _Color;
            fixed4 _ShadowTint;
            fixed4 _Emission;

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.worldNormal = UnityObjectToWorldNormal(v.normal);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 tex = tex2D(_MainTex, i.uv) * _Color;
                float3 normal = normalize(i.worldNormal);
                float ndotl = dot(normal, normalize(_WorldSpaceLightPos0.xyz));
                float toon = smoothstep(0.05, 0.18, ndotl);
                fixed3 lit = lerp(tex.rgb * _ShadowTint.rgb, tex.rgb * _LightColor0.rgb, toon);
                return fixed4(lit + ShadeSH9(half4(normal, 1)) * tex.rgb * 0.6 + _Emission.rgb, 1.0);
            }
            ENDCG
        }

        Pass
        {
            Cull Front
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; };
            struct v2f { float4 pos : SV_POSITION; };
            float _OutlineWidth;
            fixed4 _OutlineColor;
            v2f vert(appdata v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex + float4(normalize(v.normal) * _OutlineWidth, 0)); return o; }
            fixed4 frag(v2f i) : SV_Target { return _OutlineColor; }
            ENDCG
        }
    }

    Fallback "Universal Render Pipeline/Lit"
}
