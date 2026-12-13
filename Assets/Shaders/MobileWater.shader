Shader "Custom/MobileWater"
{
    Properties
    {
        _BaseColor ("Water Color", Color) = (0.15, 0.45, 0.7, 0.75)
        _MainTex ("Texture", 2D) = "white" {}
        _FlowSpeed ("Flow Speed", Float) = 0.3
        _WaveAmplitude ("Wave Amplitude", Float) = 0.015
        _WaveFrequency ("Wave Frequency", Float) = 2.0
        _WaterTime ("Water Time", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
        }

        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            Name "WaterForward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float fogFactor : TEXCOORD2;
            };

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _BaseColor;
                float _FlowSpeed;
                float _WaveAmplitude;
                float _WaveFrequency;
                float _WaterTime;
            CBUFFER_END

            Varyings vert(Attributes input)
            {
                Varyings output;

                // Gentle wave vertex displacement (Y axis only)
                float3 posOS = input.positionOS.xyz;
                float wave1 = sin(posOS.x * _WaveFrequency + _WaterTime * _FlowSpeed * 3.0) * _WaveAmplitude;
                float wave2 = sin(posOS.z * _WaveFrequency * 0.7 + _WaterTime * _FlowSpeed * 2.3) * _WaveAmplitude * 0.7;
                posOS.y += wave1 + wave2;

                VertexPositionInputs vpi = GetVertexPositionInputs(posOS);
                output.positionCS = vpi.positionCS;
                output.positionWS = vpi.positionWS;
                output.uv = TRANSFORM_TEX(input.uv, _MainTex);
                output.fogFactor = ComputeFogFactor(vpi.positionCS.z);

                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                // Scrolling UV for flow effect
                float2 flowUV1 = input.uv + float2(_WaterTime * _FlowSpeed * 0.1, _WaterTime * _FlowSpeed * 0.05);
                float2 flowUV2 = input.uv * 1.3 + float2(-_WaterTime * _FlowSpeed * 0.08, _WaterTime * _FlowSpeed * 0.07);

                half4 tex1 = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, flowUV1);
                half4 tex2 = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, flowUV2);

                half4 texColor = lerp(tex1, tex2, 0.5);
                half4 finalColor = texColor * _BaseColor;

                // Simple specular highlight based on view direction
                float3 viewDir = normalize(_WorldSpaceCameraPos - input.positionWS);
                float fresnel = pow(1.0 - saturate(dot(float3(0,1,0), viewDir)), 3.0);
                finalColor.rgb += fresnel * 0.15;

                finalColor.rgb = MixFog(finalColor.rgb, input.fogFactor);

                return finalColor;
            }
            ENDHLSL
        }
    }

    FallBack "Universal Render Pipeline/Unlit"
}
