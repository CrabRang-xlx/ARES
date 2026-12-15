#nullable disable

using EpochOfWar.Combat.Modular;
using EpochOfWar.Combat.OrleansV2;
using UnityEngine;

namespace EpochOfWar.Combat.AgincourtV2
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(ModularEnemyActor))]
    public sealed class AgincourtV2ArchetypeBootstrap : MonoBehaviour
    {
        [SerializeField] private AgincourtV2EnemyArchetype archetype = AgincourtV2EnemyArchetype.MudHound;
        [SerializeField] private float aggroRange = 16f;
        [SerializeField] private bool s6ArenaLeash;
        [SerializeField] private Sprite[] projectileFrames;

        private ModularEnemyActor actor;
        private ModularEnemyAnimator animator;

        public AgincourtV2EnemyArchetype Archetype => archetype;

        private void Awake()
        {
            actor = GetComponent<ModularEnemyActor>();
            animator = GetComponent<ModularEnemyAnimator>();
            AttachModule();
        }

        public void ConfigureArchetype(AgincourtV2EnemyArchetype kind, float aggro = 16f, bool leashS6 = false, Sprite[] arrowFrames = null)
        {
            archetype = kind;
            aggroRange = Mathf.Max(6f, aggro);
            s6ArenaLeash = leashS6;
            projectileFrames = arrowFrames;
        }

        public void AttachModule()
        {
            if (!actor) actor = GetComponent<ModularEnemyActor>();
            if (!animator) animator = GetComponent<ModularEnemyAnimator>();
            if (!actor || actor.ModuleCount > 0) return;

            switch (archetype)
            {
                case AgincourtV2EnemyArchetype.MudHound:
                    actor.AddModule(new MudWarDogModule(animator, aggroRange, s6ArenaLeash));
                    break;
                case AgincourtV2EnemyArchetype.StakeAmbusher:
                    actor.AddModule(new StakeRopeAmbusherModule(animator, s6ArenaLeash));
                    break;
                case AgincourtV2EnemyArchetype.SignalBannerman:
                    actor.AddModule(new LongbowSignalBearerModule(animator, aggroRange, s6ArenaLeash));
                    break;
                case AgincourtV2EnemyArchetype.CanopyScout:
                    actor.AddModule(new CanopyScoutModule(animator, aggroRange, s6ArenaLeash, projectileFrames));
                    break;
                case AgincourtV2EnemyArchetype.RainCommander:
                    actor.AddModule(new RainNightCommanderModule(animator, aggroRange));
                    break;
            }
        }
    }
}
