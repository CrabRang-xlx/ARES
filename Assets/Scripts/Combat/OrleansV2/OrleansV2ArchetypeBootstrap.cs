#nullable disable

using EpochOfWar.Combat.Modular;
using UnityEngine;

namespace EpochOfWar.Combat.OrleansV2
{
    public enum OrleansV2EnemyArchetype
    {
        PowderPorter,
        ChainGrappler,
        OilCart,
        BridgeSapper,
        OilGateMaster
    }

    [DisallowMultipleComponent]
    [RequireComponent(typeof(ModularEnemyActor))]
    public sealed class OrleansV2ArchetypeBootstrap : MonoBehaviour
    {
        [SerializeField] private OrleansV2EnemyArchetype archetype = OrleansV2EnemyArchetype.BridgeSapper;
        [SerializeField] private float railMinX = -4f;
        [SerializeField] private float railMaxX = 4f;
        [SerializeField] private float aggroRange = 16f;

        private ModularEnemyActor actor;
        private ModularEnemyAnimator animator;
        private OilGateMasterModule gateMasterModule;

        public OrleansV2EnemyArchetype Archetype => archetype;
        public float BoilerPressureNormalized => gateMasterModule != null ? gateMasterModule.PressureNormalized : 0f;
        public bool IsBoilerVenting => gateMasterModule != null && gateMasterModule.IsVenting;

        private void Awake()
        {
            actor = GetComponent<ModularEnemyActor>();
            animator = GetComponent<ModularEnemyAnimator>();
            AttachModule();
        }

        public void ConfigureArchetype(OrleansV2EnemyArchetype kind, float minRailX = -4f, float maxRailX = 4f, float aggro = 16f)
        {
            archetype = kind;
            railMinX = minRailX;
            railMaxX = maxRailX;
            aggroRange = Mathf.Max(6f, aggro);
        }

        public void AttachModule()
        {
            if (!actor)
                actor = GetComponent<ModularEnemyActor>();
            if (!animator)
                animator = GetComponent<ModularEnemyAnimator>();
            if (!actor || actor.ModuleCount > 0)
                return;

            switch (archetype)
            {
                case OrleansV2EnemyArchetype.PowderPorter:
                    actor.AddModule(new PowderPorterModule(animator, aggroRange));
                    break;
                case OrleansV2EnemyArchetype.ChainGrappler:
                    actor.AddModule(new ChainGrapplerModule(animator, railMinX, railMaxX, aggroRange));
                    break;
                case OrleansV2EnemyArchetype.OilCart:
                    actor.AddModule(new OilCartModule(animator, aggroRange));
                    break;
                case OrleansV2EnemyArchetype.BridgeSapper:
                    actor.AddModule(new BridgeSapperModule(animator, aggroRange));
                    break;
                case OrleansV2EnemyArchetype.OilGateMaster:
                    gateMasterModule = new OilGateMasterModule(animator, aggroRange);
                    actor.AddModule(gateMasterModule);
                    break;
            }
        }
    }
}
