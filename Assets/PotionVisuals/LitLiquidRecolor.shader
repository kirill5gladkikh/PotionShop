Shader "Potion Shop/Lit Liquid Recolor"
{
    Properties
    {
        [PerRendererData] _MainTex("Sprite", 2D) = "white" {}
        _MaskTex("Light Mask", 2D) = "white" {}
        _NormalMap("Normal Map", 2D) = "bump" {}
        [HideInInspector] _Color("Tint", Color) = (1,1,1,1)
        [PerRendererData] _PotionPigment("Potion Pigment", Vector) = (0,0,0,0)
        [PerRendererData] _LiquidRegion("Sprite center and half extents", Vector) = (0,0,0,0)
        [PerRendererData] _LiquidMotion("Spin, shear, fill, mode", Vector) = (0,0,0,0)
        _PigmentStrength("Pigment Strength", Range(0,1)) = 1
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
        Cull Off
        ZWrite Off

        Pass
        {
            Tags { "LightMode"="Universal2D" }

            HLSLPROGRAM
            #pragma vertex LiquidVertex
            #pragma fragment LiquidFragment
            #pragma multi_compile_instancing
            #pragma multi_compile _ DEBUG_DISPLAY
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/ShapeLightShared.hlsl"

            struct Attributes
            {
                COMMON_2D_INPUTS
                half4 color : COLOR;
            };

            struct Varyings
            {
                COMMON_2D_LIT_OUTPUTS
                half4 color : COLOR;
            };

            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Lit2DCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float4 _PotionPigment;
                float4 _LiquidRegion;
                float4 _LiquidMotion;
                half _PigmentStrength;
            CBUFFER_END

            Varyings LiquidVertex(Attributes input)
            {
                SetUpSpriteInstanceProperties();
                input.positionOS = UnityFlipSprite(input.positionOS, unity_SpriteProps.xy);
                Varyings output = CommonLitVertex(input);
                output.color = input.color * _Color * unity_SpriteColor;
                return output;
            }

            half3 ToHSV(half3 rgb)
            {
                half maxValue = max(rgb.r, max(rgb.g, rgb.b));
                half minValue = min(rgb.r, min(rgb.g, rgb.b));
                half chroma = maxValue - minValue;
                half divisor = max(chroma, 0.0001h);
                half hue = maxValue == rgb.r ? (rgb.g - rgb.b) / divisor :
                    maxValue == rgb.g ? 2.0h + (rgb.b - rgb.r) / divisor :
                    4.0h + (rgb.r - rgb.g) / divisor;
                return half3(frac(hue / 6.0h), chroma / max(maxValue, 0.0001h), maxValue);
            }

            half3 FromHSV(half3 hsv)
            {
                half3 channels = saturate(abs(frac(hsv.xxx + half3(0.0h, 0.667h, 0.333h)) * 6.0h - 3.0h) - 1.0h);
                return hsv.z * lerp(half3(1,1,1), channels, hsv.y);
            }

            half3 Recolor(half3 original)
            {
                half strength = saturate(_PotionPigment.a * _PigmentStrength);
                if (strength <= 0.0h)
                    return original;

                half3 source = original;
                #ifndef UNITY_COLORSPACE_GAMMA
                source = LinearToSRGB(source);
                #endif

                half3 shading = ToHSV(source);
                half3 pigment = ToHSV(saturate(_PotionPigment.rgb));
                half whiteHighlight = smoothstep(0.71h, 0.98h, shading.z) *
                    (1.0h - smoothstep(0.12h, 0.43h, shading.y));
                half saturation = pigment.y * lerp(0.86h, 1.0h, shading.y);
                half value = shading.z + 0.24h * (pigment.z - 0.55h) * (1.0h - abs(2.0h * shading.z - 1.0h));
                half3 recolored = FromHSV(half3(pigment.x, saturation, saturate(value)));
                recolored = lerp(recolored, source, whiteHighlight);

                #ifndef UNITY_COLORSPACE_GAMMA
                recolored = SRGBToLinear(recolored);
                #endif
                return lerp(original, recolored, strength);
            }

            half4 LiquidFragment(Varyings input) : SV_Target
            {
                half4 raw = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);
                if (_LiquidMotion.w > 0.5)
                {
                    // Work within this sprite's sub-rectangle of the alchemy sheet.
                    float2 p = (input.uv - _LiquidRegion.xy) / _LiquidRegion.zw;
                    if (_LiquidMotion.w < 1.5)
                    {
                        // Viscous drag slows the outer layers. Keep the painted lip fixed.
                        float r2 = dot(p, p);
                        float angle = _LiquidMotion.x - _LiquidMotion.y * r2;
                        float sn, cs;
                        sincos(angle, sn, cs);
                        float2 rotated = float2(cs * p.x + sn * p.y, cs * p.y - sn * p.x);
                        float2 uv = _LiquidRegion.xy + clamp(rotated, -.985, .985) * _LiquidRegion.zw;
                        half4 current = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv);
                        raw.rgb = lerp(raw.rgb, current.rgb, current.a * (1.0 - smoothstep(.73, .91, r2)));
                    }
                    else if (_LiquidMotion.w > 2.5)
                    {
                        // The bowl dips through a curved moving waterline. Fade the wood
                        // into the same pigment as the liquid without clipping the spoon.
                        float across = p.y * 3.0;
                        float depth = p.x - .565 - .085 * across * across
                            - .019 * _LiquidMotion.y * sin(_LiquidMotion.x + 3.0 * across);
                        float wet = smoothstep(-.05, .12, depth);
                        half3 pigment = _PotionPigment.rgb;
                        #ifndef UNITY_COLORSPACE_GAMMA
                            pigment = SRGBToLinear(pigment);
                        #endif
                        raw.rgb = lerp(raw.rgb, pigment, .69 * wet);
                        raw.rgb += half3(.48, .61, .64) * (1.0 - smoothstep(0, .033, abs(depth)));
                        raw.a *= 1.0 - .84 * smoothstep(-.035, .36, depth);
                    }
                    else
                    {
                        // Reveal the glass contents from the bottom without flattening the painted base.
                        float y = p.y * .5 + .5;
                        raw.a *= 1.0 - smoothstep(_LiquidMotion.z - .006, _LiquidMotion.z + .006, y);
                    }
                }
                raw *= input.color;
                half4 mask = SAMPLE_TEXTURE2D(_MaskTex, sampler_MaskTex, input.uv);
                half3 normalTS = UnpackNormal(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, input.uv));
                SurfaceData2D surfaceData;
                InputData2D inputData;
                InitializeSurfaceData(Recolor(raw.rgb), raw.a, mask, normalTS, surfaceData);
                InitializeInputData(input.uv, input.lightingUV, inputData);
                #if defined(DEBUG_DISPLAY)
                SETUP_DEBUG_TEXTURE_DATA_2D_NO_TS(inputData, input.positionWS, input.positionCS, _MainTex);
                surfaceData.normalWS = input.normalWS;
                #endif
                return CombinedShapeLightShared(surfaceData, inputData);
            }
            ENDHLSL
        }
    }
}
