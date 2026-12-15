#nullable disable

using EpochOfWar.Core;
using UnityEngine;

namespace EpochOfWar.Combat.AgincourtV2
{
    /// <summary>
    /// S6 Exit Gate at x=230.4: blocks the player from prematurely crossing BossIntroDirector.triggerX (232.0)
    /// until the S6 Rain Commander is slain (`agincourt.s6_cleared`), then opens cleanly for Boss handoff!
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class AgincourtStageGate : MonoBehaviour
    {
        [SerializeField] private BoxCollider2D gateCollider;
        [SerializeField] private SpriteRenderer gateRenderer;

        private bool opened;
        private bool subscribed;

        public bool IsOpen => opened;
        public bool IsBlocking => gateCollider && gateCollider.enabled;

        private void Awake()
        {
            if (!gateCollider) gateCollider = GetComponent<BoxCollider2D>();
            if (!gateRenderer) gateRenderer = GetComponent<SpriteRenderer>();
        }

        private void OnEnable() => EnsureSubscribed();
        private void OnDisable() => Unsubscribe();
        private void OnDestroy() => Unsubscribe();

        private void EnsureSubscribed()
        {
            if (subscribed) return;
            subscribed = true;
            EncounterSignalBus.OnSignalPublished += OnSignal;
        }

        private void Unsubscribe()
        {
            if (!subscribed) return;
            subscribed = false;
            EncounterSignalBus.OnSignalPublished -= OnSignal;
        }

        public void Configure(BoxCollider2D col, SpriteRenderer sr)
        {
            gateCollider = col;
            gateRenderer = sr;
            opened = false;
            if (gateCollider) gateCollider.enabled = true;
            if (gateRenderer) gateRenderer.enabled = true;
            EnsureSubscribed();
        }

        public void OpenGate()
        {
            if (opened) return;
            opened = true;
            if (gateCollider) gateCollider.enabled = false;
            if (gateRenderer) gateRenderer.enabled = false;
        }

        private void OnSignal(EncounterSignal signal)
        {
            if (signal.Kind == "agincourt.s6_cleared")
                OpenGate();
        }
    }
}
