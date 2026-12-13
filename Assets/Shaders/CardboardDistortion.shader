Shader "Cardboard/CardboardDistortion"
{
    Properties
    {
        // _MainTex is set automatically by Graphics.Blit (left eye RenderTexture)
        _MainTex       ("Left Eye Texture",       2D)      = "black" {}
        _RightTex      ("Right Eye Texture",      2D)      = "black" {}
        _DistortionK   ("Distortion Coefficients (k1, k2, 0, 0)", Vector) = (0.34, 0.55, 0.0, 0.0)
        _DividerWidth  ("Divider Width",          Range(0.0, 0.02)) = 0.003
        _VignetteRadius("Vignette Radius",        Float)   = 0.5
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Overlay" }
        Cull Off
        ZWrite Off
        ZTest Always

        Pass
        {
            Name "CardboardDistortionPass"

            HLSLPROGRAM
            #pragma vertex   Vert
            #pragma fragment Frag

            // Use core URP include so this compiles in both URP and Built-in fallback
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            // Eye textures --------------------------------------------------
            TEXTURE2D(_MainTex);     // left eye  (set by Graphics.Blit)
            SAMPLER(sampler_MainTex);

            TEXTURE2D(_RightTex);
            SAMPLER(sampler_RightTex);

            // Per-material constants ----------------------------------------
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _DistortionK;
                float  _DividerWidth;
                float  _VignetteRadius;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv         = input.uv;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.uv;

                // ── Black centre divider ───────────────────────────────────
                if (abs(uv.x - 0.5) < _DividerWidth)
                    return half4(0.0, 0.0, 0.0, 1.0);

                bool isLeft = (uv.x < 0.5);

                // Normalise x to [0,1] within each eye's half-screen
                float2 eyeUV = float2(
                    isLeft ? uv.x * 2.0 : (uv.x - 0.5) * 2.0,
                    uv.y
                );

                // ── Barrel distortion ──────────────────────────────────────
                // Optical centre at (0.5, 0.5) of each eye
                float2 centre = float2(0.5, 0.5);
                float2 p  = eyeUV - centre;
                float  r2 = dot(p, p);
                float  factor = 1.0 + _DistortionK.x * r2 + _DistortionK.y * r2 * r2;
                float2 distUV = centre + p * factor;

                // Clip outside lens boundary
                if (distUV.x < 0.0 || distUV.x > 1.0 ||
                    distUV.y < 0.0 || distUV.y > 1.0)
                    return half4(0.0, 0.0, 0.0, 1.0);

                // Vignette ring
                if (length(p * factor) > _VignetteRadius)
                    return half4(0.0, 0.0, 0.0, 1.0);

                // ── Sample the correct eye texture ─────────────────────────
                if (isLeft)
                    return SAMPLE_TEXTURE2D(_MainTex,  sampler_MainTex,  distUV);
                else
                    return SAMPLE_TEXTURE2D(_RightTex, sampler_RightTex, distUV);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
