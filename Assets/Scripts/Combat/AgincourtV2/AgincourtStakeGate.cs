#nullable disable

using EpochOfWar.Core;
using UnityEngine;

namespace EpochOfWar.Combat.AgincourtV2
{
    public enum StakeGateState
    {
        Standing2,
        Standing1,
        Shattered,
        Falling,
        LaidBridge
    }

    /// <summary>
    /// S3 Cheval-de-Frise Binary Choice Gate (10.6u gap at x=88.5..99.1):
    /// - Leave standing as cover against 2 longbow volleys -> Shattered (gap remains; drop into trench below!).
    /// - Shoot StakeRope knot with crossbow -> 0.65s smooth hinge fall -> LaidBridge solid dry deck (Layer 10).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class AgincourtStakeGate : MonoBehaviour, IInteractiveMechanism
    {
        [SerializeField] private Transform gatePivot;
        [SerializeField] private BoxCollider2D coverCollider;
        [SerializeField] private BoxCollider2D bridgeCollider;
        [SerializeField] private GameObject laidBridgeVisual;
        [SerializeField] private GameObject ropeKnotVisual;
        [SerializeField] private float fallDurationSec = 0.65f;

        private StakeGateState state = StakeGateState.Standing2;
        private float fallElapsed;

        public WeakPointTag MechanismTag => WeakPointTag.StakeRope;
        public StakeGateState State => state;
        public bool IsCoverActive => coverCollider && coverCollider.enabled;
        public bool IsBridgeActive => bridgeCollider && bridgeCollider.enabled;

        public void Configure(Transform pivot, BoxCollider2D cover, BoxCollider2D bridge, float fallSec = 0.65f,
            GameObject bridgeVis = null, GameObject knotVis = null)
        {
            gatePivot = pivot;
            coverCollider = cover;
            bridgeCollider = bridge;
            laidBridgeVisual = bridgeVis;
            ropeKnotVisual = knotVis;
            fallDurationSec = Mathf.Max(0.1f, fallSec);
            state = StakeGateState.Standing2;
            if (coverCollider) coverCollider.enabled = true;
            if (bridgeCollider) bridgeCollider.enabled = false;
            if (laidBridgeVisual) laidBridgeVisual.SetActive(false);
            if (ropeKnotVisual) ropeKnotVisual.SetActive(true);
        }

        public bool CanTrigger(MechanismTriggerKind trigger)
        {
            return (state == StakeGateState.Standing2 || state == StakeGateState.Standing1) &&
                   trigger is MechanismTriggerKind.CrossbowShot or MechanismTriggerKind.HeavyMelee or MechanismTriggerKind.WarhammerSlam;
        }

        public bool TriggerMechanism(MechanismTriggerKind trigger, Vector2 hitPoint, Vector2 direction, GameObject instigator)
        {
            if (!CanTrigger(trigger)) return false;
            state = StakeGateState.Falling;
            fallElapsed = 0f;
            if (coverCollider) coverCollider.enabled = false;
            if (ropeKnotVisual) ropeKnotVisual.SetActive(false);
            EncounterSignalBus.Publish(new EncounterSignal("agincourt.stake_gate_down", transform.position, 4f, instigator));
            return true;
        }

        public void OnVolleyImpact()
        {
            if (state == StakeGateState.Standing2)
            {
                state = StakeGateState.Standing1;
                if (gatePivot)
                {
                    foreach (var sr in gatePivot.GetComponentsInChildren<SpriteRenderer>(true))
                        sr.color = new Color(0.86f, 0.72f, 0.62f, 1f);
                }
                WaterShockwaveBus.RaiseHeavyImpact(0.25f, Vector2.left);
            }
            else if (state == StakeGateState.Standing1)
            {
                state = StakeGateState.Shattered;
                if (coverCollider) coverCollider.enabled = false;
                if (bridgeCollider) bridgeCollider.enabled = false;
                if (ropeKnotVisual) ropeKnotVisual.SetActive(false);
                if (gatePivot) gatePivot.gameObject.SetActive(false);
                WaterShockwaveBus.RaiseHeavyImpact(0.40f, Vector2.down);
            }
        }

        private void Update() => StepGate(Time.deltaTime);

        public void StepGate(float dt)
        {
            if (dt <= 0f || state != StakeGateState.Falling) return;
            fallElapsed += dt;
            float t = Mathf.Clamp01(fallElapsed / Mathf.Max(0.05f, fallDurationSec));
            if (gatePivot)
                gatePivot.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(0f, -90f, t * t));
            if (t >= 1f)
            {
                state = StakeGateState.LaidBridge;
                if (coverCollider) coverCollider.enabled = false;
                if (bridgeCollider) bridgeCollider.enabled = true;
                if (laidBridgeVisual) laidBridgeVisual.SetActive(true);
                WaterShockwaveBus.RaiseHeavyImpact(0.35f, Vector2.down);
            }
        }
    }
}
