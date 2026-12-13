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
        [SerializeField] private Transform brazierAnchor;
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
            CombatHudController hud = hero ? hero.GetComponent<CombatHudController>() : null;
            if (hud && hud.IsSanctuaryOpenFor(this))
            {
                hud.ToggleSanctuary(this);
                return;
            }
            if (!CanInteract(hero))
                return;
            if (IsLit)
            {
                if (hud)
                    hud.ToggleSanctuary(this);
            }
            else
            {
                TryActivate(hero);
            }
        }

        private bool CanInteract(HeroVitalsAndFervor target) => target && target.IsAlive && !target.IsIgniting &&
            ((Vector2)(target.transform.position - transform.position)).sqrMagnitude <= interactRadius * interactRadius;

        public bool TryActivate(HeroVitalsAndFervor hero, CheckpointSaveService saveService = null)
        {
            if (!CanInteract(hero))
                return false;

            bool firstIgnition = !IsLit;

            var service = saveService ?? GetDefaultService();
            service.TryLoad(out CheckpointSaveData previousSave);
            var save = hero.ExportSaveData(stageId, previousSave?.litCheckpointIds);
            Vector3 position = transform.position;
            service.MarkCheckpointLit(save, CheckpointId, stageId, position);
            save.heroHp = save.heroMaxHp;
            save.heroArrows = hero.MaxArrows;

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
            hero.RefillArrows();
            CombatEventBus.RaiseCheckpointRested();
            if (firstIgnition)
            {
                Vector3 brazierPosition = brazierAnchor ? brazierAnchor.position : position;
                if (Application.isPlaying)
                    hero.BeginIgnite(brazierPosition);
                WaterShockwaveBus.EmitShockwave(brazierPosition.x, 4.0f, 0.45f);
                CombatEventBus.RaiseBrazierIgnited(brazierPosition);
                CombatEventBus.RaiseCheckpointLit(CheckpointId, position);
                CombatEventBus.RaiseToast("阿瑞斯圣火已燃 · 血量与箭矢已补满 · 进度已存档");
            }
            else
            {
                CombatEventBus.RaiseToast("战神休整 · 血量与箭矢已补满 · 进度已存档");
            }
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
