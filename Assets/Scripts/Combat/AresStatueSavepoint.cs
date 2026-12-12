#nullable disable

using System;
using System.IO;
using EpochOfWar.Core;
using EpochOfWar.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;

namespace EpochOfWar.Combat
{
    [DisallowMultipleComponent]
    public sealed class AresStatueSavepoint : MonoBehaviour
    {
        [SerializeField] private string checkpointId;
        [SerializeField] private string stageId = "Era1_Thermopylae";
        [SerializeField] private GameObject brazierFireObject;
        [SerializeField] private Light2D brazierPointLight;
        [SerializeField, Min(0f)] private float interactRadius = 2.6f;
        [SerializeField] private bool startLit = false;

        private HeroVitalsAndFervor hero;
        private CheckpointSaveService defaultSaveService;

        public string CheckpointId => string.IsNullOrWhiteSpace(checkpointId) ? gameObject.name : checkpointId;
        public string StageId => stageId;
        public bool IsLit { get; private set; }

        private void Awake() => SetLit(startLit);

        private void Start()
        {
            hero = FindAnyObjectByType<HeroVitalsAndFervor>();
            var service = GetDefaultService();
            if (service.TryLoad(out CheckpointSaveData save))
            {
                SetLit(startLit || service.IsCheckpointLit(save, CheckpointId));
                if (hero && save.stageId == stageId && save.lastCheckpointId == CheckpointId)
                    hero.ApplySaveData(save);
            }
        }

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null || !keyboard.fKey.wasPressedThisFrame)
                return;

            if (!hero)
                hero = FindAnyObjectByType<HeroVitalsAndFervor>();
            TryActivate(hero);
        }

        public bool TryActivate(HeroVitalsAndFervor hero, CheckpointSaveService saveService = null)
        {
            if (!hero || !hero.IsAlive ||
                ((Vector2)(hero.transform.position - transform.position)).sqrMagnitude > interactRadius * interactRadius)
                return false;

            var service = saveService ?? GetDefaultService();
            service.TryLoad(out CheckpointSaveData previousSave);
            var save = hero.ExportSaveData(stageId, previousSave?.litCheckpointIds);
            Vector3 position = transform.position;
            service.MarkCheckpointLit(save, CheckpointId, stageId, position);
            save.heroHp = save.heroMaxHp;

            try
            {
                service.Save(save);
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException ||
                exception is NotSupportedException || exception is System.Security.SecurityException)
            {
                Debug.LogError($"Could not save checkpoint '{CheckpointId}': {exception.Message}", this);
                return false;
            }

            SetLit(true);
            hero.SetRespawnAnchor(CheckpointId, position);
            hero.HealToFull();
            WaterShockwaveBus.EmitShockwave(position.x, 4.0f, 0.45f);
            CombatEventBus.RaiseCheckpointLit(CheckpointId, position);
            return true;
        }

        private CheckpointSaveService GetDefaultService() => defaultSaveService ??= new CheckpointSaveService();

        private void SetLit(bool lit)
        {
            IsLit = lit;
            if (brazierFireObject)
                brazierFireObject.SetActive(lit);
            if (brazierPointLight)
                brazierPointLight.enabled = lit;
        }
    }
}
