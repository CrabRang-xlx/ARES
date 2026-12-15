#nullable disable

using System;
using EpochOfWar.Core;
using UnityEngine;

namespace EpochOfWar.Rendering
{
    /// <summary>
    /// Living 1429 Orléans Rain Siege atmosphere:
    /// - Flickering distant Gothic cathedral firelight & billowing siege smoke plumes on BG3
    /// - Periodic burning trebuchet fireball arcs across the storm sky
    /// - Camera-tracked diagonal pixel rain curtain across the foreground & subtle Loire moat rain ripples
    /// </summary>
    [DefaultExecutionOrder(60)]
    [DisallowMultipleComponent]
    public sealed class OrleansLivingBackdrop : MonoBehaviour
    {
        [SerializeField] private Sprite[] smokeFrames = Array.Empty<Sprite>();
        [SerializeField] private Sprite[] fireBoulderFrames = Array.Empty<Sprite>();
        [SerializeField] private Sprite[] rainCurtainFrames = Array.Empty<Sprite>();
        [SerializeField] private Sprite pixelSprite;
        [SerializeField] private Material unlitMaterial;
        [SerializeField] private Camera trackedCamera;
        [SerializeField] private Transform[] smokeAnchors = Array.Empty<Transform>();
        [SerializeField] private Transform[] fireGlowAnchors = Array.Empty<Transform>();
        [SerializeField] private Vector2[] distantSiegeLaunchPairs = Array.Empty<Vector2>();
        [SerializeField] private float rainRippleIntervalSec = 1.65f;
        [SerializeField] private Color weatherTint = new Color(0.84f, 0.91f, 1f, 0.38f);
        [SerializeField] private float weatherFps = 18f;

        private const float FlightSeconds = 1.45f;
        private const float FlightArc = 4.2f;
        private const float FlashSeconds = 0.24f;
        private const float ImpactSmokeSeconds = 0.96f;

        private readonly System.Random random = new System.Random(1429);
        private SpriteRenderer[] roofSmoke;
        private SpriteRenderer[] roofGlow;
        private SpriteRenderer[] rainPanels;
        private SpriteRenderer boulder;
        private SpriteRenderer flash;
        private SpriteRenderer impactSmoke;
        private Vector2 launch;
        private Vector2 impact;
        private float elapsed;
        private float nextLaunchAt;
        private float nextRippleAt;
        private float shotAge = float.PositiveInfinity;
        private float windFpsMultiplier = 1f;
        private float windSlantDegrees;

        public void SetWindParameters(float fpsMultiplier, float slantDegrees)
        {
            windFpsMultiplier = Mathf.Clamp(fpsMultiplier, 0.5f, 2.2f);
            windSlantDegrees = Mathf.Clamp(slantDegrees, -24f, 24f);
        }

        private void Update() => Advance(Time.deltaTime);

        private void LateUpdate()
        {
            if (trackedCamera)
                SyncRainToCamera(trackedCamera.transform.position, elapsed);
        }

        private void OnEnable()
        {
            EncounterSignalBus.OnSignalPublished += HandleWeatherSignal;
        }

        private void OnDisable()
        {
            EncounterSignalBus.OnSignalPublished -= HandleWeatherSignal;
            if (boulder) boulder.enabled = false;
            if (flash) flash.enabled = false;
            if (impactSmoke) impactSmoke.enabled = false;
            shotAge = float.PositiveInfinity;
        }

        private void HandleWeatherSignal(EncounterSignal signal)
        {
            if (signal.Kind == "weather.wind_state")
                SetWindParameters(signal.Position.x, signal.Position.y);
        }

