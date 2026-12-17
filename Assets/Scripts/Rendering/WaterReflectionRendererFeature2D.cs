using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace EpochOfWar.Rendering
{
    /// <summary>
    /// URP 2D URP 14 Renderer Feature rendering the Kingdom Two Crowns-inspired
    /// pixel-grid-snapped mirror water reflection band with _WaterShockwaves[8] coupling.
    /// Runs at RenderPassEvent.BeforeRenderingPostProcessing so all 2D sprites, lights,
    /// braziers, and fiery weapon slashes are reflected in real time on the 640x360 virtual RT.
    /// </summary>
    public sealed class WaterReflectionRendererFeature2D : ScriptableRendererFeature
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

            m_Pass?.Release();
            m_Pass = new WaterReflectionRenderPass2D("EpochOfWar_KingdomMirrorWater")
            {
                renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing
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
            m_Pass?.Release();
            CoreUtils.Destroy(m_RuntimeMaterial);
            m_RuntimeMaterial = null;
        }

        private sealed class WaterReflectionRenderPass2D : ScriptableRenderPass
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

            private RTHandle copy;

            public void Release() => copy?.Release();

            public override void Execute(ScriptableRenderContext context, ref RenderingData renderingData)
            {
                if (m_Material == null) return;
                var cameraData = renderingData.cameraData;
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

                var desc = cameraData.cameraTargetDescriptor;
                desc.depthBufferBits = 0;
                desc.msaaSamples = 1;
                RenderingUtils.ReAllocateIfNeeded(ref copy, desc, FilterMode.Point, TextureWrapMode.Clamp, name: "_EpochWaterSourceCopy");
                var color = cameraData.renderer.cameraColorTargetHandle;
                var cmd = CommandBufferPool.Get("EpochOfWar Mirror Water");
                try
                {
                    Blitter.BlitCameraTexture(cmd, color, copy);
                    var mpb = m_PropertyBlock;
                    mpb.Clear();
                    mpb.SetTexture(s_BlitTextureId, copy.rt);
                    mpb.SetVector(s_BlitScaleBiasId, new Vector4(1f, 1f, 0f, 0f));
                    mpb.SetFloat(s_WaterLineUVId, waterLineUV);
                    mpb.SetFloat(s_CamWorldMinXId, bottomLeft.x);
                    mpb.SetFloat(s_CamWorldWidthId, camWorldWidth);
                    mpb.SetFloat(s_CamWorldHeightId, camWorldHeight);
                    mpb.SetVector(s_VirtualResId, m_VirtualResolution);
                    mpb.SetFloat(s_WaterLineWorldYId, waterWorldY);
                    CoreUtils.SetRenderTarget(cmd, color);
                    cmd.DrawProcedural(Matrix4x4.identity, m_Material, 0, MeshTopology.Triangles, 3, 1, mpb);
                    context.ExecuteCommandBuffer(cmd);
                }
                finally { CommandBufferPool.Release(cmd); }
            }
        }
    }
}
