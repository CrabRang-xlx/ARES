using UnityEngine;

namespace EpochOfWar.Rendering
{
    /// <summary>
    /// Drives natural intermittent coastal wind gusts across cypress trees, olive groves, and Roman banners.
    /// Leaves foliage calm between gusts, then sweeps a smooth spatial breeze wave left-to-right every 4-7s.
    /// </summary>
    [ExecuteAlways]
    public sealed class KingdomWindGustController : MonoBehaviour
    {
        private static readonly int s_GlobalWindGustId = Shader.PropertyToID("_GlobalWindGust");
        private static readonly int s_GlobalWindWaveXId = Shader.PropertyToID("_GlobalWindWaveX");

        public float gustIntervalSec = 5.5f;
        public float gustDurationSec = 2.6f;
        public float waveSweepMinX = -30f;
        public float waveSweepMaxX = 260f;
        public float waveSpeed = 28f;

        private float m_Timer;
        private float m_WaveX;
        private float m_CurrentGust;

        public float CurrentGustStrength => m_CurrentGust;

        private void OnEnable()
        {
            m_WaveX = waveSweepMinX;
            Shader.SetGlobalFloat(s_GlobalWindGustId, 0.25f);
            Shader.SetGlobalFloat(s_GlobalWindWaveXId, m_WaveX);
        }

        private void Update()
        {
            if (!Application.isPlaying)
            {
                Shader.SetGlobalFloat(s_GlobalWindGustId, 0.2f);
                return;
            }

            m_Timer += Time.deltaTime;
            float cycle = Mathf.Max(2f, gustIntervalSec + gustDurationSec);
            float phase = m_Timer % cycle;

            if (phase <= gustDurationSec)
            {
                float u = phase / Mathf.Max(0.1f, gustDurationSec);
                // Smooth bell-curve coastal breeze gust
                m_CurrentGust = Mathf.Sin(u * Mathf.PI);
                m_WaveX += waveSpeed * Time.deltaTime;
                if (m_WaveX > waveSweepMaxX) m_WaveX = waveSweepMinX;
            }
            else
            {
                m_CurrentGust = Mathf.MoveTowards(m_CurrentGust, 0f, Time.deltaTime * 1.4f);
            }

            Shader.SetGlobalFloat(s_GlobalWindGustId, m_CurrentGust);
            Shader.SetGlobalFloat(s_GlobalWindWaveXId, m_WaveX);
        }
    }
}
