Shader "Hidden/PSX-PostProcess-URP"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        LOD 100
        ZWrite Off
        Cull Off
        ZTest Always

        Pass
        {
            Name "PSX_PostProcess_Pass"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _TargetResolution;
                float _PixelationFactor;
                int _ColorEmulationMode;
                float4 _ColorResolution;
                float4 _DitherResolution;
                float _HighResDitherMatrix;
                float _DitheringScale;
                float _InterlacingEnabled;
                int _InterlacingSize;
                float _InterlacedFrameIndex;
                float _InterlacingDarkness;
            CBUFFER_END

            // PS1 Authentic 4x4 Bayer Dither Matrix (-4 to +3)
            static const int kDitherMatrix4x4PS1[16] =
            {
                -4,  0, -3,  1,
                 2, -2,  3, -1,
                -3,  1, -4,  0,
                 3, -1,  2, -2
            };

            // Standard 4x4 Bayer Matrix (0 to 15)
            static const int kDitherMatrix4x4[16] =
            {
                 0,  8,  2, 10,
                12,  4, 14,  6,
                 3, 11,  1,  9,
                15,  7, 13,  5
            };

            // Standard 2x2 Bayer Matrix (0 to 3)
            static const int kDitherMatrix2x2[4] =
            {
                0, 3,
                2, 1
            };

            float GetCustomDitherThreshold(int2 pixelPos)
            {
                int x = (pixelPos.x % 4 + 4) % 4;
                int y = (pixelPos.y % 4 + 4) % 4;

                if (_HighResDitherMatrix > 0.75)
                {
                    return kDitherMatrix4x4PS1[x + y * 4] * 0.125;
                }
                else if (_HighResDitherMatrix > 0.25)
                {
                    return kDitherMatrix4x4[x + y * 4] * 0.0625;
                }
                else
                {
                    int x2 = (pixelPos.x % 2 + 2) % 2;
                    int y2 = (pixelPos.y % 2 + 2) % 2;
                    return kDitherMatrix2x2[x2 + y2 * 2] * 0.25;
                }
            }

            float DitherColorChannel(float color, float ditherOffset, float ditherStep)
            {
                float dist = fmod(color, ditherStep);
                float baseValue = floor(color / ditherStep) * ditherStep;
                float nudgedValue = (dist + ditherOffset * ditherStep) / ditherStep;
                return baseValue + ditherStep * floor(nudgedValue);
            }

            float QuantizeChannel(float color, float ditherOffset, float ditherStep)
            {
                float dist = fmod(color, ditherStep);
                float baseValue = floor(color / ditherStep) * ditherStep;
                return (ditherOffset < dist / ditherStep - 0.001) ? (baseValue + ditherStep) : baseValue;
            }

            float3 ApplyPS1AccurateDither(float3 color, int2 pixelPos)
            {
                int x = (pixelPos.x % 4 + 4) % 4;
                int y = (pixelPos.y % 4 + 4) % 4;
                int ditherOffset = kDitherMatrix4x4PS1[x + y * 4];

                // Convert 0..1 to 0..255 (8-bit) and add offset
                int3 col255 = int3(round(saturate(color) * 255.0)) + ditherOffset;
                // Shift 3 bits down to get 5-bit depth (0..31, 32 levels)
                col255 = clamp(col255 >> 3, 0, 31);
                // Normalize back to 0..1
                return (float3)col255 / 31.0;
            }

            float3 ApplyCustomDither(float3 color, int2 pixelPos)
            {
                float threshold = GetCustomDitherThreshold(pixelPos);
                float3 dStep = 1.0 / max(_DitherResolution.rgb, float3(1.0, 1.0, 1.0));
                float3 cStep = 1.0 / max(_ColorResolution.rgb, float3(1.0, 1.0, 1.0));

                color.r = QuantizeChannel(color.r, 0.5, cStep.r);
                color.g = QuantizeChannel(color.g, 0.5, cStep.g);
                color.b = QuantizeChannel(color.b, 0.5, cStep.b);

                color.r = DitherColorChannel(color.r, threshold, dStep.r);
                color.g = DitherColorChannel(color.g, threshold, dStep.g);
                color.b = DitherColorChannel(color.b, threshold, dStep.b);

                return saturate(color);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float2 screenRes = _ScreenParams.xy;
                float2 targetRes = _TargetResolution.xy;

                if (targetRes.x <= 1.0 || targetRes.y <= 1.0)
                {
                    targetRes = screenRes * max(0.01, _PixelationFactor);
                }

                float2 uv = input.texcoord;
                float2 pixelIndex = floor(uv * targetRes);
                float2 pixelatedUV = (pixelIndex + 0.5) / targetRes;

                // Sample texture with point sampling
                half4 col = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_PointClamp, pixelatedUV);

                // Dithering pixel position (scaled by dithering scale)
                int2 ditherCoord = int2(floor(pixelIndex * max(0.01, _DitheringScale)));

                // Color Emulation
                // 1 = Fullscreen Customizable, 2 = Fullscreen Accurate (PS1 15-bit)
                if (_ColorEmulationMode == 2)
                {
                    col.rgb = ApplyPS1AccurateDither(col.rgb, ditherCoord);
                }
                else if (_ColorEmulationMode == 1)
                {
                    col.rgb = ApplyCustomDither(col.rgb, ditherCoord);
                }

                // CRT Interlacing / Scanlines
                if (_InterlacingEnabled > 0.5 && _InterlacingSize > 0)
                {
                    int lineIndex = int(pixelIndex.y) / _InterlacingSize;
                    bool isEvenLine = (lineIndex % 2) == int(_InterlacedFrameIndex);
                    if (isEvenLine)
                    {
                        col.rgb *= (1.0 - saturate(_InterlacingDarkness));
                    }
                }

                return col;
            }
            ENDHLSL
        }
    }
    Fallback Off
}
