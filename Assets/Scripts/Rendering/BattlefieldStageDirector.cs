using System;
using EpochOfWar.Core;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace EpochOfWar.Rendering
{
    /// <summary>
    /// Living Battlefield Stage Director for Era 1 Thermopylae (and extensible to Eras 2-4):
    /// - Drives 7-layer pixel-snapped parallax (BG3/BG2/BG1/FG)
    /// - Flickers braziers & diagonal twilight God Ray shafts
    /// - Schedules distant naval cannon/Greek-fire volleys with muzzle flash, wind-blown smoke,
    ///   delayed pixel-safe camera shake, and _WaterShockwaves[8] mirror water ripples.
    /// </summary>
    [DefaultExecutionOrder(100)]
    [ExecuteAlways]
    public sealed class BattlefieldStageDirector : MonoBehaviour
    {
        [Serializable]
        public sealed class ParallaxLayerBinding
        {
            public string label;
            public Transform layerRoot;
            [Range(0f, 1.5f)] public float parallaxFactorX = 0.25f;
            [Range(0f, 1.0f)] public float parallaxFactorY = 0.08f;
            [HideInInspector] public Vector3 initialPos;
            [HideInInspector] public Vector3 runtimeShiftOffset;
            [HideInInspector] public bool captured;
        }

        [Header("Water & Atmosphere")]
        public float waterLineWorldY = -1.5f;
        public bool waterReflectionEnabled = true;
        public int pixelsPerUnit = 16;

        [Header("Camera & Parallax")]
        public Camera trackedCamera;
        public ParallaxLayerBinding[] parallaxLayers = Array.Empty<ParallaxLayerBinding>();

        [Header("Lighting & God Rays")]
        public Light2D[] flickeringBraziers = Array.Empty<Light2D>();
        public SpriteRenderer[] godRayShafts = Array.Empty<SpriteRenderer>();

        [Header("Naval Salvo Choreography")]
        public BuoyantWarShip[] warShips = Array.Empty<BuoyantWarShip>();
        public float salvoIntervalSec = 5.5f;
        public bool autoFireSalvos = true;
        public Sprite fxPixelSprite;

        [Header("Alesia Catapult Salvos")]
        public bool enableCatapultSalvos = false;
        public Transform[] catapultAnchors;
        public Sprite[] catapultBoulderFrames;
        public Sprite[] catapultFireFrames;
        public float catapultIntervalSec = 7.5f;

        private Vector3 m_InitialCamPos;
        private bool m_CamCaptured;
        private float m_SalvoTimer;
        private int m_SalvoCounter;
        private float m_CatapultTimer;
        private int m_CatapultCounter;
        private SpriteRenderer m_FiringOnager;
        private float m_OnagerFireAge;
        private Vector3 m_OnagerImpactPoint;
        private bool m_OnagerReleasePending;
        private float[] m_BaseBrazierIntensities;

        private const float OnagerFramesPerSecond = 16f;
        private const int OnagerReleaseFrame = 5;

        private void OnEnable()
        {
            if (trackedCamera == null)
            {
                trackedCamera = Camera.main;
            }

            CaptureInitialOffsets();
            WaterShockwaveBus.PushToShaders(waterLineWorldY, waterReflectionEnabled);
        }

        private void Start()
        {
            if (Application.isPlaying)
            {
                WaterShockwaveBus.Reset();
                m_SalvoTimer = Mathf.Max(0.8f, salvoIntervalSec * 0.35f);
            }
        }

        private void OnDisable() => ResetOnager();

        private void CaptureInitialOffsets()
        {
            if (trackedCamera != null)
            {
                m_InitialCamPos = trackedCamera.transform.position;
                m_CamCaptured = true;
            }

            if (parallaxLayers != null)
            {
                for (int i = 0; i < parallaxLayers.Length; i++)
                {
                    if (parallaxLayers[i] != null && parallaxLayers[i].layerRoot != null && !parallaxLayers[i].captured)
                    {
                        parallaxLayers[i].initialPos = parallaxLayers[i].layerRoot.position;
                        parallaxLayers[i].captured = true;
                    }
                }
            }

            if (flickeringBraziers != null && flickeringBraziers.Length > 0)
            {
                m_BaseBrazierIntensities = new float[flickeringBraziers.Length];
                for (int i = 0; i < flickeringBraziers.Length; i++)
                {
                    m_BaseBrazierIntensities[i] = flickeringBraziers[i] != null ? flickeringBraziers[i].intensity : 2.2f;
                }
            }
        }

        private void Update()
        {
            if (!Application.isPlaying)
            {
                WaterShockwaveBus.PushToShaders(waterLineWorldY, waterReflectionEnabled);
                return;
            }

            float t = Time.time;

            // Flicker stone braziers warmly
            if (flickeringBraziers != null && m_BaseBrazierIntensities != null)
            {
                for (int i = 0; i < flickeringBraziers.Length; i++)
                {
                    var light2d = flickeringBraziers[i];
                    if (light2d == null) continue;
                    float wave = 0.90f + 0.12f * Mathf.Sin(t * 9.2f + i * 2.1f) + 0.06f * Mathf.Sin(t * 17.5f + i);
                    light2d.intensity = m_BaseBrazierIntensities[i] * wave;
                }
            }

            // Gently breathe diagonal twilight God Ray shafts
            if (godRayShafts != null)
            {
                for (int i = 0; i < godRayShafts.Length; i++)
                {
                    var sr = godRayShafts[i];
                    if (sr == null) continue;
                    Color c = sr.color;
                    c.a = 0.11f + 0.045f * Mathf.Sin(t * 0.75f + i * 1.9f);
                    sr.color = c;
                }
            }

            AdvanceOnager(Time.deltaTime);
            if (enableCatapultSalvos)
            {
                m_CatapultTimer += Time.deltaTime;
                if (m_CatapultTimer >= catapultIntervalSec && TryLaunchCatapultSalvo())
                    m_CatapultTimer = 0f;
            }

            // Periodic naval fire-ball / cannon salvos
            if (autoFireSalvos)
            {
                m_SalvoTimer += Time.deltaTime;
                if (m_SalvoTimer >= salvoIntervalSec)
                {
                    m_SalvoTimer = 0f;
                    TriggerDemoVolleyNow();
                }
            }
        }

        private void LateUpdate()
        {
            if (trackedCamera == null)
            {
                trackedCamera = Camera.main;
            }

            if (trackedCamera != null && !m_CamCaptured)
            {
                CaptureInitialOffsets();
            }

            if (trackedCamera != null && parallaxLayers != null && Application.isPlaying)
            {
                Vector3 camDelta = trackedCamera.transform.position - m_InitialCamPos;
                float snapUnit = 1f / Mathf.Max(1, pixelsPerUnit);

                for (int i = 0; i < parallaxLayers.Length; i++)
                {
                    var layer = parallaxLayers[i];
                    if (layer == null || layer.layerRoot == null) continue;

                    float targetX = layer.initialPos.x + layer.runtimeShiftOffset.x + camDelta.x * (1f - layer.parallaxFactorX);
                    float targetY = layer.initialPos.y + layer.runtimeShiftOffset.y + camDelta.y * (1f - layer.parallaxFactorY);
                    targetX = Mathf.Round(targetX / snapUnit) * snapUnit;
                    targetY = Mathf.Round(targetY / snapUnit) * snapUnit;
                    layer.layerRoot.position = new Vector3(targetX, targetY, layer.initialPos.z);
                }
            }

            WaterShockwaveBus.PushToShaders(waterLineWorldY, waterReflectionEnabled);
        }

        public bool ApplyLayerShift(Transform layerRoot, Vector3 shiftOffset)
        {
            if (!layerRoot || parallaxLayers == null)
                return false;
            for (int i = 0; i < parallaxLayers.Length; i++)
            {
                var layer = parallaxLayers[i];
                if (layer != null && layer.layerRoot == layerRoot)
                {
                    layer.runtimeShiftOffset = shiftOffset;
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Immediately launches a scripted distant naval salvo (muzzle flash -> drifting smoke ->
        /// water splash shockwave + pixel-safe camera shake). Callable from Play Mode tests.
        /// </summary>
        public void TriggerDemoVolleyNow()
        {
            m_SalvoCounter++;
            Vector3 origin;
            if (warShips != null && warShips.Length > 0 && warShips[m_SalvoCounter % warShips.Length] != null)
            {
                origin = warShips[m_SalvoCounter % warShips.Length].transform.position + new Vector3(0.4f, 1.3f, 0f);
            }
            else
            {
                float camX = trackedCamera != null ? trackedCamera.transform.position.x : 0f;
                origin = new Vector3(camX + 12f, waterLineWorldY + 1.5f, 0f);
            }

            float impactOffset = (m_SalvoCounter % 2 == 0) ? -7.5f : -4.2f;
            Vector3 impact = new Vector3(origin.x + impactOffset, waterLineWorldY - 0.1f, 0f);

            var fxGo = new GameObject("NavalSalvoFX_" + m_SalvoCounter);
            var salvo = fxGo.AddComponent<DistantSalvoFx>();
            salvo.Initialize(
                origin,
                impact,
                fxPixelSprite != null ? fxPixelSprite : CreateFallbackPixelSprite(),
                "PlayFront",
                flightDuration: 0.72f,
                traumaAmount: 0.55f);
        }

        private bool TryLaunchCatapultSalvo()
        {
            if (m_FiringOnager || !trackedCamera || catapultAnchors == null || catapultBoulderFrames is not { Length: > 0 })
                return false;

            float camX = trackedCamera.transform.position.x;
            float halfWidth = trackedCamera.orthographicSize * trackedCamera.aspect;
            const float minimumThrowX = 4f;
            float rightImpactLimit = camX + halfWidth - 1.5f;
            // Allow offscreen launch points while keeping the trench impact inside the frame.
            Transform nearest = null;
            float nearestDistance = halfWidth + 28f;
            foreach (Transform anchor in catapultAnchors)
            {
                if (!anchor || !anchor.gameObject.activeInHierarchy || anchor.position.x + minimumThrowX > rightImpactLimit)
                    continue;

                float distance = Mathf.Abs(anchor.position.x - camX);
                if (distance < nearestDistance)
                {
                    nearestDistance = distance;
                    nearest = anchor;
                }
            }
            if (!nearest)
                return false;

            float spread = Mathf.Min(halfWidth * 0.45f, 7f);
            float impactX = Mathf.Clamp(camX + spread * (++m_CatapultCounter % 2 == 0 ? 1f : -1f),
                nearest.position.x + minimumThrowX, rightImpactLimit);
            Vector3 impact = new Vector3(impactX, nearest.position.y, 0f);
            if (catapultFireFrames is { Length: > OnagerReleaseFrame } && nearest.TryGetComponent(out SpriteRenderer onager))
            {
                m_FiringOnager = onager;
                onager.flipX = false;
                m_FiringOnager.sprite = catapultFireFrames[0];
                m_OnagerFireAge = 0f;
                m_OnagerImpactPoint = impact;
                m_OnagerReleasePending = true;
            }
            else
            {
                LaunchCatapultBoulder(nearest, impact);
            }
            return true;
        }

        private void AdvanceOnager(float deltaTime)
        {
            if (!m_FiringOnager)
                return;

            m_OnagerFireAge += deltaTime;
            int frame = Mathf.FloorToInt(m_OnagerFireAge * OnagerFramesPerSecond);
            if (m_OnagerReleasePending && frame >= OnagerReleaseFrame)
            {
                m_OnagerReleasePending = false;
                LaunchCatapultBoulder(m_FiringOnager.transform, m_OnagerImpactPoint);
            }

            if (frame < catapultFireFrames.Length)
                m_FiringOnager.sprite = catapultFireFrames[frame];
            else
                ResetOnager();
        }

        private void ResetOnager()
        {
            if (m_FiringOnager && catapultFireFrames is { Length: > 0 })
                m_FiringOnager.sprite = catapultFireFrames[0];
            m_FiringOnager = null;
            m_OnagerReleasePending = false;
        }

        private void LaunchCatapultBoulder(Transform anchor, Vector3 impact)
        {
            var go = new GameObject("AlesiaCatapultSalvo_" + m_CatapultCounter);
            SceneManager.MoveGameObjectToScene(go, gameObject.scene);
            var salvo = go.AddComponent<DistantSalvoFx>();
            Sprite pixel = fxPixelSprite ? fxPixelSprite : CreateFallbackPixelSprite();
            Vector3 origin = anchor.position + new Vector3(0.2f, 2.6f, 0f);
            salvo.Initialize(origin, impact, pixel, "PlayFront", flightDuration: 1.2f,
                animatedFrames: catapultBoulderFrames, arcHeight: 6.2f, emitImpactShockwave: true);
        }

        private static Sprite s_FallbackSprite;
        private static Sprite CreateFallbackPixelSprite()
        {
            if (s_FallbackSprite != null) return s_FallbackSprite;
            var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            Color[] cols = new Color[16];
            for (int i = 0; i < 16; i++) cols[i] = Color.white;
            tex.SetPixels(cols);
            tex.Apply(false, false);
            s_FallbackSprite = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 16f);
            return s_FallbackSprite;
        }
    }
}
