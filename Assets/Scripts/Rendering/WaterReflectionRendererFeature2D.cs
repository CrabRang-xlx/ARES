using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

namespace EpochOfWar.Rendering
{
    /// <summary>
    /// URP 2D Render Graph Renderer Feature rendering the Kingdom Two Crowns-inspired
    /// pixel-grid-snapped mirror water reflection band with _WaterShockwaves[8] coupling.
    /// Runs at RenderPassEvent2D.BeforeRenderingPostProcessing so all 2D sprites, lights,
    /// braziers, and fiery weapon slashes are reflected in real time on the 640x360 virtual RT.
    /// </summary>
    [SupportedOnRenderer(typeof(Renderer2DData))]
    public sealed class WaterReflectionRendererFeature2D : ScriptableRendererFeature2D
    {
        [System.Serializable]
        public sealed class Settings
        {
            public Shader waterShader;
            public Material overrideMaterial;
            public Vector2Int virtualResolution = new Vector2Int(640, 360);
            public float fallbackWaterLineWorldY = -1.5f;
            public bool renderInSceneView = true;
        }

        public Settings settings = new Settings();

        private Material m_RuntimeMaterial;
        private WaterReflectionRenderPass2D m_Pass;

        public override void Create()
        {
            injectionPoint2D = RenderPassEvent2D.BeforeRenderingPostProcessing;

            if (m_RuntimeMaterial != null)
            {
                CoreUtils.Destroy(m_RuntimeMaterial);
                m_RuntimeMaterial = null;
            }

            if (settings.overrideMaterial == null)
            {
                Shader shader = settings.waterShader != null
                    ? settings.waterShader
                    : Shader.Find("EpochOfWar/2D/KingdomMirrorWater");

                if (shader != null)
                {
                    m_RuntimeMaterial = CoreUtils.CreateEngineMaterial(shader);
                }
            }

            m_Pass = new WaterReflectionRenderPass2D("EpochOfWar_KingdomMirrorWater")
            {
                renderPassEvent2D = RenderPassEvent2D.BeforeRenderingPostProcessing
            };
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            Material mat = settings.overrideMaterial != null ? settings.overrideMaterial : m_RuntimeMaterial;
            if (mat == null || m_Pass == null)
                return;

            var camType = renderingData.cameraData.cameraType;
            if (camType == CameraType.Preview || camType == CameraType.Reflection)
                return;

            if (camType == CameraType.SceneView && !settings.renderInSceneView)
                return;

            m_Pass.Setup(mat, settings.virtualResolution, settings.fallbackWaterLineWorldY);
            renderer.EnqueuePass(m_Pass);
        }

        protected override void Dispose(bool disposing)
        {
            CoreUtils.Destroy(m_RuntimeMaterial);
            m_RuntimeMaterial = null;
        }

        private sealed class WaterReflectionRenderPass2D : ScriptableRenderPass2D
        {
            private static readonly int s_BlitTextureId = Shader.PropertyToID("_BlitTexture");
            private static readonly int s_BlitScaleBiasId = Shader.PropertyToID("_BlitScaleBias");
            private static readonly int s_WaterLineUVId = Shader.PropertyToID("_WaterLineUV");
            private static readonly int s_CamWorldMinXId = Shader.PropertyToID("_CamWorldMinX");
            private static readonly int s_CamWorldWidthId = Shader.PropertyToID("_CamWorldWidth");
            private static readonly int s_CamWorldHeightId = Shader.PropertyToID("_CamWorldHeight");
            private static readonly int s_VirtualResId = Shader.PropertyToID("_VirtualRes");
            private static readonly int s_WaterLineWorldYId = Shader.PropertyToID("_WaterLineWorldY");

            private readonly MaterialPropertyBlock m_PropertyBlock = new MaterialPropertyBlock();
            private Material m_Material;
            private Vector2 m_VirtualResolution = new Vector2(640f, 360f);
            private float m_FallbackWaterLineWorldY = -1.5f;

            public WaterReflectionRenderPass2D(string passName)
            {
                profilingSampler = new ProfilingSampler(passName);
            }

            public void Setup(Material material, Vector2Int virtualResolution, float fallbackWaterLineWorldY)
            {
                m_Material = material;
                m_VirtualResolution = new Vector2(
                    Mathf.Max(160, virtualResolution.x),
                    Mathf.Max(90, virtualResolution.y));
                m_FallbackWaterLineWorldY = fallbackWaterLineWorldY;
                ConfigureInput(ScriptableRenderPassInput.Color);
            }

