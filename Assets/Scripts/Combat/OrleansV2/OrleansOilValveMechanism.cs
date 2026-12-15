#nullable disable

using EpochOfWar.Core;
using UnityEngine;

namespace EpochOfWar.Combat.OrleansV2
{
    [DisallowMultipleComponent]
    public sealed class OrleansOilValveMechanism : MonoBehaviour, IInteractiveMechanism
    {
        [SerializeField] private BoilingOilSpoutHazard linkedSpout;
        [SerializeField] private SpriteRenderer wheelRenderer;
        [SerializeField] private float arenaRearmSeconds = 14f;

        private bool triggered;
        private float rearmTimer;
        private Quaternion initialWheelRotation;
        private bool rotationCaptured;

        public WeakPointTag MechanismTag => WeakPointTag.OilValve;
        public bool IsTriggered => triggered;

        public void Configure(BoilingOilSpoutHazard spout, SpriteRenderer wheel = null)
        {
            linkedSpout = spout;
            wheelRenderer = wheel ? wheel : GetComponent<SpriteRenderer>();
            CaptureInitialRotation();
        }

        private void Awake() => CaptureInitialRotation();

        private void OnEnable() => CombatEventBus.OnHeroRespawned += OnHeroRespawned;

        private void OnDisable() => CombatEventBus.OnHeroRespawned -= OnHeroRespawned;

        private void CaptureInitialRotation()
        {
            if (rotationCaptured || !wheelRenderer)
                return;
            initialWheelRotation = wheelRenderer.transform.localRotation;
            rotationCaptured = true;
        }

        private void Update()
        {
            if (!triggered || linkedSpout || rearmTimer <= 0f)
                return;
            rearmTimer -= Time.deltaTime;
            if (rearmTimer <= 0f)
                ResetValve();
        }

        private void OnHeroRespawned(string checkpointId, Vector3 pos)
        {
            if (!linkedSpout && triggered)
                ResetValve();
        }

        public void ResetValve()
        {
            triggered = false;
            rearmTimer = 0f;
            if (wheelRenderer)
            {
                if (rotationCaptured)
                    wheelRenderer.transform.localRotation = initialWheelRotation;
                wheelRenderer.color = Color.white;
            }
        }

        public bool CanTrigger(MechanismTriggerKind trigger) =>
            !triggered && trigger is MechanismTriggerKind.CrossbowShot or MechanismTriggerKind.WarhammerSlam
                or MechanismTriggerKind.HeavyMelee or MechanismTriggerKind.ExplosionBlast;

        public bool TriggerMechanism(MechanismTriggerKind trigger, Vector2 hitPoint, Vector2 direction, GameObject instigator)
        {
            if (!CanTrigger(trigger))
                return false;

            CaptureInitialRotation();
            triggered = true;
            if (wheelRenderer)
            {
                wheelRenderer.transform.Rotate(0f, 0f, -90f);
                wheelRenderer.color = new Color(0.55f, 0.62f, 0.72f, 1f);
            }
            if (linkedSpout)
            {
                linkedSpout.DivertOntoDefenders(instigator);
            }
            else
            {
                rearmTimer = Mathf.Max(4f, arenaRearmSeconds);
                EncounterSignalBus.Publish(new EncounterSignal("orleans.oil_valve_divert", transform.position, 22f, instigator, "arena_valve"));
            }
            return true;
        }
    }
}
