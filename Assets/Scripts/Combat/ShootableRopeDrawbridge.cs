using EpochOfWar.Core;
using UnityEngine;

namespace EpochOfWar.Combat
{
    [DisallowMultipleComponent]
    public sealed class ShootableRopeDrawbridge : MonoBehaviour, IShootableTarget
    {
        [SerializeField] private Transform bridgeLeafPivot;
        [SerializeField] private GameObject ropeVisual;
        [SerializeField] private Collider2D ropeHitCollider;
        [SerializeField] private Collider2D walkableBridgeCollider;
        [SerializeField] private Collider2D raisedLeafCollider;
        [SerializeField] private float raisedAngleDeg = 78f;
        [SerializeField] private float loweredAngleDeg;
        [SerializeField, Min(0f)] private float dropDurationSec = 0.55f;

        private bool ropeCut;
        private float dropElapsed;

        public bool IsShootableActive => isActiveAndEnabled && bridgeLeafPivot && !ropeCut;
        public bool IsLowered { get; private set; }

        private void Reset()
        {
            if (!TryGetComponent(out ropeHitCollider))
            {
                BoxCollider2D box = gameObject.AddComponent<BoxCollider2D>();
                box.size = new Vector2(1.1f, 1.4f);
                ropeHitCollider = box;
            }
            ropeHitCollider.isTrigger = true;
        }

        private void Awake()
        {
            if (!ropeHitCollider)
                TryGetComponent(out ropeHitCollider);
            if (walkableBridgeCollider)
                walkableBridgeCollider.enabled = false;
            if (raisedLeafCollider)
                raisedLeafCollider.enabled = true;
            SetLeafAngle(raisedAngleDeg);
        }

        public bool OnShotByHeroArrow(Vector2 hitPoint, Vector2 arrowDirection, GameObject shooter)
        {
            if (!IsShootableActive)
                return false;

            ropeCut = true;
            if (ropeHitCollider)
                ropeHitCollider.enabled = false;
            if (raisedLeafCollider)
                raisedLeafCollider.enabled = false;
            if (ropeVisual)
            {
                if (transform.IsChildOf(ropeVisual.transform) || bridgeLeafPivot.IsChildOf(ropeVisual.transform))
                {
                    if (ropeVisual.TryGetComponent(out SpriteRenderer renderer))
                        renderer.enabled = false;
                }
                else
                {
                    ropeVisual.SetActive(false);
                }
            }
            CombatEventBus.RaiseCombatSound(CombatSound.RopeSnap);
            if (dropDurationSec <= 0f)
                FinishDrop();
            return true;
        }

        private void Update()
        {
            if (ropeCut && !IsLowered)
                AdvanceDrop(Time.deltaTime);
        }

        private void AdvanceDrop(float deltaTime)
        {
            dropElapsed += deltaTime;
            if (dropElapsed >= dropDurationSec)
            {
                FinishDrop();
                return;
            }

            const float landing = 0.78f;
            float progress = dropElapsed / dropDurationSec;
            if (progress < landing)
            {
                float fall = progress / landing;
                SetLeafAngle(Mathf.Lerp(raisedAngleDeg, loweredAngleDeg, fall * fall));
            }
            else
            {
                float bounce = (progress - landing) / (1f - landing);
                float lift = (raisedAngleDeg - loweredAngleDeg) * 0.045f * Mathf.Sin(Mathf.PI * bounce);
                SetLeafAngle(loweredAngleDeg + lift);
            }
        }

        private void FinishDrop()
        {
            IsLowered = true;
            SetLeafAngle(loweredAngleDeg);
            if (walkableBridgeCollider)
                walkableBridgeCollider.enabled = true;
            CombatEventBus.RaiseCombatSound(CombatSound.DrawbridgeDrop);
            WaterShockwaveBus.RaiseHeavyImpact(0.32f, Vector2.down);
            CombatEventBus.RaiseToast("吊桥已放下 · 护城河通道开启");
        }

        private void SetLeafAngle(float angle)
        {
            if (!bridgeLeafPivot)
                return;
            Vector3 euler = bridgeLeafPivot.localEulerAngles;
            euler.z = angle;
            bridgeLeafPivot.localEulerAngles = euler;
        }
    }
}
