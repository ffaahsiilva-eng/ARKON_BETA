Shader "Arkon/HairCutout"
{
    // Cabelo importado do Tripo: a textura tem cabelo castanho e a pele clara da
    // cabeça-manequim. O shader descarta os pixels de pele (pouca saturação),
    // deixando só o cabelo visível em volta do crânio do personagem.
    Properties
    {
        _BaseMap ("Textura", 2D) = "white" {}
        _BaseColor ("Cor", Color) = (1, 1, 1, 1)
        _CutSaturation ("Saturação mínima", Range(0, 1)) = 0.16
        _CutLuminance ("Luminância máxima", Range(0, 1)) = 0.72
        _Ambient ("Ambiente", Range(0, 1)) = 0.35
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "TransparentCutout"
            "Queue" = "AlphaTest"
            "RenderPipeline" = "UniversalPipeline"
        }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half _CutSaturation;
                half _CutLuminance;
                half _Ambient;
            CBUFFER_END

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
                float3 normalWS : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs positions = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normals = GetVertexNormalInputs(input.normalOS);
                output.positionHCS = positions.positionCS;
                output.positionWS = positions.positionWS;
                output.normalWS = normals.normalWS;
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv) * _BaseColor;

                half maxChannel = max(tex.r, max(tex.g, tex.b));
                half minChannel = min(tex.r, min(tex.g, tex.b));
                half saturation = maxChannel > 0.001 ? (maxChannel - minChannel) / maxChannel : 0;
                // Cabelo: saturado e escuro. Pele do manequim: clara e cinzenta.
                clip(saturation - _CutSaturation + (_CutLuminance - maxChannel));

                Light mainLight = GetMainLight();
                half diffuse = saturate(dot(normalize(input.normalWS), mainLight.direction));
                half3 lighting = _Ambient + mainLight.color * diffuse;
                return half4(tex.rgb * lighting, 1);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