            private sealed class PassData
            {
                public TextureHandle sourceCopy;
                public Material material;
                public MaterialPropertyBlock propertyBlock;
                public float waterLineUV;
                public float camWorldMinX;
                public float camWorldWidth;
                public float camWorldHeight;
                public Vector2 virtualRes;
                public float waterLineWorldY;
            }

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                if (m_Material == null)
                    return;

                UniversalResourceData resourceData = frameData.Get<UniversalResourceData>();
                UniversalCameraData cameraData = frameData.Get<UniversalCameraData>();

                if (resourceData.isActiveTargetBackBuffer)
                    return;

                TextureHandle activeColor = resourceData.activeColorTexture;
                if (!activeColor.IsValid())
                    return;

                Camera cam = cameraData.camera;
                if (cam == null || !cam.orthographic)
                    return;

                // Respect explicit disable switch from BattlefieldStageDirector (e.g. dry Boss arenas like Cannae)
                bool configured = Shader.GetGlobalFloat("_WaterReflectionConfigured") > 0.5f;
                bool enabled = Shader.GetGlobalFloat("_WaterReflectionEnabled") > 0.5f;
                if (configured && !enabled)
                    return;

                float waterWorldY = configured
                    ? Shader.GetGlobalFloat(s_WaterLineWorldYId)
                    : m_FallbackWaterLineWorldY;

                // Match the active projection, including Pixel Perfect Camera cropping.
                Vector3 bottomLeft = cam.ViewportToWorldPoint(new Vector3(0f, 0f, 0f));
                Vector3 topRight = cam.ViewportToWorldPoint(new Vector3(1f, 1f, 0f));
                float camWorldWidth = topRight.x - bottomLeft.x;
                float camWorldHeight = topRight.y - bottomLeft.y;
                if (camWorldWidth <= 0f || camWorldHeight <= 0f)
                    return;

                float waterLineUV = Mathf.Clamp01((waterWorldY - bottomLeft.y) / camWorldHeight);

                if (waterLineUV <= 0.002f)
                    return;

                // Derive temp copy descriptor from activeColor (never construct a bare TextureDesc)
                TextureDesc copyDesc = renderGraph.GetTextureDesc(activeColor);
                copyDesc.name = "_EpochWaterSourceCopy";
                copyDesc.clearBuffer = false;
                copyDesc.depthBufferBits = DepthBits.None;
                copyDesc.msaaSamples = MSAASamples.None;

                TextureHandle sourceCopy = renderGraph.CreateTexture(copyDesc);

                // Pass 1: Copy rendered 2D scene + lights + VFX to sourceCopy
                renderGraph.AddBlitPass(
                    activeColor,
                    sourceCopy,
                    Vector2.one,
                    Vector2.zero,
                    passName: "EpochWater_CopySource");

                // Pass 2: Composite mirror water reflection & _WaterShockwaves[8] back to activeColor
                using (var builder = renderGraph.AddRasterRenderPass<PassData>(
                    "EpochWater_KingdomMirrorReflection", out var passData, profilingSampler))
                {
                    passData.sourceCopy = sourceCopy;
                    passData.material = m_Material;
                    passData.propertyBlock = m_PropertyBlock;
                    passData.waterLineUV = waterLineUV;
                    passData.camWorldMinX = bottomLeft.x;
                    passData.camWorldWidth = camWorldWidth;
                    passData.camWorldHeight = camWorldHeight;
                    passData.virtualRes = m_VirtualResolution;
                    passData.waterLineWorldY = waterWorldY;

                    builder.UseTexture(passData.sourceCopy, AccessFlags.Read);
                    builder.SetRenderAttachment(activeColor, 0, AccessFlags.Write);

                    builder.SetRenderFunc(static (PassData data, RasterGraphContext ctx) =>
                    {
                        MaterialPropertyBlock mpb = data.propertyBlock;
                        mpb.Clear();
                        mpb.SetTexture(s_BlitTextureId, data.sourceCopy);
                        mpb.SetVector(s_BlitScaleBiasId, new Vector4(1f, 1f, 0f, 0f));
                        mpb.SetFloat(s_WaterLineUVId, data.waterLineUV);
                        mpb.SetFloat(s_CamWorldMinXId, data.camWorldMinX);
                        mpb.SetFloat(s_CamWorldWidthId, data.camWorldWidth);
                        mpb.SetFloat(s_CamWorldHeightId, data.camWorldHeight);
                        mpb.SetVector(s_VirtualResId, data.virtualRes);
                        mpb.SetFloat(s_WaterLineWorldYId, data.waterLineWorldY);

                        ctx.cmd.DrawProcedural(
                            Matrix4x4.identity,
                            data.material,
                            0,
                            MeshTopology.Triangles,
                            3,
                            1,
                            mpb);
                    });
                }
            }
        }
    }
}
