using EpochOfWar.Core;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace EpochOfWar.Rendering
{
    /// <summary>
    /// Scripted distant naval siege cannon / Greek-fire salvo visual & physical coupling:
    /// 1-2f intense muzzle Point Light 2D flash -> wind-drifting pixel smoke puffs ->
    /// arcing fiery shot -> delayed camera shake and impact light.
    /// </summary>
    public sealed class DistantSalvoFx : MonoBehaviour
    {
        private Vector3 m_Origin;
        private Vector3 m_ImpactPoint;
        private float m_FlightDuration;
        private float m_Elapsed;
        private bool m_ImpactTriggered;
        private Sprite[] m_AnimatedFrames;
        private float m_ArcHeight;
        private bool m_EmitImpactShockwave;

        private Light2D m_MuzzleLight;
        private SpriteRenderer m_ProjectileRenderer;
        private SpriteRenderer[] m_SmokePuffs;
        private Vector3[] m_SmokeVelocities;
        private float m_TraumaAmount;

        public void Initialize(
            Vector3 origin,
            Vector3 impactPoint,
            Sprite pixelSprite,
            string sortingLayerName,
            float flightDuration = 0.85f,
            float traumaAmount = 0.58f,
            Sprite[] animatedFrames = null,
            float arcHeight = 3.8f,
            bool emitImpactShockwave = false)
        {
            m_Origin = origin;
            m_ImpactPoint = impactPoint;
            m_FlightDuration = Mathf.Max(0.25f, flightDuration);
            m_TraumaAmount = traumaAmount;
            m_Elapsed = 0f;
            m_ImpactTriggered = false;
            m_AnimatedFrames = animatedFrames;
            m_ArcHeight = arcHeight;
            m_EmitImpactShockwave = emitImpactShockwave;
            bool animated = m_AnimatedFrames is { Length: > 0 };

            transform.position = origin;

            // 1. Muzzle flash Light2D (1-2f high intensity orange-gold flare illuminating cliffs & water)
            var lightGo = new GameObject("MuzzleFlashLight");
            lightGo.transform.SetParent(transform, false);
            m_MuzzleLight = lightGo.AddComponent<Light2D>();
            m_MuzzleLight.lightType = Light2D.LightType.Point;
            m_MuzzleLight.color = new Color(1f, 0.58f, 0.22f, 1f);
            m_MuzzleLight.intensity = 6.5f;
            m_MuzzleLight.pointLightOuterRadius = 7.5f;
            m_MuzzleLight.pointLightInnerRadius = 1.5f;

            // 2. Fiery arcing projectile
            var projGo = new GameObject("FireShot");
            projGo.transform.SetParent(transform, false);
            m_ProjectileRenderer = projGo.AddComponent<SpriteRenderer>();
            m_ProjectileRenderer.sprite = animated ? m_AnimatedFrames[0] : pixelSprite;
            m_ProjectileRenderer.color = animated ? Color.white : new Color(1f, 0.72f, 0.24f, 1f);
            m_ProjectileRenderer.sortingLayerName = sortingLayerName;
            m_ProjectileRenderer.sortingOrder = 15;
            if (!animated)
                projGo.transform.localScale = new Vector3(0.45f, 0.45f, 1f);

            // 3. Drifting pixel smoke puffs (wind-blown gunpowder / fire smoke)
            const int puffCount = 6;
            m_SmokePuffs = new SpriteRenderer[puffCount];
            m_SmokeVelocities = new Vector3[puffCount];
            for (int i = 0; i < puffCount; i++)
            {
                var puffGo = new GameObject("SmokePuff_" + i);
                puffGo.transform.SetParent(transform, false);
                puffGo.transform.localPosition = new Vector3((i - 2.5f) * 0.18f, (i % 3) * 0.14f, 0f);
                var sr = puffGo.AddComponent<SpriteRenderer>();
                sr.sprite = pixelSprite;
                float shade = 0.28f + (i % 3) * 0.08f;
                sr.color = new Color(shade, shade * 0.92f, shade * 1.04f, 0.78f);
                sr.sortingLayerName = sortingLayerName;
                sr.sortingOrder = 12 + i;
                puffGo.transform.localScale = Vector3.one * (0.45f + i * 0.14f);
                m_SmokePuffs[i] = sr;
                m_SmokeVelocities[i] = new Vector3(-0.75f - i * 0.18f, 0.55f + (i % 3) * 0.22f, 0f);
            }
        }

        private void Update() => Advance(Time.deltaTime);

        private void Advance(float dt)
        {
            m_Elapsed += dt;

            // Muzzle flash decays sharply after ~0.10s (2-3 frames punchy flash)
            if (m_MuzzleLight != null)
            {
                float flashLife = 1f - Mathf.Clamp01(m_Elapsed / 0.14f);
                m_MuzzleLight.intensity = 6.5f * flashLife * flashLife;
            }

            // Arcing shot toward water/battlefield
            if (m_ProjectileRenderer != null && !m_ImpactTriggered)
            {
                float u = Mathf.Clamp01(m_Elapsed / m_FlightDuration);
                Vector3 pos = Vector3.Lerp(m_Origin, m_ImpactPoint, u);
                pos.y += Mathf.Sin(u * Mathf.PI) * m_ArcHeight;
                m_ProjectileRenderer.transform.position = pos;
                if (m_AnimatedFrames is { Length: > 0 })
                    m_ProjectileRenderer.sprite = m_AnimatedFrames[Mathf.FloorToInt(m_Elapsed * 14f) % m_AnimatedFrames.Length];

                if (u >= 1f)
                {
                    m_ImpactTriggered = true;
                    m_ProjectileRenderer.enabled = false;
                    if (m_EmitImpactShockwave)
                        WaterShockwaveBus.EmitShockwave(m_ImpactPoint.x, 4.4f, 0.58f);
                    CombatEventBus.RaiseCombatSound(CombatSound.BoulderImpact);
                    WaterShockwaveBus.RaiseHeavyImpact(m_TraumaAmount, new Vector2(0.25f, -1f));

                    // Brief impact splash glow
                    if (m_MuzzleLight != null)
                    {
                        m_MuzzleLight.transform.position = m_ImpactPoint + Vector3.up * 0.4f;
                        m_MuzzleLight.color = new Color(1f, 0.82f, 0.42f, 1f);
                        m_MuzzleLight.intensity = 5.2f;
                    }
                }
            }
            else if (m_ImpactTriggered && m_MuzzleLight != null)
            {
                float afterImpact = m_Elapsed - m_FlightDuration;
                float splashFade = 1f - Mathf.Clamp01(afterImpact / 0.25f);
                m_MuzzleLight.intensity = 5.2f * splashFade;
            }

            // Drift and dissolve smoke puffs
            if (m_SmokePuffs != null)
            {
                float smokeAlpha = 1f - Mathf.Clamp01(m_Elapsed / 2.2f);
                for (int i = 0; i < m_SmokePuffs.Length; i++)
                {
                    var sr = m_SmokePuffs[i];
                    if (sr == null) continue;
                    sr.transform.localPosition += m_SmokeVelocities[i] * dt;
                    sr.transform.localScale += Vector3.one * (0.28f * dt);
                    Color c = sr.color;
                    c.a = smokeAlpha * 0.72f;
                    sr.color = c;
                }
            }

            if (m_Elapsed >= 2.35f)
            {
                if (Application.isPlaying)
                    Destroy(gameObject);
                else
                    DestroyImmediate(gameObject);
            }
        }
    }
}
