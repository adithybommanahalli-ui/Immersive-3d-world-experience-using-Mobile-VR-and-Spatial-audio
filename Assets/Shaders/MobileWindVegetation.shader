Shader "Custom/MobileWindVegetation"
{
    Properties
    {
        _BaseMap ("Texture", 2D) = "white" {}
        _BaseColor ("Color", Color) = (1, 1, 1, 1)
        _WindStrength ("Wind Strength", Range(0, 0.5)) = 0.08
        _WindSpeed ("Wind Speed", Range(0, 5)) = 1.2
        _WindDirection ("Wind Direction", Vector) = (1, 0, 0.5, 0)
        _Cutoff ("Alpha Cutoff", Range(0, 1)) = 0.5
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "TransparentCutout"
            "Queue" = "AlphaTest"
            "RenderPipeline" = "UniversalPipeline"
        }

        Cull Off

        Pass
        {
            Name "WindForward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                float3 normalOS : NORMAL;
                float4 color : COLOR; // vertex color: use G channel as sway weight
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
                float fogFactor : TEXCOORD3;
            };

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                float _WindStrength;
                float _WindSpeed;
                float4 _WindDirection;
                half _Cutoff;
            CBUFFER_END

            Varyings vert(Attributes input)
            {
                Varyings output;

                float3 posOS = input.positionOS.xyz;
                float3 posWS = TransformObjectToWorld(posOS);

                // Wind sway: use vertex height as weight (top sways more than bottom)
                // Also use vertex color green channel if available
                float heightWeight = saturate(posOS.y * 0.5); // assumes Y-up local
                float swayWeight = max(heightWeight, input.color.g);

                // Per-object variation using world position hash
                float hash = frac(sin(dot(floor(posWS.xz * 0.1), float2(12.9898, 78.233))) * 43758.5453);

                // Multi-frequency wind
                float time = _Time.y * _WindSpeed;
                float sway1 = sin(time + hash * 6.28 + posWS.x * 0.5) * _WindStrength;
                float sway2 = sin(time * 1.7 + hash * 3.14 + posWS.z * 0.3) * _WindStrength * 0.4;
                float sway3 = sin(time * 0.5 + hash * 1.57) * _WindStrength * 0.2; // slow gust

                float3 windOffset = normalize(_WindDirection.xyz) * (sway1 + sway3);
                windOffset += float3(0, 0, 1) * sway2;

                posOS += windOffset * swayWeight;

                VertexPositionInputs vpi = GetVertexPositionInputs(posOS);
                output.positionCS = vpi.positionCS;
                output.positionWS = vpi.positionWS;
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.fogFactor = ComputeFogFactor(vpi.positionCS.z);

                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                half4 texColor = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                half4 color = texColor * _BaseColor;

                // Alpha cutout
                clip(color.a - _Cutoff);

                // Simple Lambert lighting
                Light mainLight = GetMainLight();
                half NdotL = saturate(dot(input.normalWS, mainLight.direction));
                half3 diffuse = color.rgb * mainLight.color.rgb * (NdotL * 0.6 + 0.4); // half-Lambert

                half3 ambient = SampleSH(input.normalWS) * color.rgb;
                half3 finalColor = diffuse + ambient * 0.3;

                finalColor = MixFog(finalColor, input.fogFactor);

                return half4(finalColor, 1.0);
            }
            ENDHLSL
        }

        // Shadow caster pass
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }

            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Off

            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            float3 _LightDirection;

            Varyings ShadowVert(Attributes input)
            {
                Varyings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, _LightDirection));
                output.positionCS = positionCS;
                return output;
            }

            half4 ShadowFrag(Varyings input) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }
    }

    FallBack "Universal Render Pipeline/Lit"
}
