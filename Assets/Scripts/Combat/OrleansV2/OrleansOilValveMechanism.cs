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

        private bool triggered;

        public WeakPointTag MechanismTag => WeakPointTag.OilValve;
        public bool IsTriggered => triggered;

        public void Configure(BoilingOilSpoutHazard spout, SpriteRenderer wheel = null)
        {
            linkedSpout = spout;
            wheelRenderer = wheel ? wheel : GetComponent<SpriteRenderer>();
        }

        public bool CanTrigger(MechanismTriggerKind trigger) =>
            !triggered && trigger is MechanismTriggerKind.CrossbowShot or MechanismTriggerKind.WarhammerSlam
                or MechanismTriggerKind.HeavyMelee or MechanismTriggerKind.ExplosionBlast;

        public bool TriggerMechanism(MechanismTriggerKind trigger, Vector2 hitPoint, Vector2 direction, GameObject instigator)
        {
            if (!CanTrigger(trigger))
                return false;

            triggered = true;
            if (wheelRenderer)
            {
                wheelRenderer.transform.Rotate(0f, 0f, -90f);
                wheelRenderer.color = new Color(0.55f, 0.62f, 0.72f, 1f);
            }
            if (linkedSpout)
                linkedSpout.DivertOntoDefenders(instigator);

            EncounterSignalBus.Publish(new EncounterSignal("orleans.oil_valve_divert", transform.position, 16f, instigator));
            return true;
        }
    }
}
