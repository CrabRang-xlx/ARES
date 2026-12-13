using System.Collections.Generic;
using EpochOfWar.Core;
using EpochOfWar.Player;
using UnityEngine;

namespace EpochOfWar.Combat
{
    [DisallowMultipleComponent]
    public sealed class CombatFeedbackDirector : MonoBehaviour
    {
        private sealed class Burst
        {
            public SpriteRenderer Renderer;
            public Sprite[] Frames;
            public Transform Follow;
            public Vector3 Offset;
            public float Started;
            public Color Tint;
            public float Seconds;
            public bool Loop;
        }

        private sealed class Popup
        {
            public TextMesh Text;
            public Vector3 Origin;
            public Color Color;
            public float Age;
        }

        private readonly List<Burst> bursts = new List<Burst>();
        private readonly List<Popup> popups = new List<Popup>();
        private readonly List<HeroArrowProjectile> arrows = new List<HeroArrowProjectile>();
        private AudioSource audioSource;
        private HeroVitalsAndFervor hero;
        private FervorSkillVfxBridge vfx;
        private static Sprite pixel;
        private static Font font;

        internal static Font CombatFont
        {
            get
            {
                if (!font)
                {
                    font = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei", "PingFang SC", "Noto Sans CJK SC", "Arial" }, 28);
                    if (!font)
                        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                }
                return font;
            }
        }

        internal static Sprite Pixel
        {
            get
            {
                if (!pixel)
                {
                    pixel = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1),
                        new Vector2(0.5f, 0.5f), 16f, 0, SpriteMeshType.FullRect);
                    pixel.hideFlags = HideFlags.HideAndDontSave;
                }
                return pixel;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install() => CombatEventBus.OnHeroReady += EnsureOnHero;

        private static void EnsureOnHero(GameObject target)
        {
            if (!target.TryGetComponent<CombatFeedbackDirector>(out _))
                target.AddComponent<CombatFeedbackDirector>();
        }

        private void Awake()
        {
            hero = GetComponent<HeroVitalsAndFervor>();
            audioSource = GetComponent<AudioSource>();
            if (!audioSource)
                audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            audioSource.spatialBlend = 0f;
        }

        private void Start()
        {
            if (!FindAnyObjectByType<AudioListener>() && Camera.main)
                Camera.main.gameObject.AddComponent<AudioListener>();
        }

        private void OnEnable()
        {
            CombatEventBus.OnPlayerImpact += ShowImpact;
            CombatEventBus.OnHeroHurt += HeroHurt;
            CombatEventBus.OnHeroDied += HeroDied;
            CombatEventBus.OnCombatSound += Play;
            CombatEventBus.OnFervorSkillCast += SkillCast;
            CombatEventBus.OnBrazierIgnited += BrazierIgnited;
            CombatEventBus.OnQuiverPickedUp += QuiverPickedUp;
            CombatEventBus.OnHealAmount += ShowHeal;
            CombatEventBus.OnHeroArrowReleased += LaunchArrow;
            if (hero)
                hero.OnOutOfArrows += OutOfArrows;
        }

        private void OnDisable()
        {
            CombatEventBus.OnPlayerImpact -= ShowImpact;
            CombatEventBus.OnHeroHurt -= HeroHurt;
            CombatEventBus.OnHeroDied -= HeroDied;
            CombatEventBus.OnCombatSound -= Play;
            CombatEventBus.OnFervorSkillCast -= SkillCast;
            CombatEventBus.OnBrazierIgnited -= BrazierIgnited;
            CombatEventBus.OnQuiverPickedUp -= QuiverPickedUp;
            CombatEventBus.OnHealAmount -= ShowHeal;
            CombatEventBus.OnHeroArrowReleased -= LaunchArrow;
            if (hero)
                hero.OnOutOfArrows -= OutOfArrows;
            foreach (Burst burst in bursts)
                burst.Renderer.gameObject.SetActive(false);
            foreach (Popup popup in popups)
                popup.Text.gameObject.SetActive(false);
            foreach (HeroArrowProjectile arrow in arrows)
                arrow.gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            foreach (HeroArrowProjectile arrow in arrows)
            {
                if (!arrow)
                    continue;
                if (Application.isPlaying)
                    Destroy(arrow.gameObject);
                else
                    DestroyImmediate(arrow.gameObject);
            }
        }

