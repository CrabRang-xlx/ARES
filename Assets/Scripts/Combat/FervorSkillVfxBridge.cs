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

        private HeroVitalsAndFervor hero;
        private Collider2D heroCollider;
        private FervorSkillData linebreaker;

        private void Awake()
        {
            hero = GetComponent<HeroVitalsAndFervor>();
            heroCollider = GetComponent<Collider2D>();
            linebreaker = GameDataLoader.LoadAll().GetFervorSkill("skill_duanzhen");
        }

        private void OnEnable() => hero.OnLinebreakerTriggered += SpawnLinebreaker;

        private void OnDisable() => hero.OnLinebreakerTriggered -= SpawnLinebreaker;

        private void SpawnLinebreaker(Vector3 origin, bool facingRight, DamagePayload payload,
            float travelUnits, float shockwaveStrength)
        {
            if (heroCollider && heroCollider.enabled)
                origin.y = heroCollider.bounds.min.y;

            var wave = linebreakerPrefab ? Instantiate(linebreakerPrefab) :
                new GameObject("Linebreaker Shockwave").AddComponent<LinebreakerShockwave>();
            if (wave.gameObject.scene != gameObject.scene)
                SceneManager.MoveGameObjectToScene(wave.gameObject, gameObject.scene);

            wave.Launch(origin, facingRight, payload, travelUnits, shockwaveStrength, linebreaker);
        }
    }
}
