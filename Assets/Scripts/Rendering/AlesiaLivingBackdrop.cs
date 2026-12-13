using System;
using UnityEngine;

namespace EpochOfWar.Rendering
{
    [DisallowMultipleComponent]
    public sealed class AlesiaLivingBackdrop : MonoBehaviour
    {
        [SerializeField] private Sprite[] oppidumSmokeFrames = Array.Empty<Sprite>();
        [SerializeField] private Sprite[] fireBoulderFrames = Array.Empty<Sprite>();
        [SerializeField] private Sprite pixelSprite;
        [SerializeField] private Material unlitMaterial;
        [SerializeField] private Camera trackedCamera;
        [SerializeField] private Transform[] smokeAnchors = Array.Empty<Transform>();
        [SerializeField] private Transform[] fireGlowAnchors = Array.Empty<Transform>();
        // Consecutive entries are launch and impact positions in the BG3 layer's local space.
        [SerializeField] private Vector2[] distantSiegeLaunchPairs = Array.Empty<Vector2>();

        private const float FlightSeconds = 1.35f;
        private const float FlightArc = 3.6f;
        private const float FlashSeconds = 0.24f;
        private const float ImpactSmokeSeconds = 0.92f;

        private readonly System.Random random = new System.Random();
        private SpriteRenderer[] roofSmoke;
        private SpriteRenderer[] roofGlow;
        private SpriteRenderer boulder;
        private SpriteRenderer flash;
        private SpriteRenderer impactSmoke;
        private Vector2 launch;
        private Vector2 impact;
        private float elapsed;
        private float nextLaunchAt;
        private float shotAge = float.PositiveInfinity;

        private void Update() => Advance(Time.deltaTime);

        private void OnDisable()
        {
            if (boulder)
                boulder.enabled = false;
            if (flash)
                flash.enabled = false;
            if (impactSmoke)
                impactSmoke.enabled = false;
            shotAge = float.PositiveInfinity;
        }

        private void Advance(float deltaTime)
        {
            if (roofSmoke == null)
            {
                roofSmoke = GetAnchorRenderers(smokeAnchors);
                roofGlow = GetAnchorRenderers(fireGlowAnchors);
                ScheduleShot();
            }

            elapsed += deltaTime;
            for (int i = 0; i < roofSmoke.Length; i++)
            {
                if (roofSmoke[i] && oppidumSmokeFrames.Length > 0)
                    roofSmoke[i].sprite = LoopFrame(oppidumSmokeFrames, elapsed * 9f + i * 3f);
            }
            for (int i = 0; i < roofGlow.Length; i++)
            {
                if (!roofGlow[i])
                    continue;

                Color tint = roofGlow[i].color;
                tint.a = 0.40f + 0.15f * Mathf.Sin(elapsed * 8.9f + i * 2f) +
                    0.08f * Mathf.Sin(elapsed * 18.3f + i);
                roofGlow[i].color = tint;
            }

            if (boulder && shotAge < FlightSeconds + ImpactSmokeSeconds)
                AdvanceShot(deltaTime);
            if (elapsed >= nextLaunchAt)
            {
                LaunchShot();
                ScheduleShot();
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

        private void ScheduleShot() => nextLaunchAt = elapsed + 4.2f + 2.3f * (float)random.NextDouble();

        private void LaunchShot()
        {
            if (distantSiegeLaunchPairs.Length < 2 || (fireBoulderFrames.Length == 0 && !pixelSprite))
                return;

            // Launch toward the Oppidum tile closest to the camera, even after parallax shifts the layer.
            int pair = 0;
            if (trackedCamera)
            {
                float viewX = transform.InverseTransformPoint(trackedCamera.transform.position).x;
                float closest = float.PositiveInfinity;
                for (int i = 0; i + 1 < distantSiegeLaunchPairs.Length; i += 2)
                {
                    float distance = Mathf.Abs(distantSiegeLaunchPairs[i + 1].x - viewX);
                    if (distance < closest)
                    {
                        closest = distance;
                        pair = i;
                    }
                }
            }

            if (!boulder)
            {
                boulder = CreateEffect("Distant Roman Fireball", 3);
                boulder.transform.localScale = Vector3.one * 0.42f;
                if (pixelSprite)
                {
                    flash = CreateEffect("Oppidum Impact Flash", 3);
                    flash.sprite = pixelSprite;
                }
                if (oppidumSmokeFrames.Length > 0)
                    impactSmoke = CreateEffect("Oppidum Impact Smoke", 2);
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
            var renderer = effect.AddComponent<SpriteRenderer>();
            if (unlitMaterial)
                renderer.sharedMaterial = unlitMaterial;
            renderer.sortingLayerName = "BG3";
            renderer.sortingOrder = order;
            return renderer;
        }

        private void AdvanceShot(float deltaTime)
        {
            shotAge += deltaTime;
            boulder.enabled = shotAge < FlightSeconds;
            if (boulder.enabled)
            {
                float progress = shotAge / FlightSeconds;
                Vector2 position = Vector2.Lerp(launch, impact, progress);
                position.y += 4f * FlightArc * progress * (1f - progress);
                boulder.transform.localPosition = Snap(position);
                Vector2 tangent = impact - launch + Vector2.up * (4f * FlightArc * (1f - 2f * progress));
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
                    float progress = impactAge / FlashSeconds;
                    flash.transform.localPosition = Snap(impact);
                    flash.transform.localScale = Vector3.one * Mathf.Lerp(1.5f, 4f, progress);
                    flash.color = new Color(1f, 0.47f, 0.12f, 0.9f * (1f - progress));
                }
            }

            if (impactSmoke)
            {
                impactSmoke.enabled = impactAge >= 0f && impactAge < ImpactSmokeSeconds;
                if (impactSmoke.enabled)
                {
                    float progress = impactAge / ImpactSmokeSeconds;
                    impactSmoke.sprite = oppidumSmokeFrames[Mathf.FloorToInt(progress * oppidumSmokeFrames.Length)];
                    impactSmoke.transform.localPosition = Snap(impact + new Vector2(0.3f, 0.7f) * progress);
                    impactSmoke.transform.localScale = Vector3.one * Mathf.Lerp(0.20f, 0.43f, progress);
                    impactSmoke.color = new Color(0.75f, 0.68f, 0.69f, 0.75f * (1f - progress));
                }
            }
        }

        private static Sprite LoopFrame(Sprite[] frames, float frame) => frames[Mathf.FloorToInt(frame) % frames.Length];

        private static Vector2 Snap(Vector2 position) => new Vector2(
            Mathf.Round(position.x * 16f) / 16f, Mathf.Round(position.y * 16f) / 16f);
    }
}