        private void LaunchArrow(GameObject source, Vector3 position, float sign, WeaponData weapon, Sprite[] frames)
        {
            if (!hero || source != hero.gameObject || weapon == null)
                return;

            HeroArrowProjectile arrow = arrows.Find(item => !item.gameObject.activeSelf);
            if (!arrow)
            {
                SpriteRenderer renderer = GetComponent<HeroAnimatorDriver>()?.targetRenderer;
                arrow = HeroArrowProjectile.Create(gameObject.scene, renderer);
                arrows.Add(arrow);
            }
            arrow.Launch(position, sign, weapon, hero, frames);
        }

        private void Update()
        {
            float now = Time.unscaledTime;
            foreach (Burst burst in bursts)
            {
                if (!burst.Renderer.gameObject.activeSelf)
                    continue;

                float progress = (now - burst.Started) / burst.Seconds;
                if (progress >= 1f && !burst.Loop)
                {
                    burst.Renderer.gameObject.SetActive(false);
                    continue;
                }

                burst.Renderer.transform.position = Snap(burst.Follow ? burst.Follow.position + burst.Offset : burst.Offset);
                SetBurstFrame(burst, Mathf.Repeat(progress, 1f));
            }

            foreach (Popup popup in popups)
            {
                if (!popup.Text.gameObject.activeSelf)
                    continue;
                popup.Age += Time.unscaledDeltaTime;
                if (popup.Age >= 0.85f)
                {
                    popup.Text.gameObject.SetActive(false);
                    continue;
                }

                popup.Text.transform.position = Snap(popup.Origin + Vector3.up * (popup.Age * 1.55f));
                Color tint = popup.Color;
                tint.a *= 1f - Mathf.InverseLerp(0.45f, 0.85f, popup.Age);
                popup.Text.color = tint;
            }
        }

        private static Vector3 Snap(Vector3 p) => new Vector3(Mathf.Round(p.x * 16f) / 16f,
            Mathf.Round(p.y * 16f) / 16f, p.z);

        private void ShowImpact(Vector3 position, Vector2 direction, DamageResult result, bool heavy)
        {
            if (!vfx)
                TryGetComponent(out vfx);
            bool block = result.BlockedByShield;
            Color tint = block ? new Color(0.81f, 0.93f, 1f) :
                heavy ? new Color(1f, 0.72f, 0.26f) : new Color(1f, 0.91f, 0.76f);
            SpawnBurst(block ? vfx?.ShieldClangFrames : vfx?.HitSparkFrames, position, 0.25f,
                heavy ? 1.25f : 0.9f, tint, direction.x < 0f);
            ShowPopup(block ? "格挡!" : "-" + result.DamageDealt, position + Vector3.up * 0.5f,
                tint, heavy ? 0.92f : 0.67f);
            Play(block ? CombatSound.ShieldClang : heavy ? CombatSound.HitHeavy : CombatSound.HitFlesh);
        }

        private void HeroHurt(Vector2 direction, int amount)
        {
            if (!hero || hero.IsAlive)
                Play(CombatSound.HeroHurt);
            ShowPopup("-" + amount, transform.position + Vector3.up * 2.4f, new Color(1f, 0.33f, 0.31f), 0.8f);
        }

        private void HeroDied() => Play(CombatSound.HeroDeath);
        private void ShowHeal(int amount, Vector3 position) => ShowPopup("+" + amount, position,
            new Color(0.72f, 1f, 0.49f), 0.85f);
        private void OutOfArrows() => CombatEventBus.RaiseToast("箭矢已耗尽 · 寻找关卡箭篓补给");
        private void BrazierIgnited(Vector3 position) => Play(CombatSound.BrazierIgnite);

        private void QuiverPickedUp(Vector3 position, int amount)
        {
            Play(CombatSound.QuiverPickup);
            ShowPopup("+" + amount + " 箭", position, new Color(1f, 0.76f, 0.33f), 0.75f);
        }

        private void SkillCast(string id, int spent)
        {
            switch (id)
            {
                case "skill_zhishang": Play(CombatSound.SkillHeal); break;
                case "skill_cuihuo": Play(CombatSound.SkillEnchant); break;
                case "skill_duanzhen": Play(CombatSound.SkillLinebreaker); break;
                case "skill_zhanyu": Play(CombatSound.SkillAresEdict); break;
                case "skill_ranged_shot": Play(CombatSound.NavalHorn); break;
            }
        }

