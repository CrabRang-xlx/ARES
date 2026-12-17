#nullable disable

using EpochOfWar.Core;
using EpochOfWar.Player;
using UnityEngine;

namespace EpochOfWar.Combat.AcreV2
{
    /// <summary>
    /// M2 Acre Charred One-Way Drop Plank: Intact -> Warning(0.60s shake) -> Collapsing -> Broken -> Intact(6.0s).
    /// Supports S+Space drop-through via Layer 10 PlatformEffector2D.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class AcreCharredDropPlank : MonoBehaviour
    {
        [SerializeField] private BoxCollider2D plankCollider;
        [SerializeField] private SpriteRenderer plankRenderer;
        [SerializeField] private float warningSec = 0.60f;
        [SerializeField] private float respawnSec = 6.00f;

        private int state; // 0=Intact, 1=Warning, 2=Broken
        private float timer;
        private Vector3 restLocalPos;

        public int State => state;
        public bool IsSolid => plankCollider && plankCollider.enabled;

        private void Awake()
        {
            if (!plankCollider) plankCollider = GetComponent<BoxCollider2D>();
            if (!plankRenderer) plankRenderer = GetComponent<SpriteRenderer>();
            restLocalPos = plankRenderer && plankRenderer.transform != transform ? plankRenderer.transform.localPosition : transform.localPosition;
        }

        private void OnEnable() => CombatEventBus.OnHeroRespawned += HandleRespawn;

        private void OnDisable() => CombatEventBus.OnHeroRespawned -= HandleRespawn;

        private void HandleRespawn(string checkpointId, Vector3 pos) => RestoreImmediate();

        public void RestoreImmediate()
        {
            state = 0;
            timer = 0f;
            if (plankRenderer && plankRenderer.transform != transform)
                plankRenderer.transform.localPosition = restLocalPos;
            else
                transform.localPosition = restLocalPos;
            if (plankCollider) plankCollider.enabled = true;
            if (plankRenderer)
            {
                plankRenderer.enabled = true;
                plankRenderer.color = Color.white;
            }
        }

        public void Configure(BoxCollider2D col, SpriteRenderer sr, float warn = 0.60f, float respawn = 6.0f)
        {
            plankCollider = col;
            plankRenderer = sr;
            warningSec = warn;
            respawnSec = respawn;
            restLocalPos = plankRenderer && plankRenderer.transform != transform ? plankRenderer.transform.localPosition : transform.localPosition;
        }

        public void TriggerWarning()
        {
            if (state != 0) return;
            state = 1;
            timer = EpochOfWar.Core.GameDataLoader.BalancePreview ? AcreV2RulesData.Load().trialWarning : warningSec;
        }

        private void Update() => StepPlank(Time.deltaTime);

        public void StepPlank(float dt)
        {
            if (dt <= 0f || state == 0) return;
            timer -= dt;
            if (state == 1)
            {
                float jitter = Mathf.Sin(timer * 65f) * 0.10f;
                if (plankRenderer && plankRenderer.transform != transform)
                    plankRenderer.transform.localPosition = restLocalPos + new Vector3(jitter, -0.04f, 0f);
                else
                    transform.localPosition = restLocalPos + new Vector3(jitter, 0f, 0f);
                if (plankRenderer)
                {
                    float flash = 0.5f + 0.5f * Mathf.Sin(timer * 42f);
                    plankRenderer.color = Color.Lerp(Color.white, new Color(1f, 0.58f, 0.34f, 1f), flash * 0.72f);
                }
                if (timer <= 0f)
                {
                    state = 2;
                    timer = respawnSec;
                    if (plankRenderer && plankRenderer.transform != transform)
                        plankRenderer.transform.localPosition = restLocalPos;
                    else
                        transform.localPosition = restLocalPos;
                    if (plankCollider) plankCollider.enabled = false;
                    if (plankRenderer)
                    {
                        plankRenderer.enabled = false;
                        plankRenderer.color = Color.white;
                    }
                    EncounterSignalBus.Publish(new EncounterSignal("acre.plank_snap", transform.position, 2.5f, gameObject));
                }
            }
            else if (state == 2 && timer <= 0f)
            {
                RestoreImmediate();
            }
        }

        private void OnCollisionStay2D(Collision2D collision)
        {
            if (state == 0 && collision.collider && collision.collider.GetComponentInParent<HeroMovementController>() != null)
                TriggerWarning();
        }
    }
}
