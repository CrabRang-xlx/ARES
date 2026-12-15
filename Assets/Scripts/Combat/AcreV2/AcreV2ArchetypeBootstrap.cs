#nullable disable

using EpochOfWar.Combat.Modular;
using EpochOfWar.Combat.OrleansV2;
using UnityEngine;

namespace EpochOfWar.Combat.AcreV2
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(ModularEnemyActor))]
    public sealed class AcreV2ArchetypeBootstrap : MonoBehaviour
    {
        [SerializeField] private AcreV2EnemyArchetype archetype = AcreV2EnemyArchetype.BarrelRoller;
        [SerializeField] private float aggroRange = 16f;
        [SerializeField] private float swingAmplitudeDeg = 14f;
        [SerializeField] private float swingPhaseSec;
        [SerializeField] private float chainLength = 3.5f;
        [SerializeField] private float deckLandY = 7.6f;
        [SerializeField] private Transform chainVisual;

        private ModularEnemyActor actor;
        private ModularEnemyAnimator animator;

        public AcreV2EnemyArchetype Archetype => archetype;

        private void Awake()
        {
            actor = GetComponent<ModularEnemyActor>();
            animator = GetComponent<ModularEnemyAnimator>();
            AttachModule();
        }

        public void ConfigureArchetype(AcreV2EnemyArchetype kind, float aggro = 16f,
            float ampDeg = 14f, float phaseSec = 0f, float chainLen = 3.5f, float landY = 7.6f, Transform chainVis = null)
        {
            archetype = kind;
            aggroRange = Mathf.Max(6f, aggro);
            swingAmplitudeDeg = ampDeg;
            swingPhaseSec = phaseSec;
            chainLength = chainLen;
            deckLandY = landY;
            chainVisual = chainVis;
        }

        public void AttachModule()
        {
            if (!actor) actor = GetComponent<ModularEnemyActor>();
            if (!animator) animator = GetComponent<ModularEnemyAnimator>();
            if (!actor || actor.ModuleCount > 0) return;

            switch (archetype)
            {
                case AcreV2EnemyArchetype.CliffAssassin:
                    actor.AddModule(new AcreAssassinModule(animator, aggroRange));
                    break;
                case AcreV2EnemyArchetype.BarrelRoller:
                    actor.AddModule(new AcreBarrelPusherModule(animator, aggroRange));
                    break;
                case AcreV2EnemyArchetype.FireCage:
                    actor.AddModule(new AcreCagePendulumModule(animator, swingAmplitudeDeg, swingPhaseSec, chainLength, deckLandY, chainVisual));
                    break;
                case AcreV2EnemyArchetype.SiphonCrew:
                    actor.AddModule(new AcreSiphonCrewModule(animator, aggroRange));
                    break;
                case AcreV2EnemyArchetype.ChainWarden:
                    actor.AddModule(new AcreWardenModule(animator, aggroRange));
                    break;
            }
        }
    }
}
