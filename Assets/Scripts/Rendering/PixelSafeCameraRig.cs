using EpochOfWar.Core;
using Cinemachine;
using UnityEngine.Experimental.Rendering.Universal;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace EpochOfWar.Rendering
{
    /// <summary>
    /// Enforces 640x360 integer-scaled PixelPerfectCamera (PPU=16, Zero Mixels),
    /// smooth vertical+horizontal hero follow, and pixel-snapped trauma + Cinemachine Impulse shake.
    /// </summary>
    [DefaultExecutionOrder(50)]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Camera))]
    public sealed class PixelSafeCameraRig : MonoBehaviour
    {
        [Header("Pixel-Perfect Virtual Canvas")]
        public int refResolutionX = 640;
        public int refResolutionY = 360;
        public int assetsPPU = 16;

        [Header("Follow Bounds")]
        public Transform followTarget;
        public Vector2 followOffset = new Vector2(2.5f, 3.35f);
        public float followSmoothTime = 0.14f;
        public Vector2 minCameraPos = new Vector2(-12f, 3.35f);
        public Vector2 maxCameraPos = new Vector2(248f, 10.0f);
        [Tooltip("Vertical jump deadzone above ground so normal hops keep the Kingdom horizon rock-steady without exposing background edges.")]
        public float verticalJumpDeadzoneUp = 4.4f;
        public float baseGroundCameraY = 3.35f;

        [Header("Pixel-Safe Trauma Shake")]
        public float maxShakePixels = 6f;
        public float traumaDecayPerSec = 1.9f;
        public CinemachineImpulseSource impulseSource;

        private Camera m_Camera;
        private PixelPerfectCamera m_PixelPerfect;
        private Vector3 m_BasePosition;
        private Vector2 m_FollowVelocity;
        private float m_Trauma;
        private Vector2 m_LastImpactDir = Vector2.down;
        private float m_ShakeSeed;

        public float CurrentTrauma => m_Trauma;

        private void Awake()
        {
            m_Camera = GetComponent<Camera>();
            m_PixelPerfect = GetComponent<PixelPerfectCamera>();
            if (m_PixelPerfect == null)
            {
                m_PixelPerfect = gameObject.AddComponent<PixelPerfectCamera>();
            }

            ConfigurePixelPerfect();
            m_BasePosition = transform.position;
            m_ShakeSeed = 17.3f;
        }

        private void OnEnable()
        {
            WaterShockwaveBus.OnHeavyImpact += HandleHeavyImpact;
        }

        private void OnDisable()
        {
            WaterShockwaveBus.OnHeavyImpact -= HandleHeavyImpact;
        }

        public void ConfigurePixelPerfect()
        {
            if (m_Camera != null)
            {
                m_Camera.orthographic = true;
                m_Camera.orthographicSize = (refResolutionY * 0.5f) / Mathf.Max(1, assetsPPU);
                m_Camera.allowHDR = false;
                m_Camera.allowMSAA = false;
                m_Camera.allowDynamicResolution = false;
            }

            if (m_PixelPerfect != null)
            {
                m_PixelPerfect.assetsPPU = assetsPPU;
                m_PixelPerfect.refResolutionX = refResolutionX;
                m_PixelPerfect.refResolutionY = refResolutionY;
                m_PixelPerfect.gridSnapping = PixelPerfectCamera.GridSnapping.UpscaleRenderTexture;
                m_PixelPerfect.cropFrame = PixelPerfectCamera.CropFrame.StretchFill;
            }
        }

        public void AddTrauma(float amount, Vector2 direction)
        {
            m_Trauma = Mathf.Clamp01(m_Trauma + Mathf.Abs(amount));
            if (direction.sqrMagnitude > 0.001f)
            {
                m_LastImpactDir = direction.normalized;
            }

            if (impulseSource != null)
            {
                Vector3 vel = new Vector3(m_LastImpactDir.x, m_LastImpactDir.y, 0f) * Mathf.Clamp(amount * 0.35f, 0.05f, 0.6f);
                impulseSource.GenerateImpulseWithVelocity(vel);
            }
        }

        private void HandleHeavyImpact(float trauma, Vector2 direction)
        {
            AddTrauma(trauma, direction);
        }

        private void LateUpdate()
        {
            float dt = Time.unscaledDeltaTime;
            if (followTarget != null)
            {
                float targetX = followTarget.position.x + followOffset.x;
                // Keep horizon rock-steady during standard jumps; only smoothly pan up when climbing elevated battlements/scaffolds!
                float heroHeightAboveGround = followTarget.position.y;
                float targetY = baseGroundCameraY;
                if (heroHeightAboveGround > verticalJumpDeadzoneUp)
                {
                    targetY = baseGroundCameraY + (heroHeightAboveGround - verticalJumpDeadzoneUp);
                }
                else if (heroHeightAboveGround < -1.2f)
                {
                    targetY = baseGroundCameraY + (heroHeightAboveGround + 1.2f) * 0.4f;
                }

                Vector2 desired = new Vector2(
                    Mathf.Clamp(targetX, minCameraPos.x, maxCameraPos.x),
                    Mathf.Clamp(targetY, minCameraPos.y, maxCameraPos.y));

                float nx = Mathf.SmoothDamp(m_BasePosition.x, desired.x, ref m_FollowVelocity.x, followSmoothTime, Mathf.Infinity, dt);
                float ny = Mathf.SmoothDamp(m_BasePosition.y, desired.y, ref m_FollowVelocity.y, followSmoothTime * 1.4f, Mathf.Infinity, dt);
                m_BasePosition = new Vector3(nx, ny, m_BasePosition.z);
            }

            Vector3 shakeOffset = Vector3.zero;
            if (m_Trauma > 0.001f)
            {
                float shakeMag = m_Trauma * m_Trauma * maxShakePixels;
                float t = Time.unscaledTime * 34f + m_ShakeSeed;
                float oxPx = Mathf.Round((Mathf.Sin(t * 1.7f) * 0.7f + m_LastImpactDir.x * 0.5f) * shakeMag);
                float oyPx = Mathf.Round((Mathf.Cos(t * 2.3f) * 0.7f + m_LastImpactDir.y * 0.5f) * shakeMag);
                float pixelUnit = 1f / Mathf.Max(1, assetsPPU);
                shakeOffset = new Vector3(oxPx * pixelUnit, oyPx * pixelUnit, 0f);
                m_Trauma = Mathf.Max(0f, m_Trauma - traumaDecayPerSec * dt);
            }

            float snapUnit = 1f / Mathf.Max(1, assetsPPU);
            float finalX = Mathf.Round((m_BasePosition.x + shakeOffset.x) / snapUnit) * snapUnit;
            float finalY = Mathf.Round((m_BasePosition.y + shakeOffset.y) / snapUnit) * snapUnit;
            transform.position = new Vector3(finalX, finalY, m_BasePosition.z);
        }
    }
}
