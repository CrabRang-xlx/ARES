#nullable disable

using EpochOfWar.Core;
using UnityEngine;

namespace EpochOfWar.Combat.OrleansV2
{
    [DisallowMultipleComponent]
    public sealed class CollapsingBridgePlank : MonoBehaviour
    {
        [SerializeField] private float warnDuration = 0.65f;
        [SerializeField] private float respawnDuration = 4.0f;
        [SerializeField] private Collider2D solidCollider;
        [SerializeField] private SpriteRenderer visualRenderer;

        private Vector3 restPosition;
        private bool initialized;
        private int state; // 0=Intact, 1=Shuddering, 2=Collapsed
        private float timer;

        public bool IsCollapsed => state == 2;
        public bool IsWarning => state == 1;

        private void EnsureRefs()
        {
            if (!initialized)
            {
                restPosition = transform.position;
                initialized = true;
            }
            if (!solidCollider) solidCollider = GetComponent<Collider2D>();
            if (!visualRenderer) visualRenderer = GetComponent<SpriteRenderer>();
        }

        private void Awake() => EnsureRefs();

        private void OnCollisionEnter2D(Collision2D collision)
        {
            if (state == 0 && collision.collider.CompareTag("Player"))
                TriggerCollapseWarning();
        }

        public void TriggerCollapseWarning()
        {
            EnsureRefs();
            if (state != 0)
                return;
            state = 1;
            timer = warnDuration;
        }

        private void Update() => StepPlank(Time.deltaTime);

        public void StepPlank(float dt)
        {
            EnsureRefs();
            if (dt <= 0f || state == 0)
                return;

            timer -= dt;
            if (state == 1)
            {
                float jitter = Mathf.Sin(Time.time * 54f) * 0.08f;
                transform.position = restPosition + new Vector3(jitter, -0.04f, 0f);
                if (visualRenderer)
                    visualRenderer.color = new Color(1f, 0.82f, 0.68f, 1f);
                if (timer <= 0f)
                {
                    state = 2;
                    timer = respawnDuration;
                    if (solidCollider) solidCollider.enabled = false;
                    if (visualRenderer) visualRenderer.enabled = false;
                    WaterShockwaveBus.EmitShockwave(restPosition.x, 3.8f, 0.55f);
                }
            }
            else if (state == 2 && timer <= 0f)
            {
                state = 0;
                transform.position = restPosition;
                if (solidCollider) solidCollider.enabled = true;
                if (visualRenderer)
                {
                    visualRenderer.enabled = true;
                    visualRenderer.color = Color.white;
                }
            }
        }
    }
}
