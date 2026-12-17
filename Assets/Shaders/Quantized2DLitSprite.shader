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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"

            #pragma vertex CombinedShapeLightVertex
            #pragma fragment CombinedShapeLightFragment

			// GPU Instancing
            #pragma multi_compile_instancing
            #pragma multi_compile USE_SHAPE_LIGHT_TYPE_0 __
            #pragma multi_compile USE_SHAPE_LIGHT_TYPE_1 __
            #pragma multi_compile USE_SHAPE_LIGHT_TYPE_2 __
            #pragma multi_compile USE_SHAPE_LIGHT_TYPE_3 __
            #pragma multi_compile _ DEBUG_DISPLAY

            struct Attributes
            {
                float3 positionOS   : POSITION;
                float4 color        : COLOR;
                float2  uv          : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4  positionCS  : SV_POSITION;
                half4   color       : COLOR;
                float2  uv          : TEXCOORD0;
                half2   lightingUV  : TEXCOORD1;
                #if defined(DEBUG_DISPLAY)
                float3  positionWS  : TEXCOORD2;
                #endif
                UNITY_VERTEX_OUTPUT_STEREO
            };

            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/LightingUtility.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            TEXTURE2D(_NormalMap); SAMPLER(sampler_NormalMap);
            TEXTURE2D(_MaskTex);
            SAMPLER(sampler_MaskTex);
            half4 _MainTex_ST;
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


            half4 _RendererColor;

            #if USE_SHAPE_LIGHT_TYPE_0
            SHAPE_LIGHT(0)
            #endif

            #if USE_SHAPE_LIGHT_TYPE_1
            SHAPE_LIGHT(1)
            #endif

            #if USE_SHAPE_LIGHT_TYPE_2
            SHAPE_LIGHT(2)
            #endif

            #if USE_SHAPE_LIGHT_TYPE_3
            SHAPE_LIGHT(3)
            #endif

            Varyings CombinedShapeLightVertex(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

#ifdef UNITY_INSTANCING_ENABLED
                v.positionOS = UnityFlipSprite(v.positionOS, unity_SpriteFlip);
#endif
                v.positionOS.x += ComputePixelWindOffset(v.positionOS, v.uv);
                o.positionCS = TransformObjectToHClip(v.positionOS);
                #if defined(DEBUG_DISPLAY)
                o.positionWS = TransformObjectToWorld(v.positionOS);
                #endif
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.lightingUV = half2(ComputeScreenPos(o.positionCS / o.positionCS.w).xy);

                o.color = v.color * _Color * _RendererColor;
#ifdef UNITY_INSTANCING_ENABLED
                o.color *= unity_SpriteColor;
#endif
                return o;
            }

            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/CombinedShapeLightShared.hlsl"

            half4 CombinedShapeLightFragment(Varyings i) : SV_Target
            {
                const half4 mainTex = i.color * SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv);
                if (mainTex.a <= 0.001h)
                    discard;

                const half4 mask = SAMPLE_TEXTURE2D(_MaskTex, sampler_MaskTex, i.uv);
                const half3 normalTS = UnpackNormal(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, i.uv));

                SurfaceData2D surfaceData;
                InputData2D inputData;
                InitializeSurfaceData(half3(1.0h, 1.0h, 1.0h), mainTex.a, mask, surfaceData);
                InitializeInputData(i.uv, i.lightingUV, inputData);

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
            Tags { "LightMode" = "NormalsRendering"}

            HLSLPROGRAM
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"

            #pragma vertex NormalsRenderingVertex
            #pragma fragment NormalsRenderingFragment

            // GPU Instancing
            #pragma multi_compile_instancing

            struct Attributes
            {
                float3 positionOS   : POSITION;
                float4 color        : COLOR;
                float2 uv           : TEXCOORD0;
                float4 tangent      : TANGENT;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4  positionCS      : SV_POSITION;
                half4   color           : COLOR;
                float2  uv              : TEXCOORD0;
                half3   normalWS        : TEXCOORD1;
                half3   tangentWS       : TEXCOORD2;
                half3   bitangentWS     : TEXCOORD3;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            TEXTURE2D(_NormalMap);
            SAMPLER(sampler_NormalMap);
            half4 _NormalMap_ST;  // Is this the right way to do this?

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

            Varyings NormalsRenderingVertex(Attributes attributes)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(attributes);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

#ifdef UNITY_INSTANCING_ENABLED
                attributes.positionOS = UnityFlipSprite(attributes.positionOS, unity_SpriteFlip);
#endif
                attributes.positionOS.x += ComputePixelWindOffset(attributes.positionOS, attributes.uv);
                o.positionCS = TransformObjectToHClip(attributes.positionOS);
                o.uv = TRANSFORM_TEX(attributes.uv, _NormalMap);
                o.color = attributes.color;
                o.normalWS = -GetViewForwardDir();
                o.tangentWS = TransformObjectToWorldDir(attributes.tangent.xyz);
                o.bitangentWS = cross(o.normalWS, o.tangentWS) * attributes.tangent.w;
#ifdef UNITY_INSTANCING_ENABLED
                o.color *= unity_SpriteColor;
#endif
                return o;
            }

            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/NormalsRenderingShared.hlsl"

            half4 NormalsRenderingFragment(Varyings i) : SV_Target
            {
                const half4 mainTex = i.color * SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv);
                const half3 normalTS = UnpackNormal(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, i.uv));

                return NormalsRenderingShared(mainTex, normalTS, i.tangentWS.xyz, i.bitangentWS.xyz, i.normalWS.xyz);
            }
            ENDHLSL
        }

        Pass
        {
            Tags { "LightMode" = "UniversalForward" "Queue"="Transparent" "RenderType"="Transparent"}

            HLSLPROGRAM
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"

            #pragma vertex UnlitVertex
            #pragma fragment UnlitFragment

            // GPU Instancing
            #pragma multi_compile_instancing

            struct Attributes
            {
                float3 positionOS   : POSITION;
                float4 color        : COLOR;
                float2 uv           : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4  positionCS      : SV_POSITION;
                float4  color           : COLOR;
                float2  uv              : TEXCOORD0;
                #if defined(DEBUG_DISPLAY)
                float3  positionWS  : TEXCOORD2;
                #endif
                UNITY_VERTEX_OUTPUT_STEREO
            };

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            float4 _MainTex_ST;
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


            half4 _RendererColor;

            Varyings UnlitVertex(Attributes attributes)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(attributes);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

#ifdef UNITY_INSTANCING_ENABLED
                attributes.positionOS = UnityFlipSprite(attributes.positionOS, unity_SpriteFlip);
#endif
                attributes.positionOS.x += ComputePixelWindOffset(attributes.positionOS, attributes.uv);
                o.positionCS = TransformObjectToHClip(attributes.positionOS);
                #if defined(DEBUG_DISPLAY)
                o.positionWS = TransformObjectToWorld(attributes.positionOS);
                #endif
                o.uv = TRANSFORM_TEX(attributes.uv, _MainTex);
                o.color = attributes.color * _Color * _RendererColor;
#ifdef UNITY_INSTANCING_ENABLED
                o.color *= unity_SpriteColor;
#endif
                return o;
            }

            float4 UnlitFragment(Varyings i) : SV_Target
            {
                float4 mainTex = i.color * SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv);

                #if defined(DEBUG_DISPLAY)
                SurfaceData2D surfaceData;
                InputData2D inputData;
                half4 debugColor = 0;

                InitializeSurfaceData(mainTex.rgb, mainTex.a, surfaceData);
                InitializeInputData(i.uv, inputData);
                SETUP_DEBUG_DATA_2D(inputData, i.positionWS);

                if(CanDebugOverrideOutputColor(surfaceData, inputData, debugColor))
                {
                    return debugColor;
                }
                #endif

                return mainTex;
            }
            ENDHLSL
        }
    }

    Fallback "Sprites/Default"
}
