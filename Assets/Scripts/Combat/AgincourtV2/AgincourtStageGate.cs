#nullable disable

using EpochOfWar.Core;
using UnityEngine;

namespace EpochOfWar.Combat.AgincourtV2
{
    /// <summary>
    /// S6 Exit Gate at x=230.4 (L17): Non-blocking visual passage marker that smoothly opens on Hero approach
    /// or Rain Commander defeat so the player NEVER hits an invisible wall on an open-looking gate!
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class AgincourtStageGate : MonoBehaviour
    {
        [SerializeField] private BoxCollider2D gateCollider;
        [SerializeField] private SpriteRenderer gateRenderer;
        [SerializeField] private Transform heroTransform;
        [SerializeField] private float autoOpenDistance = 6.0f;

        private bool opened;
        private bool subscribed;
        private float openFade;

        public bool IsOpen => opened;
        public bool IsBlocking => gateCollider && gateCollider.enabled;

        private void Awake()
        {
            if (!gateCollider) gateCollider = GetComponent<BoxCollider2D>();
            if (!gateRenderer) gateRenderer = GetComponent<SpriteRenderer>();
            if (gateCollider) gateCollider.enabled = false;
        }

        private void Update()
        {
            if (opened)
            {
                if (gateRenderer && gateRenderer.enabled)
                {
                    openFade = Mathf.Clamp01(openFade + Time.deltaTime * 2.6f);
                    Color c = gateRenderer.color;
                    c.a = 1f - openFade;
                    gateRenderer.color = c;
                    if (openFade >= 1f)
                        gateRenderer.enabled = false;
                }
                return;
            }
            if (!heroTransform) return;
            if (Mathf.Abs(heroTransform.position.x - transform.position.x) <= autoOpenDistance)
                OpenGate();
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

        public void Configure(BoxCollider2D col, SpriteRenderer sr, Transform hero = null)
        {
            gateCollider = col;
            gateRenderer = sr;
            heroTransform = hero;
            opened = false;
            if (gateCollider) gateCollider.enabled = false;
            if (gateRenderer) gateRenderer.enabled = true;
            EnsureSubscribed();
        }

        public void OpenGate()
        {
            if (opened) return;
            opened = true;
            openFade = 0f;
            if (gateCollider) gateCollider.enabled = false;
            if (!Application.isPlaying && gateRenderer)
                gateRenderer.enabled = false;
            EncounterSignalBus.Publish(new EncounterSignal("agincourt.stake_gate_down", transform.position, 4f, gameObject));
        }

        private void OnSignal(EncounterSignal signal)
        {
            if (signal.Kind == "agincourt.s6_cleared")
                OpenGate();
        }
    }
}
