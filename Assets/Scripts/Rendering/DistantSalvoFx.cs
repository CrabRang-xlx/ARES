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
        private struct ImpactParticle
        {
            public SpriteRenderer Renderer;
            public Vector2 Velocity;
            public Color Tint;
            public float Duration;
            public float Scale;
            public bool Ember;
        }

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
        private Sprite m_PixelSprite;
        private ImpactParticle[] m_ImpactParticles;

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
            m_PixelSprite = pixelSprite;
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
                    {
                        // Scripted Roman fire support, independent of enemy and player weapon stats.
                        var payload = new DamagePayload(18, 25, Vector2.right, 5f, false, 0, 0, gameObject, true);
                        CombatEventBus.RaiseAlliedSiegeImpact(m_ImpactPoint, 2.8f, payload);
                        WaterShockwaveBus.EmitShockwave(m_ImpactPoint.x, 8.8f, 0.95f);
                        SpawnImpactBlast();
                    }
                    CombatEventBus.RaiseCombatSound(CombatSound.BoulderImpact);
                    float trauma = m_EmitImpactShockwave ? Mathf.Max(m_TraumaAmount, 0.45f) : m_TraumaAmount;
                    WaterShockwaveBus.RaiseHeavyImpact(trauma, new Vector2(0.25f, -1f));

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

            if (m_ImpactParticles != null)
                AdvanceImpactBlast(m_Elapsed - m_FlightDuration);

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

        private void SpawnImpactBlast()
        {
            if (!m_PixelSprite)
                return;

            var blast = new GameObject("Onager Dust and Embers");
            blast.transform.SetParent(transform, false);
            blast.transform.position = m_ImpactPoint;
            const int dustCount = 8;
            m_ImpactParticles = new ImpactParticle[dustCount + 12];
            float spriteWidth = m_PixelSprite.bounds.size.x;
            for (int i = 0; i < m_ImpactParticles.Length; i++)
            {
                bool ember = i >= dustCount;
                var item = new GameObject(ember ? "Ember" : "Dust");
                item.transform.SetParent(blast.transform, false);
                var renderer = item.AddComponent<SpriteRenderer>();
                renderer.sprite = m_PixelSprite;
                renderer.sortingLayerID = m_ProjectileRenderer.sortingLayerID;
                renderer.sortingOrder = ember ? 23 : 22;
                float angle = Mathf.Lerp(0.25f, Mathf.PI - 0.25f, (i * 7 % 19) / 18f);
                float speed = (ember ? 6.5f : 3.4f) + i % 4 * 0.55f;
                m_ImpactParticles[i] = new ImpactParticle
                {
                    Renderer = renderer,
                    Velocity = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * speed,
                    Tint = ember ? new Color(1f, 0.83f - (i % 4) * 0.09f, 0.35f, 1f)
                        : new Color(0.87f, 0.57f, 0.33f, 0.68f),
                    Duration = (ember ? 0.32f : 0.58f) + i % 4 * 0.055f,
                    Scale = (ember ? 0.125f : 0.44f) / spriteWidth,
                    Ember = ember
                };
            }
        }

        private void AdvanceImpactBlast(float age)
        {
            foreach (ImpactParticle particle in m_ImpactParticles)
            {
                float progress = Mathf.Clamp01(age / particle.Duration);
                particle.Renderer.enabled = progress < 1f;
                if (progress >= 1f)
                    continue;

                Vector2 offset = particle.Velocity * (particle.Ember ? age : age * (1f - progress * 0.35f));
                if (particle.Ember)
                    offset.y -= 9f * age * age;
                Transform visual = particle.Renderer.transform;
                visual.localPosition = new Vector3(Mathf.Round(offset.x * 16f), Mathf.Round(offset.y * 16f), 0f) / 16f;
                visual.localScale = Vector3.one * (particle.Scale * (particle.Ember ? 1f : 0.6f + progress * 1.7f));
                Color tint = particle.Tint;
                tint.a *= 1f - progress * progress;
                particle.Renderer.color = tint;
            }
        }
    }
}
