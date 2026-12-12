using UnityEngine;

namespace EpochOfWar.Rendering
{
    /// <summary>
    /// Endlessly drifts seamless tiled pixel cloud panels horizontally across the twilight sky,
    /// snapped strictly to virtual pixel increments (1/16f) so clouds never shimmer.
    /// </summary>
    [DefaultExecutionOrder(110)]
    public sealed class DriftingCloudLayer : MonoBehaviour
    {
        public float driftSpeedUnitsPerSec = 0.65f;
        public float tileWidthUnits = 40f;
        public int pixelsPerUnit = 16;

        private float m_ScrollAccum;
        private Transform[] m_Tiles;
        private float[] m_BaseLocalX;

        private void Awake()
        {
            int count = transform.childCount;
            m_Tiles = new Transform[count];
            m_BaseLocalX = new float[count];
            for (int i = 0; i < count; i++)
            {
                m_Tiles[i] = transform.GetChild(i);
                m_BaseLocalX[i] = m_Tiles[i].localPosition.x;
            }
        }

        private void LateUpdate()
        {
            if (m_Tiles == null || m_Tiles.Length == 0 || tileWidthUnits <= 0.1f)
                return;

            m_ScrollAccum = (m_ScrollAccum + driftSpeedUnitsPerSec * Time.deltaTime) % tileWidthUnits;
            if (m_ScrollAccum < 0f) m_ScrollAccum += tileWidthUnits;

            float snap = 1f / Mathf.Max(1, pixelsPerUnit);
            float snappedScroll = Mathf.Round(m_ScrollAccum / snap) * snap;

            for (int i = 0; i < m_Tiles.Length; i++)
            {
                if (m_Tiles[i] == null) continue;
                Vector3 lp = m_Tiles[i].localPosition;
                lp.x = m_BaseLocalX[i] - snappedScroll;
                m_Tiles[i].localPosition = lp;
            }
        }
    }
}
