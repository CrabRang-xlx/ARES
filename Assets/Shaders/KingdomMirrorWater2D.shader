Shader "EpochOfWar/2D/KingdomMirrorWater"
{
    Properties
    {
        _WaterShallowColor("Water Shallow Tint", Color) = (0.17, 0.12, 0.15, 1)
        _WaterDeepColor("Water Deep Tint", Color) = (0.095, 0.075, 0.105, 1)
        _ShoreFoamColor("Shoreline Glint Color", Color) = (0.43, 0.36, 0.40, 1)
        _ReflectionScale("Reflection Vertical Scale", Range(0.6, 1.35)) = 1.0
        _ReflectionStrength("Reflection Opacity", Range(0.2, 1.0)) = 0.78
        _RippleAmplitudePx("Max Ripple Offset (px)", Range(0.5, 6.0)) = 2.5
        _RippleSpeed("Ripple Speed", Range(0.5, 6.0)) = 2.2
        _FireShimmerStrength("Firelight Vertical Shimmer", Range(0.0, 1.5)) = 0.85
        _ShockwaveDistortPx("Shockwave Distort (px)", Range(1.0, 10.0)) = 5.0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off
        ZTest Always

        Pass
        {
            Name "KingdomMirrorWaterPass"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _WaterShallowColor;
                half4 _WaterDeepColor;
                half4 _ShoreFoamColor;
                float _ReflectionScale;
                float _ReflectionStrength;
                float _RippleAmplitudePx;
                float _RippleSpeed;
                float _FireShimmerStrength;
                float _ShockwaveDistortPx;
            CBUFFER_END

            // Per-camera parameters pushed via MaterialPropertyBlock
            float _WaterLineUV;
            float _CamWorldMinX;
            float _CamWorldWidth;
            float2 _VirtualRes;
            float _WaterLineWorldY;

            // Global shockwave ring buffer pushed by EpochOfWar.Core.WaterShockwaveBus
            // x = worldX, y = startTime, z = maxRadius (world units), w = strength
            float4 _WaterShockwaves[8];
            int _WaterShockwaveCount;
            float _WaterReflectionEnabled;

            half WarmLight(half3 color)
            {
                half warmth = smoothstep(0.14h, 0.48h, color.r - color.b);
                half luminance = dot(color, half3(0.299h, 0.587h, 0.114h));
                return warmth * smoothstep(0.38h, 0.76h, luminance);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;

                // Sample crisp base pixel first
                half4 baseCol = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_PointClamp, uv);

                if (_WaterLineUV <= 0.002)
                    return baseCol;

                float2 res = max(_VirtualRes, float2(640.0, 360.0));
                float2 px = floor(uv * res);
                float2 snapUV = (px + 0.5) / res;

                // Above the shoreline: leave world completely untouched
                if (snapUV.y > _WaterLineUV)
                    return baseCol;

                float depthUV = max(0.0, _WaterLineUV - snapUV.y);
                float depthNorm = saturate(depthUV / max(_WaterLineUV, 0.001));
                float depthPx = depthUV * res.y;
                float t = _Time.y;

                // Anchor the water grid to the world and measure rows down from the bank.
                float worldX = _CamWorldMinX + snapUV.x * _CamWorldWidth;
                float2 waterPx = floor(float2(worldX * res.x / max(_CamWorldWidth, 0.001), depthPx));

                // Depth-graded pixel-stepped horizontal sine ripple (Kingdom Two Crowns water breakup)
                float rowBand = floor(waterPx.y * 0.5);
                float wave1 = sin(rowBand * 0.85 + t * _RippleSpeed + sin(waterPx.x * 0.04 + t * 0.7) * 1.4);
                float wave2 = sin(rowBand * 1.9 - t * (_RippleSpeed * 1.35) + waterPx.x * 0.07);
                float amplitude = lerp(0.18, _RippleAmplitudePx, smoothstep(0.0, 0.14, depthNorm));
                float ripplePx = (wave1 * 0.65 + wave2 * 0.35) * amplitude;

                // Reactive oval ripples from impact splashes, Fervor skills and oar wakes.
                float worldDepth = depthUV * (_CamWorldWidth * (res.y / res.x));
                float shockOffsetPx = 0.0;
                float shockFoam = 0.0;

                [unroll]
                for (int i = 0; i < 8; i++)
                {
                    float4 sw = _WaterShockwaves[i];
                    float strength = sw.w;
                    if (strength <= 0.001)
                        continue;

                    float age = t - sw.y;
                    if (age < 0.0 || age > 2.4)
                        continue;

                    float life = 1.0 - saturate(age / 2.4);
                    float maxR = max(sw.z, 2.0);
                    float currentR = maxR * saturate(age / 1.65);
                    float dx = worldX - sw.x;
                    // Elliptical perspective foreshortening across open water & Trireme lane + subtle organic pixel wave breakup
                    float dy = (worldDepth - 1.35) * 1.45;
                    float wavePerturb = sin(worldX * 2.2 + t * 2.6) * 0.16 + sin(worldDepth * 5.0 - t * 3.1) * 0.10;
                    float dist = sqrt(dx * dx + dy * dy) + wavePerturb;
                    float ringDelta = dist - currentR;
                    float ringWidth = 0.60 + age * 0.50;
                    float envelope = exp(-(ringDelta * ringDelta) / max(0.08, ringWidth * ringWidth));
                    float rippleWave = sin(ringDelta * 8.5 - age * 7.5) * envelope * life * strength;

                    shockOffsetPx += rippleWave * _ShockwaveDistortPx;
                    float crest = smoothstep(0.40, 0.90, cos(ringDelta * 8.5 - age * 7.5));
                    shockFoam = max(shockFoam, saturate(envelope * life * strength * crest));
                }

                // Snap horizontal distortion strictly to virtual pixel increments (Zero Mixels)
                float totalOffsetPx = floor(ripplePx + shockOffsetPx + 0.5);
                float reflX = clamp(snapUV.x + totalOffsetPx / res.x, 0.5 / res.x, 1.0 - 0.5 / res.x);
                float reflY = clamp(_WaterLineUV + depthUV * _ReflectionScale, 0.5 / res.y, 1.0 - 0.5 / res.y);
                float2 reflUV = (floor(float2(reflX, reflY) * res) + 0.5) / res;

                half3 reflCol = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_PointClamp, reflUV).rgb;

                // Extend warm reflected sources down the same pixel-stepped columns.
                float2 fireStep = float2(0.0, 6.0 / res.y);
                half3 fireNear = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_PointClamp, saturate(reflUV + fireStep)).rgb;
                half3 fireFar = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_PointClamp, saturate(reflUV + fireStep * 2.0)).rgb;
                half3 fireStreak = max(reflCol * WarmLight(reflCol),
                    max(fireNear * WarmLight(fireNear) * 0.82h, fireFar * WarmLight(fireFar) * 0.58h));
                float shimmer = 0.75 + 0.25 * sin(rowBand * 0.54 - t * 2.1);
                fireStreak *= _FireShimmerStrength * shimmer * (1.0 - depthNorm * 0.72);

                half3 waterTint = lerp(_WaterShallowColor.rgb, _WaterDeepColor.rgb, pow(depthNorm, 0.78));
                float reflFade = _ReflectionStrength * lerp(0.88, 0.34, depthNorm);
                half3 waterRgb = lerp(waterTint, reflCol * lerp(half3(0.82h, 0.76h, 0.88h), waterTint * 1.95h, depthNorm), reflFade);
                waterRgb += fireStreak;

                // Broad continuous twilight ribbons, softened toward the far depths.
                float sheen = 0.5 + 0.5 * sin(worldX * 0.14 - t * 0.45 + sin(rowBand * 0.35));
                float rose = 0.5 + 0.5 * sin(rowBand * 0.17 + worldX * 0.045 + t * 0.22);
                half3 twilight = lerp(half3(0.53h, 0.28h, 0.12h), half3(0.42h, 0.15h, 0.24h), rose);
                float sheenDepth = (1.0 - smoothstep(0.05, 0.94, depthNorm));
                waterRgb += twilight * (0.025 + sheen * sheen * 0.16) * sheenDepth;
                half3 rippleCrestCol = lerp(_ShoreFoamColor.rgb, half3(0.76h, 0.42h, 0.24h), 0.62h);
                waterRgb = lerp(waterRgb, rippleCrestCol, saturate(shockFoam * 0.42));

                // Soft contact shadow below the wet stones, fading over seven virtual pixels.
                waterRgb *= lerp(0.52, 1.0, smoothstep(0.0, 7.0, depthPx));

                if (waterPx.y <= 3.0)
                {
                    float tide = 0.5 + 0.5 * sin(worldX * 0.46 + t * 1.35);
                    float lapDepth = 2.4 + 0.45 * sin(worldX * 0.31 - t * 0.85);
                    float lap = 1.0 - smoothstep(0.0, 1.15, abs(depthPx - lapDepth));
                    waterRgb = lerp(waterRgb, _ShoreFoamColor.rgb, lap * lerp(0.045, 0.17, tide));
                }

                // Opaque bank, hull, rigging and crew always cover every water effect.
                waterRgb = lerp(waterRgb, baseCol.rgb, saturate(baseCol.a));

                return half4(waterRgb, 1.0h);
            }
            ENDHLSL
        }
    }
}