        private void Play(CombatSound sound)
        {
            if (!audioSource || !Application.isPlaying)
                return;

            AudioClip clip = ProceduralCombatAudio.GetClip(sound);
            if (!clip)
                return;

            // Leave headroom for swing, contact and skill cues playing together.
            float volume = sound switch
            {
                CombatSound.SwingLight => 0.25f,
                CombatSound.SwingHeavy => 0.34f,
                CombatSound.HitFlesh => 0.38f,
                CombatSound.HitHeavy => 0.47f,
                CombatSound.ShieldClang => 0.42f,
                CombatSound.BowRelease => 0.36f,
                CombatSound.NavalHorn => 0.43f,
                CombatSound.HeroHurt => 0.45f,
                CombatSound.HeroDeath => 0.48f,
                CombatSound.BrazierIgnite => 0.36f,
                CombatSound.QuiverPickup => 0.30f,
                CombatSound.SkillHeal => 0.34f,
                CombatSound.SkillEnchant => 0.37f,
                CombatSound.SkillLinebreaker => 0.44f,
                CombatSound.SkillAresEdict => 0.49f,
                _ => 0.35f
            };
            audioSource.pitch = Random.Range(0.94f, 1.06f);
            audioSource.PlayOneShot(clip, volume);
        }

        private void ShowPopup(string message, Vector3 position, Color color, float size)
        {
            Popup popup = popups.Find(item => !item.Text.gameObject.activeSelf);
            if (popup == null)
            {
                var go = new GameObject("Combat Popup");
                go.transform.SetParent(transform, false);
                var label = go.AddComponent<TextMesh>();
                label.font = CombatFont;
                label.fontSize = 32;
                label.anchor = TextAnchor.MiddleCenter;
                label.alignment = TextAlignment.Center;
                var renderer = go.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = label.font.material;
                renderer.sortingLayerName = "PlayFront";
                renderer.sortingOrder = 32;
                popup = new Popup { Text = label };
                popups.Add(popup);
            }

            popup.Age = 0f;
            popup.Origin = position;
            popup.Color = color;
            popup.Text.text = message;
            popup.Text.color = color;
            popup.Text.characterSize = size / 6f;
            popup.Text.transform.position = Snap(position);
            popup.Text.gameObject.SetActive(true);
        }

        internal SpriteRenderer SpawnBurst(Sprite[] frames, Vector3 position, float duration, float scale, Color tint,
            bool flip = false, Transform follow = null, bool loop = false)
        {
            Burst burst = bursts.Find(item => !item.Renderer.gameObject.activeSelf);
            if (burst == null)
            {
                var go = new GameObject("Combat Burst");
                go.transform.SetParent(transform, false);
                SpriteRenderer renderer = go.AddComponent<SpriteRenderer>();
                renderer.sortingLayerName = "PlayFront";
                renderer.sortingOrder = 25;
                burst = new Burst { Renderer = renderer };
                bursts.Add(burst);
            }

            burst.Frames = frames;
            burst.Follow = follow;
            burst.Offset = follow ? position - follow.position : position;
            burst.Started = Time.unscaledTime;
            burst.Seconds = Mathf.Max(0.02f, duration);
            burst.Loop = loop;
            burst.Tint = tint;
            burst.Renderer.color = tint;
            burst.Renderer.flipX = flip;
            burst.Renderer.transform.position = Snap(position);
            bool authored = frames is { Length: > 0 };
            burst.Renderer.transform.localScale = authored ? Vector3.one * scale : new Vector3(10f, 3f, 1f) * scale;
            burst.Renderer.transform.localRotation = authored ? Quaternion.identity : Quaternion.Euler(0f, 0f, flip ? -36f : 36f);
            SetBurstFrame(burst, 0f);
            burst.Renderer.gameObject.SetActive(true);
            return burst.Renderer;
        }

        private static void SetBurstFrame(Burst burst, float progress)
        {
            if (burst.Frames is { Length: > 0 })
            {
                burst.Renderer.sprite = burst.Frames[Mathf.Min(burst.Frames.Length - 1, (int)(progress * burst.Frames.Length))];
            }
            else
            {
                burst.Renderer.sprite = Pixel;
                Color tint = burst.Tint;
                tint.a *= 1f - progress;
                burst.Tint = tint;
            burst.Renderer.color = tint;
            }
        }
    }
}
