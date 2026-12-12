using UnityEngine;

namespace EpochOfWar.Rendering
{
    /// <summary>
    /// Zero-GC 16-frame pixel sprite loop player for blazing stone braziers, ship prow flames,
    /// Ares checkpoint flames, and rising watchtower signal smoke plumes.
    /// </summary>
    public sealed class AnimatedSpriteLoop2D : MonoBehaviour
    {
        public SpriteRenderer targetRenderer;
        public Sprite[] frames;
        public float framesPerSecond = 14f;
        public float initialPhaseOffset;

        private float m_Elapsed;
        private int m_LastIndex = -1;

        private void Awake()
        {
            if (targetRenderer == null) targetRenderer = GetComponent<SpriteRenderer>();
            m_Elapsed = initialPhaseOffset;
        }

        private void Update()
        {
            if (targetRenderer == null || frames == null || frames.Length == 0 || framesPerSecond <= 0f)
                return;

            m_Elapsed += Time.deltaTime * framesPerSecond;
            int idx = Mathf.FloorToInt(m_Elapsed) % frames.Length;
            if (idx < 0) idx += frames.Length;
            if (idx != m_LastIndex)
            {
                m_LastIndex = idx;
                if (frames[idx] != null)
                {
                    targetRenderer.sprite = frames[idx];
                }
            }
        }
    }
}
