Shader "EpochOfWar/2D/KingdomMirrorWater"
{
    Properties
    {
        _WaterShallowColor("Water Shallow Tint", Color) = (0.17, 0.12, 0.15, 1)
        _WaterDeepColor("Water Deep Tint", Color) = (0.095, 0.075, 0.105, 1)
        _ShoreFoamColor("Shoreline Glint Color", Color) = (0.43, 0.36, 0.40, 1)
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

                // Anchor the water grid to the world and measure rows down from the bank.
                float worldX = _CamWorldMinX + snapUV.x * _CamWorldWidth;
                float2 waterPx = floor(float2(worldX * res.x / max(_CamWorldWidth, 0.001), depthPx));

                // Depth-graded pixel-stepped horizontal sine ripple (Kingdom Two Crowns water breakup)
                float rowBand = floor(waterPx.y * 0.5);
                float wave1 = sin(rowBand * 0.85 + t * _RippleSpeed + sin(waterPx.x * 0.04 + t * 0.7) * 1.4);
                float wave2 = sin(rowBand * 1.9 - t * (_RippleSpeed * 1.35) + waterPx.x * 0.07);
                float amplitude = lerp(0.18, _RippleAmplitudePx, smoothstep(0.0, 0.14, depthNorm));
                float ripplePx = (wave1 * 0.65 + wave2 * 0.35) * amplitude;

                // Global _WaterShockwaves[8] concentric impact ripples (cannons, plunge-slams, fervor skills)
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
                    // Elliptical perspective foreshortening across flat water surface + subtle organic pixel wave breakup
                    float dy = worldDepth * 2.4;
                    float wavePerturb = sin(worldX * 2.2 + t * 2.6) * 0.16 + sin(worldDepth * 5.0 - t * 3.1) * 0.10;
                    float dist = sqrt(dx * dx + dy * dy) + wavePerturb;
                    float ringDelta = dist - currentR;
                    float ringWidth = 0.60 + age * 0.50;
                    float envelope = exp(-(ringDelta * ringDelta) / max(0.08, ringWidth * ringWidth));
                    float rippleWave = sin(ringDelta * 8.5 - age * 7.5) * envelope * life * strength;

                    shockOffsetPx += rippleWave * _ShockwaveDistortPx;
                    float organicBreakup = step(0.28, Hash21(float2(floor(waterPx.x * 0.35), floor(rowBand + t * 2.0))));
                    shockFoam = max(shockFoam, saturate(envelope * life * strength * step(0.30, cos(ringDelta * 8.5 - age * 7.5)) * organicBreakup));
                }

                // Snap horizontal distortion strictly to virtual pixel increments (Zero Mixels)
                float totalOffsetPx = floor(ripplePx + shockOffsetPx + 0.5);
                float reflX = clamp(snapUV.x + totalOffsetPx / res.x, 0.5 / res.x, 1.0 - 0.5 / res.x);
                float reflY = clamp(_WaterLineUV + depthUV * _ReflectionScale, 0.5 / res.y, 1.0 - 0.5 / res.y);
                float2 reflUV = (floor(float2(reflX, reflY) * res) + 0.5) / res;

                half3 reflCol = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_PointClamp, reflUV).rgb;

                // Soft Kingdom firelight & slash vertical pixel shimmer streaks (restrained so dark water stays velvety)
                float shimmerJitter = floor(sin(waterPx.y * 0.65 + t * 6.0) * 1.4 + 0.5) / res.x;
                float2 fireUV1 = float2(clamp(reflUV.x + shimmerJitter, 0.0, 1.0), clamp(reflUV.y + 4.0 / res.y, 0.0, 1.0));
                float2 fireUV2 = float2(clamp(reflUV.x - shimmerJitter, 0.0, 1.0), clamp(reflUV.y + 8.0 / res.y, 0.0, 1.0));
                half3 fireSample = max(SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_PointClamp, fireUV1).rgb,
                                       SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_PointClamp, fireUV2).rgb);
                half fireLuma = dot(fireSample, half3(0.299h, 0.587h, 0.114h));
                half warmMask = saturate((fireSample.r - fireSample.b) * 1.25h + (fireLuma - 0.68h) * 2.2h);
                float shimmerMask = step(0.45, Hash21(float2(floor(waterPx.x * 0.5), floor(waterPx.y + t * 4.5))));
                half3 fireStreak = fireSample * warmMask * shimmerMask * (_FireShimmerStrength * 0.72) * (1.0 - depthNorm * 0.60);

                // Dark velvety Kingdom water absorption & twilight depth tint
                half3 waterTint = lerp(_WaterShallowColor.rgb, _WaterDeepColor.rgb, pow(depthNorm, 0.78));
                float reflFade = _ReflectionStrength * lerp(0.88, 0.34, depthNorm);
                half3 waterRgb = lerp(waterTint, reflCol * lerp(half3(0.82h, 0.76h, 0.88h), waterTint * 1.95h, depthNorm), reflFade);
                waterRgb += fireStreak;

                // Ultra-sparse, delicate Kingdom horizontal water glints (~85% fewer dots than before, composited UNDER ships!)
                float sparkleCellX = floor((waterPx.x + floor(t * 5.0 * (0.35 + depthNorm))) * 0.25);
                float sparkleHash = Hash21(float2(sparkleCellX, rowBand));
                float sparkleLine = step(0.9978, sparkleHash) * step(0.55, sin(t * 2.6 + sparkleHash * 40.0) * 0.5 + 0.5);
                waterRgb = lerp(waterRgb, _SparkleColor.rgb, sparkleLine * 0.26 * (1.0 - depthNorm * 0.45));

                // Subtle organic pixel raindrop ripple rings (also strictly UNDER ships!)
                if (_RainIntensity > 0.01)
                {
                    float2 rainGrid = float2(36.0, 14.0);
                    float2 cell = floor(waterPx / rainGrid);
                    float2 local = (waterPx - cell * rainGrid) / rainGrid - 0.5;
                    float seed = Hash21(cell);
                    float phase = frac(t * (0.48 + seed * 0.30) + seed * 7.13);
                    float active = step(1.0 - _RainIntensity * 0.30, seed);
                    float ellipDist = length(float2(local.x, local.y * 2.2));
                    float ring = smoothstep(0.05, 0.0, abs(ellipDist - phase * 0.40)) * (1.0 - phase) * active;
                    waterRgb = lerp(waterRgb, _ShoreFoamColor.rgb, saturate(ring * 0.32));
                }

                // Organic broken shockwave foam highlight (underneath ships, never speckling hulls!)
                waterRgb = lerp(waterRgb, _ShoreFoamColor.rgb, saturate(shockFoam * 0.30));

                // Soft contact shadow below the wet stones, fading over seven virtual pixels.
                waterRgb *= lerp(0.52, 1.0, smoothstep(0.0, 7.0, depthPx));

                if (waterPx.y <= 3.0)
                {
                    // One 2-4 px dash per 12 px cell, with at least one empty column between dashes.
                    float cellX = floor(waterPx.x / 12.0);
                    float seed = Hash21(float2(cellX, 7.0));
                    float phase = t * 1.35 + seed * 6.283185;
                    float startX = floor(Hash21(float2(cellX, 23.0)) * 8.0);
                    float dashX = waterPx.x - cellX * 12.0 - startX;
                    // Favor depth row 3 so the scalloped lip leaves ~25% visible.
                    float dashWidth = 3.0 + floor(0.95 + sin(phase));
                    float lapRow = 2.0 + step(-0.65, cos(phase));
                    float dash = step(0.0, dashX) * (1.0 - step(dashWidth, dashX));
                    float lap = dash * (1.0 - step(0.5, abs(waterPx.y - lapRow)));
                    half3 glint = lerp(_ShoreFoamColor.rgb, _SparkleColor.rgb, 0.12 * seed);
                    waterRgb = lerp(waterRgb, glint, lap * (0.12 + 0.10 * seed));
                }

                // Opaque bank, hull, rigging and crew always cover every water effect.
                waterRgb = lerp(waterRgb, baseCol.rgb, saturate(baseCol.a));

                return half4(waterRgb, 1.0h);
            }
            ENDHLSL
        }
    }
}
