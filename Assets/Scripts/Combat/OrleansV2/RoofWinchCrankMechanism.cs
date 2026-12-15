#nullable disable

using EpochOfWar.Core;
using UnityEngine;

namespace EpochOfWar.Combat.OrleansV2
{
    [DisallowMultipleComponent]
    public sealed class RoofWinchCrankMechanism : MonoBehaviour, IInteractiveMechanism
    {
        [SerializeField] private Transform heroTransform;
        [SerializeField] private Transform portcullisGate;
        [SerializeField] private float windDurationSec = 2.2f;
        [SerializeField] private float gateLiftUnits = 4.6f;

        private Vector3 gateClosedPos;
        private float progress;
        private bool opened;
        private bool bonusVolleyFired;

        public WeakPointTag MechanismTag => WeakPointTag.ChainAnchor;
        public float Progress => progress;
        public bool IsOpened => opened;

        public void Configure(Transform hero, Transform gate, float duration = 2.2f, float lift = 4.6f)
        {
            heroTransform = hero;
            portcullisGate = gate;
            windDurationSec = Mathf.Max(0.4f, duration);
            gateLiftUnits = Mathf.Max(2f, lift);
            if (portcullisGate)
                gateClosedPos = portcullisGate.position;
        }

        private void Awake()
        {
            if (portcullisGate)
                gateClosedPos = portcullisGate.position;
        }

        private void Update() => StepCrank(Time.deltaTime);

        public void StepCrank(float dt)
        {
            if (opened || dt <= 0f || !heroTransform)
                return;

            float winchDist = Vector2.Distance(heroTransform.position, transform.position);
            float gateDist = portcullisGate ? Mathf.Abs(heroTransform.position.x - portcullisGate.position.x) : float.MaxValue;
            // L17: Smooth auto-open as hero approaches the open-looking archway OR winds the roof winch (zero invisible wall!)
            if (gateDist <= 6.5f)
            {
                if (portcullisGate && portcullisGate.TryGetComponent(out Collider2D col))
                    col.enabled = false;
                progress = Mathf.Clamp01(progress + dt / 0.55f);
                ApplyGatePosition();
                if (progress >= 1f)
                    CompleteOpen();
                return;
            }
            if (winchDist <= 2.4f)
            {
                progress = Mathf.Clamp01(progress + dt / windDurationSec);
                ApplyGatePosition();
                if (progress >= 1f)
                {
                    FireTowerTacticalSalvo();
                    CompleteOpen();
                }
            }
        }

        public bool CanTrigger(MechanismTriggerKind trigger) => !opened || !bonusVolleyFired;

        public bool TriggerMechanism(MechanismTriggerKind trigger, Vector2 hitPoint, Vector2 direction, GameObject instigator)
        {
            if (opened && bonusVolleyFired)
                return false;
            FireTowerTacticalSalvo();
            if (!opened)
            {
                progress = Mathf.Clamp01(progress + 0.55f);
                ApplyGatePosition();
                if (progress >= 1f)
                    CompleteOpen();
            }
            return true;
        }

        private void FireTowerTacticalSalvo()
        {
            if (bonusVolleyFired)
                return;
            bonusVolleyFired = true;
            Vector2 origin = transform.position;
            Vector2 target = new Vector2(transform.position.x + 18f, 0.5f);
            NavalArcherVolleyBus.RequestVolley(origin, true, target, gameObject, "wep_e2_arbalest",
                explicitElevation: true, scheduledWave: true);
        }

        private void ApplyGatePosition()
        {
            if (portcullisGate)
                portcullisGate.position = gateClosedPos + new Vector3(0f, progress * gateLiftUnits, 0f);
        }

        private void CompleteOpen()
        {
            if (opened)
                return;
            opened = true;
            progress = 1f;
            ApplyGatePosition();
            if (portcullisGate && portcullisGate.TryGetComponent(out Collider2D col))
                col.enabled = false;
            WaterShockwaveBus.EmitShockwave(transform.position.x, 6.8f, 0.85f);
            EncounterSignalBus.Publish(new EncounterSignal("theater.milestone", transform.position, 0f, gameObject, "orleans_sluice_opened"));
        }
    }
}
