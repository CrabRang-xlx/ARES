using System;
using UnityEngine;

namespace EpochOfWar.Rendering
{
    [ExecuteAlways]
    [DefaultExecutionOrder(110)]
    [DisallowMultipleComponent]
    public sealed class CannaeLivingBackdrop : MonoBehaviour
    {
        [SerializeField] private Camera trackedCamera;
        [SerializeField] private Sprite[] oppidumSmokeFrames = Array.Empty<Sprite>();
        [SerializeField] private Sprite[] volturnusDustFrames = Array.Empty<Sprite>();
        [SerializeField] private Sprite pixelSprite;
        [SerializeField] private Material unlitMaterial;
        [SerializeField] private Transform[] smokeAnchors = Array.Empty<Transform>();

        private const int DustCount = 4;
        private const int EmberCount = 18;
        private const float DustAlpha = 0.38f;
        private static readonly float[] DustLanes = { 0.12f, 0.23f, 0.71f, 0.86f };

        private GameObject pool;
        private SpriteRenderer[] plumes;
        private SpriteRenderer[] dust;
        private SpriteRenderer[] embers;
        private double elapsed;

        private void LateUpdate()
        {
            if (Application.IsPlaying(gameObject))
                Advance(Time.deltaTime);
        }

        public void Advance(float dt)
        {
            if (!isActiveAndEnabled || !float.IsFinite(dt) || dt < 0f)
                return;

            if (!pool)
                BuildPool();

            elapsed += dt;
            for (int i = 0; i < plumes.Length; i++)
            {
                if (!plumes[i] || !smokeAnchors[i])
                    continue;

                float age = Cycle(elapsed * 0.54 + i * 0.37);
                Vector3 rise = new Vector3(-0.8f * age, 2.2f * age, 0f);
                plumes[i].transform.position = Snap(smokeAnchors[i].position + rise);
                plumes[i].sprite = Frame(oppidumSmokeFrames, age);
                float alpha = 0.85f * Mathf.Sin(age * Mathf.PI);
                plumes[i].color = new Color(0.79f, 0.66f, 0.59f, alpha);
            }

            Camera view = trackedCamera ? trackedCamera : Camera.main;
            foreach (SpriteRenderer streak in dust)
                streak.enabled = view;
            foreach (SpriteRenderer ember in embers)
                ember.enabled = view;
            if (!view)
                return;

            Vector3 center = view.transform.position;
            float halfHeight = view.orthographicSize;
            float width = 2f * halfHeight * view.aspect;
            const float margin = 5f;
            for (int i = 0; i < dust.Length; i++)
            {
                float progress = Cycle(elapsed * (13f + i * 1.25f) / (width + margin * 2f) + i / (float)DustCount);
                float x = Mathf.Lerp(width * 0.5f + margin, -width * 0.5f - margin, progress);
                float lane = DustLanes[i] + 0.025f * Mathf.Sin((float)(elapsed % 60d) * 1.35f + i);
                dust[i].transform.position = Snap(new Vector3(center.x + x, center.y + (2f * lane - 1f) * halfHeight));
                dust[i].sprite = Frame(volturnusDustFrames, Cycle(elapsed + i * 0.23));
            }

            for (int i = 0; i < embers.Length; i++)
            {
                float progress = Cycle(elapsed * (0.45f + 0.07f * (i % 6)) / (width + 2f) + i * 0.618);
                float lift = Cycle(elapsed * 0.05 + i * 0.317);
                float x = Mathf.Lerp(width * 0.5f + 1f, -width * 0.5f - 1f, progress);
                float y = Mathf.Lerp(0.1f, 0.97f, lift) * halfHeight;
                embers[i].transform.position = Snap(new Vector3(center.x + x, center.y + y));
                embers[i].color = new Color(1f, 0.48f + (i % 3) * 0.10f, 0.19f,
                    (0.35f + (i % 4) * 0.12f) * Mathf.Sin(lift * Mathf.PI));
            }
        }

        private void BuildPool()
        {
            pool = new GameObject("Cannae Atmosphere Pool") { hideFlags = HideFlags.DontSave };
            pool.transform.SetParent(transform, false);

            plumes = oppidumSmokeFrames.Length > 0 ? new SpriteRenderer[smokeAnchors.Length] : Array.Empty<SpriteRenderer>();
            for (int i = 0; i < plumes.Length; i++)
            {
                if (!smokeAnchors[i])
                    continue;

                plumes[i] = Effect($"Oppidum Smoke {i + 1}", "BG3", 2, oppidumSmokeFrames[0]);
                plumes[i].transform.localScale = smokeAnchors[i].localScale;
            }

            dust = volturnusDustFrames.Length > 0 ? new SpriteRenderer[DustCount] : Array.Empty<SpriteRenderer>();
            for (int i = 0; i < dust.Length; i++)
            {
                dust[i] = Effect($"Volturnus Dust {i + 1}", "PlayFront", 16, volturnusDustFrames[0]);
                dust[i].color = new Color(1f, 0.81f, 0.72f, DustAlpha);
            }

            embers = pixelSprite ? new SpriteRenderer[EmberCount] : Array.Empty<SpriteRenderer>();
            for (int i = 0; i < embers.Length; i++)
            {
                embers[i] = Effect($"Sky Ember {i + 1}", "Sky", 1, pixelSprite);
                float size = (i % 5 == 0 ? 2f : 1f) / 16f;
                Vector2 pixelBounds = pixelSprite.bounds.size;
                embers[i].transform.localScale = new Vector3(size / pixelBounds.x, size / pixelBounds.y, 1f);
            }
        }

        private SpriteRenderer Effect(string effectName, string layer, int order, Sprite sprite)
        {
            var item = new GameObject(effectName) { hideFlags = HideFlags.DontSave };
            item.transform.SetParent(pool.transform, false);
            var renderer = item.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sortingLayerName = layer;
            renderer.sortingOrder = order;
            if (unlitMaterial)
                renderer.sharedMaterial = unlitMaterial;
            return renderer;
        }

        private void OnDisable() => ReleasePool();

        private void OnDestroy() => ReleasePool();

        private void ReleasePool()
        {
            if (!pool)
                return;

            pool.SetActive(false);
            if (Application.IsPlaying(gameObject))
                Destroy(pool);
            else
                DestroyImmediate(pool);
            pool = null;
            plumes = null;
            dust = null;
            embers = null;
            elapsed = 0d;
        }

        private static float Cycle(double time) => (float)(time - Math.Floor(time));

        private static Sprite Frame(Sprite[] frames, float phase) =>
            frames[Mathf.Min((int)(phase * frames.Length), frames.Length - 1)];

        private static Vector3 Snap(Vector3 value) => new Vector3(
            Mathf.Round(value.x * 16f) / 16f, Mathf.Round(value.y * 16f) / 16f, value.z);
    }
}