        private void Advance(float deltaTime)
        {
            if (roofSmoke == null)
            {
                roofSmoke = GetAnchorRenderers(smokeAnchors);
                roofGlow = GetAnchorRenderers(fireGlowAnchors);
                EnsureRainCurtain();
                ScheduleShot();
                nextRippleAt = 0.8f;
            }

            elapsed += deltaTime;

            // Animate distant burning Orléans smoke & firelight
            for (int i = 0; i < roofSmoke.Length; i++)
            {
                if (roofSmoke[i] && smokeFrames.Length > 0)
                    roofSmoke[i].sprite = LoopFrame(smokeFrames, elapsed * 8.5f + i * 3.1f);
            }
            for (int i = 0; i < roofGlow.Length; i++)
            {
                if (!roofGlow[i]) continue;
                Color tint = roofGlow[i].color;
                tint.a = 0.42f + 0.16f * Mathf.Sin(elapsed * 8.4f + i * 2.1f) +
                    0.09f * Mathf.Sin(elapsed * 17.5f + i);
                roofGlow[i].color = tint;
            }

            // Camera-tracked diagonal pixel rain curtain synced in LateUpdate (after PixelSafeCameraRig)
            if (!Application.isPlaying && trackedCamera)
                SyncRainToCamera(trackedCamera.transform.position, elapsed);

            // Gentle Loire river raindrop ripple pulse
            if (Application.isPlaying && trackedCamera && elapsed >= nextRippleAt)
            {
                nextRippleAt = elapsed + Mathf.Max(0.75f, rainRippleIntervalSec);
                float dropX = trackedCamera.transform.position.x + ((float)random.NextDouble() * 28f - 14f);
                WaterShockwaveBus.EmitShockwave(dropX, maxRadius: 2.2f, strength: 0.22f);
            }

            // Distant flaming trebuchet shots across the stormy horizon
            if (boulder && shotAge < FlightSeconds + ImpactSmokeSeconds)
                AdvanceShot(deltaTime);
            if (elapsed >= nextLaunchAt)
            {
                LaunchShot();
                ScheduleShot();
            }
        }

        public void SyncRainToCamera(Vector3 camPos, float timeSec)
        {
            if (rainCurtainFrames == null || rainCurtainFrames.Length == 0)
                return;

            EnsureRainCurtain();
            if (rainPanels == null)
                return;

            Sprite rainFrame = LoopFrame(rainCurtainFrames, Mathf.Max(0f, timeSec) * Mathf.Max(1f, weatherFps * windFpsMultiplier));
            float cellW = rainFrame ? rainFrame.bounds.size.x : 8f;
            float cellH = rainFrame ? rainFrame.bounds.size.y : 6f;
            float snapX = Mathf.Round(camPos.x * 16f) / 16f;
            float snapY = Mathf.Round(camPos.y * 16f) / 16f;
            Quaternion rainRot = Mathf.Abs(windSlantDegrees) > 0.05f ? Quaternion.Euler(0f, 0f, windSlantDegrees) : Quaternion.identity;

            int idx = 0;
            for (int ry = -2; ry <= 2; ry++)
            {
                for (int rx = -3; rx <= 3; rx++)
                {
                    if (idx >= rainPanels.Length) break;
                    SpriteRenderer sr = rainPanels[idx++];
                    if (!sr) continue;
                    sr.sprite = rainFrame;
                    sr.sortingLayerName = "FG";
                    sr.sortingOrder = 18;
                    sr.color = weatherTint.a > 0.01f ? weatherTint : new Color(0.84f, 0.91f, 1f, 0.38f);
                    sr.transform.SetPositionAndRotation(new Vector3(snapX + rx * cellW, snapY + ry * cellH, 0f), rainRot);
                }
            }
        }

        private void EnsureRainCurtain()
        {
            if (rainCurtainFrames == null || rainCurtainFrames.Length == 0)
                return;
            if (rainPanels != null && rainPanels.Length == 35 && rainPanels[0])
                return;

            Transform containerParent = transform.parent ? transform.parent : transform;
            Transform existingRoot = containerParent.Find("Orleans_RainCurtain");
            if (existingRoot)
            {
                SpriteRenderer[] found = existingRoot.GetComponentsInChildren<SpriteRenderer>(true);
                if (found.Length == 35)
                {
                    rainPanels = found;
                    return;
                }
            }

            var rainRoot = existingRoot ? existingRoot.gameObject : new GameObject("Orleans_RainCurtain");
            if (!existingRoot)
                rainRoot.transform.SetParent(containerParent, false);
            for (int c = rainRoot.transform.childCount - 1; c >= 0; c--)
            {
                if (Application.isPlaying)
                    Destroy(rainRoot.transform.GetChild(c).gameObject);
                else
                    DestroyImmediate(rainRoot.transform.GetChild(c).gameObject);
            }

            rainPanels = new SpriteRenderer[35]; // 7x5 grid covers full 40u x 22.5u viewport + generous vertical overscan
            for (int i = 0; i < rainPanels.Length; i++)
            {
                var tile = new GameObject($"RainTile_{i:D2}");
                tile.transform.SetParent(rainRoot.transform, false);
                var sr = tile.AddComponent<SpriteRenderer>();
                if (unlitMaterial)
                    sr.sharedMaterial = unlitMaterial;
                sr.sortingLayerName = "FG";
                sr.sortingOrder = 18;
                sr.color = new Color(0.84f, 0.91f, 1f, 0.38f);
                sr.sprite = rainCurtainFrames[0];
                rainPanels[i] = sr;
            }
        }

