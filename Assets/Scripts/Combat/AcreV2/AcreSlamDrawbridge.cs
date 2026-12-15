#nullable disable

using EpochOfWar.Core;
using UnityEngine;

namespace EpochOfWar.Combat.AcreV2
{
    /// <summary>
    /// M4 Acre High-Altitude Slam Drawbridge: seals the un-jumpable 10.0u gap (x=184..194, y=20.1).
    /// Raised -> Cutting(0.40s smooth hinge rotation) -> Down (solid Layer 10 bridge enabled).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class AcreSlamDrawbridge : MonoBehaviour, IInteractiveMechanism
    {
        [SerializeField] private Transform bridgePivot;
        [SerializeField] private BoxCollider2D bridgeDeckCollider;
        [SerializeField] private BoxCollider2D raisedBarrierCollider;
        [SerializeField] private GameObject chainVisual;
        [SerializeField] private float lowerDurationSec = 0.40f;

        private int state; // 0=Raised, 1=Cutting, 2=Down
        private float elapsed;

        public WeakPointTag MechanismTag => WeakPointTag.ChainAnchor;
        public int State => state;
        public bool IsDown => state == 2;
        public bool IsDeckSolid => bridgeDeckCollider && bridgeDeckCollider.enabled;

        public void Configure(Transform pivot, BoxCollider2D deckCol, GameObject chain, float lowerSec = 0.40f, BoxCollider2D barrierCol = null)
        {
            bridgePivot = pivot;
            bridgeDeckCollider = deckCol;
            raisedBarrierCollider = barrierCol;
            chainVisual = chain;
            lowerDurationSec = Mathf.Max(0.1f, lowerSec);
            if (bridgeDeckCollider) bridgeDeckCollider.enabled = false;
            if (raisedBarrierCollider) raisedBarrierCollider.enabled = true;
            if (bridgePivot)
            {
                bridgePivot.localRotation = Quaternion.Euler(0f, 0f, 88f);
                bridgePivot.gameObject.SetActive(true);
            }
        }

        public bool CanTrigger(MechanismTriggerKind trigger)
        {
            return state == 0 && trigger is MechanismTriggerKind.CrossbowShot or MechanismTriggerKind.WarhammerSlam
                or MechanismTriggerKind.HeavyMelee or MechanismTriggerKind.ExplosionBlast;
        }

        public bool TriggerMechanism(MechanismTriggerKind trigger, Vector2 hitPoint, Vector2 direction, GameObject instigator)
        {
            if (!CanTrigger(trigger))
                return false;
            state = 1;
            elapsed = 0f;
            if (chainVisual) chainVisual.SetActive(false);
            if (raisedBarrierCollider) raisedBarrierCollider.enabled = false;
            if (bridgePivot) bridgePivot.gameObject.SetActive(true);
            EncounterSignalBus.Publish(new EncounterSignal("acre.drawbridge_latch", transform.position, 4f, instigator));
            return true;
        }

        private void Update() => StepBridge(Time.deltaTime);

        public void StepBridge(float dt)
        {
            if (dt <= 0f || state != 1)
                return;
            elapsed += dt;
            float t = Mathf.Clamp01(elapsed / Mathf.Max(0.05f, lowerDurationSec));
            if (bridgePivot)
                bridgePivot.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(88f, 0f, t * t));
            if (t >= 1f)
            {
                state = 2;
                if (bridgeDeckCollider) bridgeDeckCollider.enabled = true;
                WaterShockwaveBus.RaiseHeavyImpact(0.4f, Vector2.down);
                EncounterSignalBus.Publish(new EncounterSignal("acre.drawbridge_down", transform.position, 5f, gameObject));
            }
        }
    }
}
