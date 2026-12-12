Shader "EpochOfWar/2D/KingdomMirrorWater"
{
    Properties
    {
        _WaterShallowColor("Water Shallow Tint", Color) = (0.16, 0.13, 0.21, 1)
        _WaterDeepColor("Water Deep Tint", Color) = (0.06, 0.06, 0.11, 1)
        _ShoreFoamColor("Shoreline Glint Color", Color) = (0.72, 0.56, 0.58, 1)
        _SparkleColor("Wave Sparkle Color", Color) = (0.94, 0.72, 0.56, 1)
        _ReflectionScale("Reflection Vertical Scale", Range(0.6, 1.35)) = 1.0
        _ReflectionStrength("Reflection Opacity", Range(0.2, 1.0)) = 0.78
        _RippleAmplitudePx("Max Ripple Offset (px)", Range(0.5, 6.0)) = 2.5
        _RippleSpeed("Ripple Speed", Range(0.5, 6.0)) = 2.2
        _FireShimmerStrength("Firelight Vertical Shimmer", Range(0.0, 1.5)) = 0.85
        _RainIntensity("Raindrop Ring Density", Range(0.0, 1.0)) = 0.35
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
                half4 _SparkleColor;
                float _ReflectionScale;
                float _ReflectionStrength;
                float _RippleAmplitudePx;
                float _RippleSpeed;
                float _FireShimmerStrength;
                float _RainIntensity;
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

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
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

                // Crisp 1-2px Kingdom shoreline highlight with gentle wave lapping
                float shoreLap = step(0.55, sin(px.x * 0.14 + t * 2.1) * 0.5 + 0.5);
                if (depthPx < (1.2 + shoreLap * 0.8))
                {
                    half3 shoreRgb = lerp(baseCol.rgb, _ShoreFoamColor.rgb, 0.55);
                    return half4(shoreRgb, baseCol.a);
                }

                // Depth-graded pixel-stepped horizontal sine ripple (Kingdom Two Crowns water breakup)
                float rowBand = floor(px.y * 0.5);
                float wave1 = sin(rowBand * 0.85 + t * _RippleSpeed + sin(px.x * 0.04 + t * 0.7) * 1.4);
                float wave2 = sin(rowBand * 1.9 - t * (_RippleSpeed * 1.35) + px.x * 0.07);
                float ripplePx = (wave1 * 0.65 + wave2 * 0.35) * lerp(0.5, _RippleAmplitudePx, depthNorm);

                // Global _WaterShockwaves[8] concentric impact ripples (cannons, plunge-slams, fervor skills)
                float worldX = _CamWorldMinX + snapUV.x * _CamWorldWidth;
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
                    float currentR = age * (maxR * 0.72);
                    float dx = worldX - sw.x;
                    // Elliptical perspective foreshortening across flat water surface
                    float dy = worldDepth * 2.4;
                    float dist = sqrt(dx * dx + dy * dy);
                    float ringDelta = dist - currentR;
                    float ringWidth = 0.55 + age * 0.45;
                    float envelope = exp(-(ringDelta * ringDelta) / max(0.06, ringWidth * ringWidth));
                    float rippleWave = sin(ringDelta * 9.5 - age * 8.0) * envelope * life * strength;

                    shockOffsetPx += rippleWave * _ShockwaveDistortPx;
                    shockFoam = max(shockFoam, saturate(envelope * life * strength * step(0.15, cos(ringDelta * 9.5 - age * 8.0))));
                }

                // Snap horizontal distortion strictly to virtual pixel increments (Zero Mixels)
                float totalOffsetPx = floor(ripplePx + shockOffsetPx + 0.5);
                float reflX = clamp(snapUV.x + totalOffsetPx / res.x, 0.5 / res.x, 1.0 - 0.5 / res.x);
                float reflY = clamp(_WaterLineUV + depthUV * _ReflectionScale, 0.5 / res.y, 1.0 - 0.5 / res.y);
                float2 reflUV = (floor(float2(reflX, reflY) * res) + 0.5) / res;

                half3 reflCol = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_PointClamp, reflUV).rgb;

                // Firelight & slash vertical pixel shimmer streaks
                float shimmerJitter = floor(sin(px.y * 0.65 + t * 6.5) * 1.6 + 0.5) / res.x;
                float2 fireUV1 = float2(clamp(reflUV.x + shimmerJitter, 0.0, 1.0), clamp(reflUV.y + 4.0 / res.y, 0.0, 1.0));
                float2 fireUV2 = float2(clamp(reflUV.x - shimmerJitter, 0.0, 1.0), clamp(reflUV.y + 9.0 / res.y, 0.0, 1.0));
                half3 fireSample = max(SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_PointClamp, fireUV1).rgb,
                                       SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_PointClamp, fireUV2).rgb);
                half fireLuma = dot(fireSample, half3(0.299h, 0.587h, 0.114h));
                half warmMask = saturate((fireSample.r - fireSample.b) * 1.4h + (fireLuma - 0.62h) * 2.5h);
                float shimmerMask = step(0.35, frac(Hash21(float2(floor(px.x * 0.5), floor(px.y + t * 5.0)))));
                half3 fireStreak = fireSample * warmMask * shimmerMask * _FireShimmerStrength * (1.0 - depthNorm * 0.55);

                // Dark water absorption & twilight depth tint
                half3 waterTint = lerp(_WaterShallowColor.rgb, _WaterDeepColor.rgb, pow(depthNorm, 0.8));
                float reflFade = _ReflectionStrength * lerp(0.92, 0.38, depthNorm);
                half3 waterRgb = lerp(waterTint, reflCol * lerp(half3(0.86h, 0.80h, 0.92h), waterTint * 2.1h, depthNorm), reflFade);
                waterRgb += fireStreak;

                // True alpha composite for WaterBand sprites (ships & wakes) drawn below waterline
                // (camera background clears with alpha=0 so empty water shows 100% reflection; dark hull pixels have alpha=1)
                waterRgb = lerp(waterRgb, baseCol.rgb, saturate(baseCol.a));

                // Delicate Kingdom 1px-tall horizontal wave sparkles (2-3px wide crisp pixel flecks)
                float sparkleCellX = floor((px.x + floor(t * 7.0 * (0.35 + depthNorm))) * 0.35);
                float sparkleCellY = px.y;
                float sparkleHash = Hash21(float2(sparkleCellX, sparkleCellY));
                float sparkleLine = step(0.986, sparkleHash) * step(0.42, sin(t * 3.4 + sparkleHash * 40.0) * 0.5 + 0.5);
                waterRgb = lerp(waterRgb, _SparkleColor.rgb, sparkleLine * 0.56 * (1.0 - depthNorm * 0.35));

                // Pixel circular raindrop ripple rings
                if (_RainIntensity > 0.01)
                {
                    float2 rainGrid = float2(28.0, 11.0);
                    float2 cell = floor(px / rainGrid);
                    float2 local = (px - cell * rainGrid) / rainGrid - 0.5;
                    float seed = Hash21(cell);
                    float phase = frac(t * (0.55 + seed * 0.35) + seed * 7.13);
                    float active = step(1.0 - _RainIntensity * 0.55, seed);
                    float ellipDist = length(float2(local.x, local.y * 2.2));
                    float ring = smoothstep(0.06, 0.0, abs(ellipDist - phase * 0.42)) * (1.0 - phase) * active;
                    waterRgb = lerp(waterRgb, _ShoreFoamColor.rgb, saturate(ring * 0.55));
                }

                // Refined concentric shockwave crest foam highlight (kept subordinate to hero silhouette)
                waterRgb = lerp(waterRgb, _SparkleColor.rgb, saturate(shockFoam * 0.48));

                return half4(waterRgb, 1.0h);
            }
            ENDHLSL
        }
    }
}