        private static SpriteRenderer[] GetAnchorRenderers(Transform[] anchors)
        {
            var renderers = new SpriteRenderer[anchors.Length];
            for (int i = 0; i < anchors.Length; i++)
            {
                if (anchors[i])
                    anchors[i].TryGetComponent(out renderers[i]);
            }
            return renderers;
        }

        private void ScheduleShot() => nextLaunchAt = elapsed + 3.8f + 2.4f * (float)random.NextDouble();

        private void LaunchShot()
        {
            if (distantSiegeLaunchPairs.Length < 2 || (fireBoulderFrames.Length == 0 && !pixelSprite))
                return;

            int pair = 0;
            if (trackedCamera)
            {
                float viewX = transform.InverseTransformPoint(trackedCamera.transform.position).x;
                float closest = float.PositiveInfinity;
                for (int i = 0; i + 1 < distantSiegeLaunchPairs.Length; i += 2)
                {
                    float dist = Mathf.Abs(distantSiegeLaunchPairs[i + 1].x - viewX);
                    if (dist < closest)
                    {
                        closest = dist;
                        pair = i;
                    }
                }
            }

            if (!boulder)
            {
                boulder = CreateEffect("Orleans Distant Trebuchet Fireball", 3);
                boulder.transform.localScale = Vector3.one * 0.48f;
                if (pixelSprite)
                {
                    flash = CreateEffect("Orleans Impact Flash", 3);
                    flash.sprite = pixelSprite;
                }
                if (smokeFrames.Length > 0)
                    impactSmoke = CreateEffect("Orleans Impact Smoke", 2);
            }

            launch = distantSiegeLaunchPairs[pair];
            impact = distantSiegeLaunchPairs[pair + 1];
            shotAge = 0f;
            AdvanceShot(0f);
        }

        private SpriteRenderer CreateEffect(string effectName, int order)
        {
            var effect = new GameObject(effectName);
            effect.transform.SetParent(transform, false);
            var sr = effect.AddComponent<SpriteRenderer>();
            if (unlitMaterial)
                sr.sharedMaterial = unlitMaterial;
            sr.sortingLayerName = "BG3";
            sr.sortingOrder = order;
            return sr;
        }

        private void AdvanceShot(float deltaTime)
        {
            shotAge += deltaTime;
            boulder.enabled = shotAge < FlightSeconds;
            if (boulder.enabled)
            {
                float p = shotAge / FlightSeconds;
                Vector2 pos = Vector2.Lerp(launch, impact, p);
                pos.y += 4f * FlightArc * p * (1f - p);
                boulder.transform.localPosition = Snap(pos);
                Vector2 tangent = impact - launch + Vector2.up * (4f * FlightArc * (1f - 2f * p));
                boulder.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(tangent.y, tangent.x) * Mathf.Rad2Deg);
                boulder.sprite = fireBoulderFrames.Length > 0 ? LoopFrame(fireBoulderFrames, shotAge * 14f) : pixelSprite;
                boulder.color = fireBoulderFrames.Length > 0 ? Color.white : new Color(1f, 0.56f, 0.18f);
            }

            float impactAge = shotAge - FlightSeconds;
            if (flash)
            {
                flash.enabled = impactAge >= 0f && impactAge < FlashSeconds;
                if (flash.enabled)
                {
                    float p = impactAge / FlashSeconds;
                    flash.transform.localPosition = Snap(impact);
                    flash.transform.localScale = Vector3.one * Mathf.Lerp(1.6f, 4.2f, p);
                    flash.color = new Color(1f, 0.50f, 0.14f, 0.92f * (1f - p));
                }
            }

            if (impactSmoke)
            {
                impactSmoke.enabled = impactAge >= 0f && impactAge < ImpactSmokeSeconds;
                if (impactSmoke.enabled)
                {
                    float p = impactAge / ImpactSmokeSeconds;
                    impactSmoke.sprite = smokeFrames[Mathf.Clamp(Mathf.FloorToInt(p * smokeFrames.Length), 0, smokeFrames.Length - 1)];
                    impactSmoke.transform.localPosition = Snap(impact + new Vector2(0.3f, 0.8f) * p);
                    impactSmoke.transform.localScale = Vector3.one * Mathf.Lerp(0.22f, 0.45f, p);
                    impactSmoke.color = new Color(0.68f, 0.66f, 0.72f, 0.72f * (1f - p));
                }
            }
        }

        private static Sprite LoopFrame(Sprite[] frames, float frame) => frames[Mathf.FloorToInt(frame) % frames.Length];

        private static Vector2 Snap(Vector2 pos) => new Vector2(
            Mathf.Round(pos.x * 16f) / 16f, Mathf.Round(pos.y * 16f) / 16f);
    }
}
