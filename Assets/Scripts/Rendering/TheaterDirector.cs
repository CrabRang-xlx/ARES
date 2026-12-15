#nullable disable

using System;
using System.Collections.Generic;
using EpochOfWar.Core;
using UnityEngine;

namespace EpochOfWar.Rendering
{
    /// <summary>
    /// Event-driven Living Backdrop & Bottom-Band Theater Director for Era 2+ stages.
    /// Coordinates reactive far-vista state shifts (army advance, sluice gates opening, burning ships sinking,
    /// crumbling siege towers, scattering bird flocks) and bottom-band skirmisher reactions without
    /// coupling gameplay triggers to specific backdrop sprites.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TheaterDirector : MonoBehaviour
    {
        [Serializable]
        public sealed class MilestoneBinding
        {
            public string milestoneId;
            public GameObject[] activateObjects = Array.Empty<GameObject>();
            public GameObject[] deactivateObjects = Array.Empty<GameObject>();
            public Transform shiftTarget;
            public Vector3 shiftDelta;
            public float shiftDurationSec = 1.8f;
            public float cameraShakeStrength = 0.25f;
        }

        [SerializeField] private MilestoneBinding[] milestones = Array.Empty<MilestoneBinding>();
        [SerializeField] private float splashdownVolleyDelaySec = 1.0f;

        private readonly HashSet<string> triggeredMilestones = new HashSet<string>(StringComparer.Ordinal);
        private readonly List<(Transform target, Vector3 start, Vector3 end, float age, float duration)> activeShifts =
            new List<(Transform, Vector3, Vector3, float, float)>(8);

        public float BankVolleyDelayedUntil { get; private set; }
        public int TriggeredMilestoneCount => triggeredMilestones.Count;

        public event Action<string> OnMilestoneTriggered;
        public event Action<Vector2> OnBottomTheaterSplashdown;

        private void OnEnable()
        {
            EncounterSignalBus.OnSignalPublished += HandleSignal;
        }

        private void OnDisable()
        {
            EncounterSignalBus.OnSignalPublished -= HandleSignal;
        }

        private void Update()
        {
            StepShifts(Time.deltaTime);
        }

        public bool HasTriggered(string milestoneId) =>
            !string.IsNullOrEmpty(milestoneId) && triggeredMilestones.Contains(milestoneId);

        public void SetMilestonesForSetup(MilestoneBinding[] bindings)
        {
            milestones = bindings ?? Array.Empty<MilestoneBinding>();
        }

        public bool TriggerMilestone(string milestoneId)
        {
            if (string.IsNullOrEmpty(milestoneId) || !triggeredMilestones.Add(milestoneId))
                return false;

            for (int i = 0; i < milestones.Length; i++)
            {
                MilestoneBinding binding = milestones[i];
                if (binding == null || !string.Equals(binding.milestoneId, milestoneId, StringComparison.Ordinal))
                    continue;

                if (binding.activateObjects != null)
                {
                    for (int a = 0; a < binding.activateObjects.Length; a++)
                    {
                        if (binding.activateObjects[a])
                            binding.activateObjects[a].SetActive(true);
                    }
                }
                if (binding.deactivateObjects != null)
                {
                    for (int d = 0; d < binding.deactivateObjects.Length; d++)
                    {
                        if (binding.deactivateObjects[d])
                            binding.deactivateObjects[d].SetActive(false);
                    }
                }
                if (binding.shiftTarget && binding.shiftDelta.sqrMagnitude > 0.0001f)
                {
                    Vector3 start = binding.shiftTarget.localPosition;
                    activeShifts.Add((binding.shiftTarget, start, start + binding.shiftDelta, 0f,
                        Mathf.Max(0.05f, binding.shiftDurationSec)));
                }
                if (binding.cameraShakeStrength > 0f)
                    WaterShockwaveBus.RaiseHeavyImpact(binding.cameraShakeStrength, Vector2.down);
            }

            OnMilestoneTriggered?.Invoke(milestoneId);
            return true;
        }

        /// <summary>
        /// Called when a bridge/cliff foe splashes into the Loire shallows or Acre harbor:
        /// emits a water shockwave ripple and alerts bottom-band bank archers, delaying their next volley.
        /// </summary>
        public void NotifyEnemySplashdown(Vector2 worldPos)
        {
            WaterShockwaveBus.EmitShockwave(worldPos.x, 6.2f, 0.85f);
            BankVolleyDelayedUntil = Mathf.Max(BankVolleyDelayedUntil, Time.time + Mathf.Max(0.25f, splashdownVolleyDelaySec));
            OnBottomTheaterSplashdown?.Invoke(worldPos);
        }

        public void StepShifts(float dt)
        {
            if (dt <= 0f || activeShifts.Count == 0)
                return;

            var stageDirector = GetComponent<BattlefieldStageDirector>();
            for (int i = activeShifts.Count - 1; i >= 0; i--)
            {
                var entry = activeShifts[i];
                if (!entry.target)
                {
                    activeShifts.RemoveAt(i);
                    continue;
                }
                entry.age += dt;
                float t = Mathf.Clamp01(entry.age / entry.duration);
                float smooth = t * t * (3f - 2f * t);
                Vector3 current = Vector3.Lerp(entry.start, entry.end, smooth);
                if (stageDirector && stageDirector.ApplyLayerShift(entry.target, current - entry.start))
                {
                    // Applied cleanly through parallax runtimeShiftOffset so LateUpdate preserves it.
                }
                else
                {
                    entry.target.localPosition = current;
                }
                if (t >= 1f)
                    activeShifts.RemoveAt(i);
                else
                    activeShifts[i] = entry;
            }
        }

        private void HandleSignal(EncounterSignal signal)
        {
            if (string.Equals(signal.Kind, "theater.milestone", StringComparison.Ordinal))
                TriggerMilestone(signal.Payload);
            else if (string.Equals(signal.Kind, "theater.splashdown", StringComparison.Ordinal))
                NotifyEnemySplashdown(signal.Position);
        }
    }
}
