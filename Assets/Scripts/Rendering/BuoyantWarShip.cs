using EpochOfWar.Core;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace EpochOfWar.Rendering
{
    /// <summary>
    /// Buoyant Aegean war galley/trireme patrolling the bottom water band:
    /// continuous sailing with pixel-stepped heave, wake ripples and flickering prow firelight.
    /// </summary>
    public sealed class BuoyantWarShip : MonoBehaviour
    {
        [Header("Buoyancy & Sailing")]
        public float baseWaterY = -1.6f;
        public float sailSpeed = 0.55f;
        public float minWrapX = -22f;
        public float maxWrapX = 46f;
        public int pixelsPerUnit = 16;
        public float bobAmplitude = 0.125f;
        public float bobFrequency = 1.65f;
        public float pitchAngleDeg = 0f;
        public float phaseOffset;

        [Header("Wake & Prow Fire")]
        public Transform wakeVisual;
        public Light2D prowBrazierLight;
        private const float WakeShockwaveInterval = 0.90f;

        private float m_LogicalX;
        private float m_BaseLightIntensity = 1.6f;
        private float m_WakeTimer;

        private void Awake()
        {
            m_LogicalX = transform.position.x;
            if (wakeVisual != null)
                wakeVisual.localScale = Vector3.one;

            if (prowBrazierLight != null)
            {
                m_BaseLightIntensity = prowBrazierLight.intensity;
            }

            m_WakeTimer = Mathf.Repeat(phaseOffset + WakeShockwaveInterval * 0.65f, WakeShockwaveInterval);
        }

        private void Update()
        {
            float t = Time.time;
            Vector3 pos = transform.position;

            // Keep subpixel travel between frames. Only the shared hull transform is rounded.
            m_LogicalX += sailSpeed * Time.deltaTime;
            if (sailSpeed > 0f && m_LogicalX > maxWrapX) m_LogicalX = minWrapX;
            else if (sailSpeed < 0f && m_LogicalX < minWrapX) m_LogicalX = maxWrapX;

            float wave = Mathf.Sin(t * bobFrequency + phaseOffset);
            float targetY = baseWaterY + wave * bobAmplitude;
            float snap = 1f / Mathf.Max(1, pixelsPerUnit);
            transform.position = new Vector3(Mathf.Round(m_LogicalX / snap) * snap,
                Mathf.Round(targetY / snap) * snap, pos.z);
            transform.localRotation = Mathf.Abs(pitchAngleDeg) < 0.01f
                ? Quaternion.identity
                : Quaternion.Euler(0f, 0f, Mathf.Cos(t * bobFrequency + phaseOffset) * pitchAngleDeg);

            if (prowBrazierLight != null)
            {
                float flicker = 0.88f + 0.14f * Mathf.Sin(t * 11.3f + phaseOffset) + 0.08f * Mathf.Sin(t * 19.7f);
                prowBrazierLight.intensity = m_BaseLightIntensity * flicker;
            }

            if (Mathf.Abs(sailSpeed) > 0.001f && Time.deltaTime > 0f)
            {
                m_WakeTimer += Time.deltaTime;
                if (m_WakeTimer >= WakeShockwaveInterval)
                {
                    m_WakeTimer %= WakeShockwaveInterval;
                    float wakeX = wakeVisual ? wakeVisual.position.x : m_LogicalX;
                    WaterShockwaveBus.EmitShockwave(wakeX, maxRadius: 4.5f, strength: 0.65f);
                }
            }
        }
    }
}
