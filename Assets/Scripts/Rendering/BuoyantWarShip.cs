using EpochOfWar.Core;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace EpochOfWar.Rendering
{
    /// <summary>
    /// Buoyant Aegean war galley/trireme patrolling the bottom water band:
    /// sinusoidal heave, gentle pitch rocking, pixel bow-wake shimmer, and flickering prow firelight.
    /// </summary>
    public sealed class BuoyantWarShip : MonoBehaviour
    {
        [Header("Buoyancy & Sailing")]
        public float baseWaterY = -1.6f;
        public float sailSpeed = 0.55f;
        public float minWrapX = -22f;
        public float maxWrapX = 46f;
        public float bobAmplitude = 0.16f;
        public float bobFrequency = 1.65f;
        public float pitchAngleDeg = 2.4f;
        public float phaseOffset;

        [Header("Wake & Prow Fire")]
        public Transform wakeVisual;
        public Light2D prowBrazierLight;
        public float wakeShockwaveInterval = 4.2f;

        private float m_BaseLightIntensity = 1.6f;
        private float m_WakeTimer;

        private void Awake()
        {
            if (prowBrazierLight != null)
            {
                m_BaseLightIntensity = prowBrazierLight.intensity;
            }

            m_WakeTimer = phaseOffset % Mathf.Max(0.5f, wakeShockwaveInterval);
        }

        private void Update()
        {
            float t = Time.time;
            Vector3 pos = transform.position;

            pos.x += sailSpeed * Time.deltaTime;
            if (sailSpeed > 0f && pos.x > maxWrapX) pos.x = minWrapX;
            else if (sailSpeed < 0f && pos.x < minWrapX) pos.x = maxWrapX;

            float wave = Mathf.Sin(t * bobFrequency + phaseOffset);
            float waveDeriv = Mathf.Cos(t * bobFrequency + phaseOffset);
            pos.y = baseWaterY + wave * bobAmplitude;
            transform.position = pos;

            transform.localRotation = Quaternion.Euler(0f, 0f, waveDeriv * pitchAngleDeg);

            if (wakeVisual != null)
            {
                float pulse = 0.85f + 0.25f * Mathf.Sin(t * 4.8f + phaseOffset);
                wakeVisual.localScale = new Vector3(pulse, 1f, 1f);
            }

            if (prowBrazierLight != null)
            {
                float flicker = 0.88f + 0.14f * Mathf.Sin(t * 11.3f + phaseOffset) + 0.08f * Mathf.Sin(t * 19.7f);
                prowBrazierLight.intensity = m_BaseLightIntensity * flicker;
            }

            m_WakeTimer += Time.deltaTime;
            if (m_WakeTimer >= wakeShockwaveInterval)
            {
                m_WakeTimer = 0f;
                WaterShockwaveBus.EmitShockwave(pos.x, 4.2f, 0.32f);
            }
        }
    }
}
