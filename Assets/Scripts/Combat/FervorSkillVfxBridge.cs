#nullable disable

using EpochOfWar.Core;
using EpochOfWar.Player;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace EpochOfWar.Combat
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(HeroVitalsAndFervor))]
    public sealed class FervorSkillVfxBridge : MonoBehaviour
    {
        [SerializeField] private LinebreakerShockwave linebreakerPrefab;
        [SerializeField] private Sprite[] healStaunchFrames;
        [SerializeField] private Sprite[] temperFlameFrames;
        [SerializeField] private Sprite[] linebreakerFrames;
        [SerializeField] private Sprite[] aresEdictFrames;
        [SerializeField] private Sprite[] brazierIgniteFrames;
        [SerializeField] private Sprite[] hitSparkFrames;
        [SerializeField] private Sprite[] shieldClangFrames;

        private HeroVitalsAndFervor hero;
        private Collider2D heroCollider;
        private FervorSkillData linebreaker;
        private FervorSkillData heal;
        private FervorSkillData edict;
        private CombatFeedbackDirector feedback;
        private SpriteRenderer healChannel;
        private SpriteRenderer enchantAura;

        internal Sprite[] HitSparkFrames => hitSparkFrames;
        internal Sprite[] ShieldClangFrames => shieldClangFrames;
        public string LastSkillId { get; private set; }

        private void Awake()
        {
            hero = GetComponent<HeroVitalsAndFervor>();
            heroCollider = GetComponent<Collider2D>();
            var data = GameDataLoader.LoadAll();
            linebreaker = data.GetFervorSkill("skill_duanzhen");
            heal = data.GetFervorSkill("skill_zhishang");
            edict = data.GetFervorSkill("skill_zhanyu");
        }

        private void OnEnable()
        {
            if (!hero)
                Awake();
            hero.OnLinebreakerTriggered += SpawnLinebreaker;
            CombatEventBus.OnFervorSkillCast += OnSkillCast;
            CombatEventBus.OnBrazierIgnited += OnBrazierIgnited;
        }

        private void OnDisable()
        {
            if (hero)
                hero.OnLinebreakerTriggered -= SpawnLinebreaker;
            CombatEventBus.OnFervorSkillCast -= OnSkillCast;
            CombatEventBus.OnBrazierIgnited -= OnBrazierIgnited;
            StopEffect(ref healChannel);
            StopEffect(ref enchantAura);
        }

        private void Update()
        {
            if (!hero.IsHealChannelActive)
                StopEffect(ref healChannel);
            if (!hero.Fervor.IsEnchantActive)
                StopEffect(ref enchantAura);
        }

        private static void StopEffect(ref SpriteRenderer renderer)
        {
            if (renderer)
                renderer.gameObject.SetActive(false);
            renderer = null;
        }

        private void OnSkillCast(string skillId, int spent)
        {
            LastSkillId = skillId;
            if (!feedback)
                feedback = GetComponent<CombatFeedbackDirector>();
            if (!feedback)
                return;

            Vector3 feet = transform.position;
            if (heroCollider && heroCollider.enabled)
                feet.y = heroCollider.bounds.min.y;

            switch (skillId)
            {
                case "skill_zhishang":
                    StopEffect(ref healChannel);
                    healChannel = feedback.SpawnBurst(healStaunchFrames, feet, Mathf.Max(0.3f, heal.castTimeSec),
                        1f, new Color(1f, 0.93f, 0.66f), follow: transform, loop: true);
                    break;
                case "skill_cuihuo":
                    StopEffect(ref enchantAura);
                    feedback.SpawnBurst(temperFlameFrames, feet, 0.55f, 1.2f, Color.white, follow: transform);
                    enchantAura = feedback.SpawnBurst(temperFlameFrames, feet, 0.74f, 0.85f,
                        new Color(1f, 0.72f, 0.42f, 0.52f), follow: transform, loop: true);
                    break;
                case "skill_zhanyu":
                    float duration = Mathf.Max(0.85f, edict.skyDarkenDurationSec);
                    feedback.SpawnBurst(aresEdictFrames, feet, duration, 1.7f, Color.white);
                    for (int side = -1; side <= 1; side += 2)
                        feedback.SpawnBurst(temperFlameFrames, feet + Vector3.right * (side * 4.4f),
                            duration, 2.5f, new Color(1f, 0.47f, 0.34f), flip: side < 0);
                    break;
            }
        }

        private void OnBrazierIgnited(Vector3 position)
        {
            if (!feedback)
                feedback = GetComponent<CombatFeedbackDirector>();
            if (feedback)
                feedback.SpawnBurst(brazierIgniteFrames, position, 0.75f, 1.2f, Color.white);
        }

        private void SpawnLinebreaker(Vector3 origin, bool facingRight, DamagePayload payload,
            float travelUnits, float shockwaveStrength)
        {
            if (heroCollider && heroCollider.enabled)
                origin.y = heroCollider.bounds.min.y;

            var wave = linebreakerPrefab ? Instantiate(linebreakerPrefab) :
                new GameObject("Linebreaker Shockwave").AddComponent<LinebreakerShockwave>();
            if (wave.gameObject.scene != gameObject.scene)
                SceneManager.MoveGameObjectToScene(wave.gameObject, gameObject.scene);

            wave.Launch(origin, facingRight, payload, travelUnits, shockwaveStrength, linebreaker, linebreakerFrames);
        }
    }
}
