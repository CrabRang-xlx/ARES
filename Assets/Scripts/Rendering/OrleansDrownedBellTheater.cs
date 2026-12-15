#nullable disable

using System;
using EpochOfWar.Core;
using UnityEngine;

namespace EpochOfWar.Rendering
{
    /// <summary>
    /// 《河下安魂》 Orléans V2 Signature Bottom Theater (replacing copy-pasted ships!).
    /// Coordinates half-submerged Drowned Cathedral Bells in the glassy black Loire mirror:
    /// - Emits rhythmic low-amplitude rain-current ripples
    /// - Tolls with bronze shimmer & expanding concentric water shockwaves when foes splash down,
    ///   milestones trigger, or the Hero calls E Fervor Volley!
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class OrleansDrownedBellTheater : MonoBehaviour
    {
        [SerializeField] private Transform[] drownedBells = Array.Empty<Transform>();
        [SerializeField] private float ambientRippleIntervalSec = 2.8f;

        private float nextAmbientRippleAt;
        private float tollElapsed = 99f;
        private const float TollDurationSec = 2.4f;
        private Transform tollingBell;
        private Vector3 tollBasePos;
        private Vector3[] bellRestPositions = Array.Empty<Vector3>();
        private AudioSource bellClangAudio;
        private AudioSource bellHornAudio;
        private AudioClip clangClip;
        private AudioClip hornClip;
        private SpriteRenderer ringRenderer;
        private static Sprite cachedRingSprite;

        public int BellCount => drownedBells != null ? drownedBells.Length : 0;
        public bool IsTolling => tollingBell != null && tollElapsed < TollDurationSec;
        public int TollCount { get; private set; }

        public void ConfigureBells(Transform[] bells)
        {
            drownedBells = bells ?? Array.Empty<Transform>();
            CaptureRestPositions();
        }

        private void Awake() => CaptureRestPositions();

        private void CaptureRestPositions()
        {
            if (drownedBells == null || drownedBells.Length == 0)
            {
                bellRestPositions = Array.Empty<Vector3>();
                return;
            }
            bellRestPositions = new Vector3[drownedBells.Length];
            for (int i = 0; i < drownedBells.Length; i++)
                bellRestPositions[i] = drownedBells[i] ? drownedBells[i].position : Vector3.zero;
        }

        private void OnEnable()
        {
            EncounterSignalBus.OnSignalPublished += HandleSignal;
            NavalArcherVolleyBus.OnVolleyRequested += HandleVolley;
        }

        private void OnDisable()
        {
            EncounterSignalBus.OnSignalPublished -= HandleSignal;
            NavalArcherVolleyBus.OnVolleyRequested -= HandleVolley;
        }

        private void Update()
        {
            StepTheater(Time.deltaTime);
        }

        public void StepTheater(float dt)
        {
            if (drownedBells == null || drownedBells.Length == 0 || dt <= 0f)
                return;

            if (Application.isPlaying && Time.time >= nextAmbientRippleAt)
            {
                nextAmbientRippleAt = Time.time + Mathf.Max(1.0f, ambientRippleIntervalSec);
                int idx = Mathf.FloorToInt(Time.time) % drownedBells.Length;
                if (drownedBells[idx])
                    WaterShockwaveBus.EmitShockwave(drownedBells[idx].position.x, 3.0f, 0.28f);
            }

            if (tollingBell)
            {
                tollElapsed += dt;
                bool active = tollElapsed < TollDurationSec;
                float norm = Mathf.Clamp01(tollElapsed / TollDurationSec);
                float decay = (1f - norm) * (1f - norm);

                if (active)
                {
                    // Visible bronze pendulum rocking + buoyant water heave in the Loire mirror
                    float angleDeg = Mathf.Sin(tollElapsed * 10.5f) * 14f * decay;
                    float heaveY = Mathf.Sin(tollElapsed * 5.6f) * 0.22f * decay;
                    tollingBell.localRotation = Quaternion.Euler(0f, 0f, angleDeg);
                    tollingBell.position = tollBasePos + new Vector3(0f, heaveY, 0f);
                }
                else
                {
                    tollingBell.localRotation = Quaternion.identity;
                    tollingBell.position = tollBasePos;
                }

                if (tollingBell.TryGetComponent(out SpriteRenderer sr))
                {
                    sr.color = active
                        ? Color.Lerp(Color.white, new Color(1f, 0.88f, 0.54f, 1f), (0.5f + 0.5f * Mathf.Sin(tollElapsed * 22f)) * decay)
                        : Color.white;
                }

                if (ringRenderer)
                {
                    float ringT = Mathf.Clamp01(tollElapsed / 1.35f);
                    if (ringT < 1f)
                    {
                        ringRenderer.enabled = true;
                        float s = 1.0f + ringT * 3.4f;
                        ringRenderer.transform.localScale = new Vector3(s, s * 0.42f, 1f);
                        ringRenderer.color = new Color(1f, 0.84f, 0.46f, (1f - ringT) * 0.78f);
                    }
                    else
                    {
                        ringRenderer.enabled = false;
                    }
                }

                if (!active)
                    tollingBell = null;
            }
        }

        public void TollNearestBell(float worldX, float shockRadius = 6.2f, float strength = 0.82f)
        {
            if (drownedBells == null || drownedBells.Length == 0)
                return;

            if (bellRestPositions == null || bellRestPositions.Length != drownedBells.Length)
                CaptureRestPositions();

            Transform best = null;
            int bestIdx = -1;
            float bestDist = float.PositiveInfinity;
            for (int i = 0; i < drownedBells.Length; i++)
            {
                if (!drownedBells[i]) continue;
                float d = Mathf.Abs(drownedBells[i].position.x - worldX);
                if (d < bestDist)
                {
                    bestDist = d;
                    best = drownedBells[i];
                    bestIdx = i;
                }
            }
            if (!best)
                return;

            if (tollingBell && tollingBell != best)
            {
                tollingBell.localRotation = Quaternion.identity;
                tollingBell.position = tollBasePos;
            }
            tollingBell = best;
            tollBasePos = bestIdx >= 0 && bestIdx < bellRestPositions.Length ? bellRestPositions[bestIdx] : best.position;
            tollElapsed = 0f;
            TollCount++;

            WaterShockwaveBus.EmitShockwave(best.position.x, shockRadius, strength);
            SpawnOrResetAcousticRing(best.position + new Vector3(0f, 3.6f, 0f));
            PlayCathedralBellToll();
        }

        private void SpawnOrResetAcousticRing(Vector3 pos)
        {
            if (!ringRenderer)
            {
                var ringGo = new GameObject("DrownedBell_AcousticRing");
                ringGo.transform.SetParent(transform, false);
                ringRenderer = ringGo.AddComponent<SpriteRenderer>();
                ringRenderer.sprite = GetOrCreateRingSprite();
                ringRenderer.sortingLayerName = "PlayFront";
                ringRenderer.sortingOrder = 3;
            }
            ringRenderer.transform.position = pos;
            ringRenderer.transform.localScale = new Vector3(1f, 0.42f, 1f);
            ringRenderer.color = new Color(1f, 0.84f, 0.46f, 0.82f);
            ringRenderer.enabled = true;
        }

        private void PlayCathedralBellToll()
        {
            if (!Application.isPlaying)
                return;
            if (!bellClangAudio)
            {
                var go = new GameObject("DrownedBell_ClangAudio");
                go.transform.SetParent(transform, false);
                bellClangAudio = go.AddComponent<AudioSource>();
                bellClangAudio.playOnAwake = false;
                bellClangAudio.spatialBlend = 0f;
                bellClangAudio.pitch = 0.34f; // Deep cathedral bronze bell strike resonance!
            }
            if (!bellHornAudio)
            {
                var go = new GameObject("DrownedBell_HornAudio");
                go.transform.SetParent(transform, false);
                bellHornAudio = go.AddComponent<AudioSource>();
                bellHornAudio.playOnAwake = false;
                bellHornAudio.spatialBlend = 0f;
                bellHornAudio.pitch = 0.56f;
            }
            if (!clangClip) clangClip = Resources.Load<AudioClip>("Audio/SFX/sfx_shield_clang");
            if (!hornClip) hornClip = Resources.Load<AudioClip>("Audio/SFX/sfx_naval_horn");
            if (clangClip)
                bellClangAudio.PlayOneShot(clangClip, 0.62f);
            if (hornClip)
                bellHornAudio.PlayOneShot(hornClip, 0.24f);
        }

        private static Sprite GetOrCreateRingSprite()
        {
            if (cachedRingSprite)
                return cachedRingSprite;
            const int size = 32;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            var pixels = new Color32[size * size];
            float c = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(c, c));
                    if (d >= 11.5f && d <= 14.2f)
                        pixels[y * size + x] = new Color32(255, 224, 134, 255);
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply();
            cachedRingSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 16f);
            return cachedRingSprite;
        }

        public void ReceiveSignal(in EncounterSignal signal) => HandleSignal(signal);

        private void HandleSignal(EncounterSignal signal)
        {
            if (signal.Kind is "theater.splashdown" or "theater.milestone" or "orleans.explosion")
                TollNearestBell(signal.Position.x, 6.8f, 0.88f);
        }

        private void HandleVolley(NavalVolleyRequest request)
        {
            TollNearestBell(request.Origin.x, 5.4f, 0.68f);
        }
    }
}
