Shader "EpochOfWar/2D/QuantizedLitSprite"
{
    Properties
    {
        _MainTex("Diffuse", 2D) = "white" {}
        _MaskTex("Mask", 2D) = "white" {}
        _NormalMap("Normal Map", 2D) = "bump" {}
        _LightSteps("Quantize Light Steps", Range(2, 8)) = 4
        _AmbientFloor("Twilight Shadow Floor", Range(0.05, 0.5)) = 0.22
        _RimStrength("Normal Rim Highlight", Range(0, 1)) = 0.28
        _HitFlash("Hit Flash Amount", Range(0, 1)) = 0
        _HitFlashColor("Hit Flash Color", Color) = (1, 0.92, 0.85, 1)
        _WindSway("Wind Sway Amplitude (px)", Range(0, 6)) = 0
        _WindSpeed("Wind Sway Speed", Range(0, 12)) = 4.5
        _WindAnchorTop("Anchor Top (1=Banner, 0=Tree)", Range(0, 1)) = 1
        [MaterialToggle] _ZWrite("ZWrite", Float) = 0

        [HideInInspector] _Color("Tint", Color) = (1,1,1,1)
        [HideInInspector] _RendererColor("RendererColor", Color) = (1,1,1,1)
        [HideInInspector] _AlphaTex("External Alpha", 2D) = "white" {}
        [HideInInspector] _EnableExternalAlpha("Enable External Alpha", Float) = 0
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
        Cull Off
        ZWrite [_ZWrite]

        Pass
        {
            Tags { "LightMode" = "Universal2D" }

            HLSLPROGRAM
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"

            #pragma vertex LitVertex
            #pragma fragment LitFragment

            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/ShapeLightShared.hlsl"

            #pragma multi_compile_instancing
            #pragma multi_compile _ DEBUG_DISPLAY
            #pragma multi_compile _ SKINNED_SPRITE

            struct Attributes
            {
                COMMON_2D_INPUTS
                half4 color : COLOR;
                UNITY_SKINNED_VERTEX_INPUTS
            };

            struct Varyings
            {
                COMMON_2D_LIT_OUTPUTS
                half4 color : COLOR;
            };

            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Lit2DCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half4 _HitFlashColor;
                half _LightSteps;
                half _AmbientFloor;
                half _RimStrength;
                half _HitFlash;
                half _WindSway;
                half _WindSpeed;
                half _WindAnchorTop;
            CBUFFER_END

            float _GlobalWindGust;
            float _GlobalWindWaveX;

            float ComputePixelWindOffset(float3 posOS, float2 uv)
            {
                if (_WindSway <= 0.001) return 0.0;
                float worldX = unity_ObjectToWorld._m03 + posOS.x;
                // Intermittent coastal wind gust rolling across the battlefield + gentle ambient breeze
                float spatialGust = saturate(1.0 - abs(worldX - _GlobalWindWaveX) * 0.045);
                float gustStrength = 0.18 + _GlobalWindGust * (0.45 + 0.55 * spatialGust);
                float weight = (_WindAnchorTop > 0.5) ? (1.0 - uv.y) : (uv.y * uv.y);
                float wave = sin(_Time.y * _WindSpeed + worldX * 0.42 + uv.y * 4.2) * 0.65
                           + sin(_Time.y * (_WindSpeed * 1.85) + worldX * 0.85) * 0.35;
                float swayPx = (wave + gustStrength * 0.55) * _WindSway * gustStrength * weight;
                return floor(swayPx + 0.5) / 16.0;
            }

            Varyings LitVertex(Attributes input)
            {
                UNITY_SKINNED_VERTEX_COMPUTE(input);
                SetUpSpriteInstanceProperties();
                input.positionOS = UnityFlipSprite(input.positionOS, unity_SpriteProps.xy);
                input.positionOS.x += ComputePixelWindOffset(input.positionOS, input.uv);

                Varyings o = CommonLitVertex(input);
                o.color = input.color * _Color * unity_SpriteColor;
                return o;
            }

            half4 LitFragment(Varyings input) : SV_Target
            {
                const half4 mainTex = input.color * SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);
                if (mainTex.a <= 0.001h)
                    discard;

                const half4 mask = SAMPLE_TEXTURE2D(_MaskTex, sampler_MaskTex, input.uv);
                const half3 normalTS = UnpackNormal(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, input.uv));

                SurfaceData2D surfaceData;
                InputData2D inputData;
                InitializeSurfaceData(half3(1.0h, 1.0h, 1.0h), mainTex.a, mask, normalTS, surfaceData);
                InitializeInputData(input.uv, input.lightingUV, inputData);

                // Sample combined 2D URP light field on white albedo so we can quantize illumination cleanly.
                half4 rawLight = CombinedShapeLightShared(surfaceData, inputData);
                half luma = dot(rawLight.rgb, half3(0.299h, 0.587h, 0.114h));
                half steps = max(2.0h, floor(_LightSteps + 0.5h));
                half clampedLuma = max(_AmbientFloor, luma);
                half quantLuma = (floor(clampedLuma * steps + 0.35h) / steps);
                quantLuma = max(_AmbientFloor, quantLuma);

                // Preserve light hue (warm firelight vs cool moonlight) while stepping intensity into crisp bands.
                half3 lightHue = (luma > 0.001h) ? (rawLight.rgb / luma) : half3(0.85h, 0.82h, 0.95h);
                half3 quantLight = lightHue * quantLuma;

                // Subtle directional rim highlight from baked _NormalMap for dark-fantasy armor readability.
                half rimDot = saturate(dot(normalize(normalTS), normalize(half3(0.35h, 0.78h, 0.52h))));
                half rimBand = step(0.74h, rimDot) * _RimStrength * saturate(luma * 1.15h);

                half3 litRgb = mainTex.rgb * (quantLight + rimBand * lightHue);
                litRgb = lerp(litRgb, _HitFlashColor.rgb, saturate(_HitFlash));
                return half4(max(0.0h, litRgb), mainTex.a);
            }
            ENDHLSL
        }

        Pass
        {
            Tags { "LightMode" = "NormalsRendering" }

            HLSLPROGRAM
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"

            #pragma vertex NormalsRenderingVertex
            #pragma fragment NormalsRenderingFragment

            #pragma multi_compile_instancing
            #pragma multi_compile _ SKINNED_SPRITE

            struct Attributes
            {
                COMMON_2D_NORMALS_INPUTS
                float4 color : COLOR;
                UNITY_SKINNED_VERTEX_INPUTS
            };

            struct Varyings
            {
                COMMON_2D_NORMALS_OUTPUTS
                half4 color : COLOR;
            };

            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Normals2DCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half4 _HitFlashColor;
                half _LightSteps;
                half _AmbientFloor;
                half _RimStrength;
                half _HitFlash;
                half _WindSway;
                half _WindSpeed;
                half _WindAnchorTop;
            CBUFFER_END

            float _GlobalWindGust;
            float _GlobalWindWaveX;

            Varyings NormalsRenderingVertex(Attributes input)
            {
                UNITY_SKINNED_VERTEX_COMPUTE(input);
                SetUpSpriteInstanceProperties();
                input.positionOS = UnityFlipSprite(input.positionOS, unity_SpriteProps.xy);

                if (_WindSway > 0.001)
                {
                    float worldX = unity_ObjectToWorld._m03 + input.positionOS.x;
                    float spatialGust = saturate(1.0 - abs(worldX - _GlobalWindWaveX) * 0.045);
                    float gustStrength = 0.18 + _GlobalWindGust * (0.45 + 0.55 * spatialGust);
                    float weight = (_WindAnchorTop > 0.5) ? (1.0 - input.uv.y) : (input.uv.y * input.uv.y);
                    float wave = sin(_Time.y * _WindSpeed + worldX * 0.42 + input.uv.y * 4.2) * 0.65
                               + sin(_Time.y * (_WindSpeed * 1.85) + worldX * 0.85) * 0.35;
                    input.positionOS.x += floor((wave + gustStrength * 0.55) * _WindSway * gustStrength * weight + 0.5) / 16.0;
                }

                Varyings o = CommonNormalsVertex(input);
                o.color = input.color * _Color * unity_SpriteColor;
                return o;
            }

            half4 NormalsRenderingFragment(Varyings input) : SV_Target
            {
                SetUpSpriteInstanceProperties();
                return CommonNormalsFragment(input, input.color);
            }
            ENDHLSL
        }

        Pass
        {
            Tags { "LightMode" = "UniversalForward" "Queue" = "Transparent" "RenderType" = "Transparent" }

            HLSLPROGRAM
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"

            #pragma vertex UnlitVertex
            #pragma fragment UnlitFragment

            struct Attributes
            {
                COMMON_2D_INPUTS
                half4 color : COLOR;
                UNITY_SKINNED_VERTEX_INPUTS
            };

            struct Varyings
            {
                COMMON_2D_OUTPUTS
                half4 color : COLOR;
            };

            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/2DCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half4 _HitFlashColor;
                half _LightSteps;
                half _AmbientFloor;
                half _RimStrength;
                half _HitFlash;
                half _WindSway;
                half _WindSpeed;
                half _WindAnchorTop;
            CBUFFER_END

            float _GlobalWindGust;
            float _GlobalWindWaveX;

            Varyings UnlitVertex(Attributes input)
            {
                UNITY_SKINNED_VERTEX_COMPUTE(input);
                SetUpSpriteInstanceProperties();
                input.positionOS = UnityFlipSprite(input.positionOS, unity_SpriteProps.xy);

                if (_WindSway > 0.001)
                {
                    float worldX = unity_ObjectToWorld._m03 + input.positionOS.x;
                    float spatialGust = saturate(1.0 - abs(worldX - _GlobalWindWaveX) * 0.045);
                    float gustStrength = 0.18 + _GlobalWindGust * (0.45 + 0.55 * spatialGust);
                    float weight = (_WindAnchorTop > 0.5) ? (1.0 - input.uv.y) : (input.uv.y * input.uv.y);
                    float wave = sin(_Time.y * _WindSpeed + worldX * 0.42 + input.uv.y * 4.2) * 0.65
                               + sin(_Time.y * (_WindSpeed * 1.85) + worldX * 0.85) * 0.35;
                    input.positionOS.x += floor((wave + gustStrength * 0.55) * _WindSway * gustStrength * weight + 0.5) / 16.0;
                }

                Varyings o = CommonUnlitVertex(input);
                o.color = input.color * _Color * unity_SpriteColor;
                return o;
            }

            half4 UnlitFragment(Varyings input) : SV_Target
            {
                half4 col = CommonUnlitFragment(input, input.color);
                col.rgb = lerp(col.rgb, _HitFlashColor.rgb, saturate(_HitFlash));
                return col;
            }
            ENDHLSL
        }
    }
}
