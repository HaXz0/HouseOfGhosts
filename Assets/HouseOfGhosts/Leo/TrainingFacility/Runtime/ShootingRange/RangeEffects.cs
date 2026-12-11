using TMPro;
using UnityEngine;

namespace HouseOfGhosts.Training
{
    /// <summary>
    /// Pooled hit feedback for the range: one shared spark particle system (sparks are emitted, never instantiated)
    /// and a small ring of floating score texts that are reused. Nothing is created or destroyed while shooting.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RangeEffects : MonoBehaviour
    {
        [SerializeField] ParticleSystem sparks;
        [SerializeField] TextMeshPro[] scoreTexts = new TextMeshPro[0];
        [SerializeField] float textLifetime = 0.9f;
        [SerializeField] float textRise = 0.35f;
        public bool visualFeedback = true;

        float[] m_TextTimers;
        Vector3[] m_TextStart;
        int m_NextText;

        static readonly Color k_Normal = new Color(0.91f, 0.87f, 0.8f);
        static readonly Color k_Inner = new Color(0.79f, 0.65f, 0.46f);
        static readonly Color k_Bullseye = new Color(0.44f, 0.9f, 0.6f);

        void Awake()
        {
            m_TextTimers = new float[scoreTexts.Length];
            m_TextStart = new Vector3[scoreTexts.Length];
            for (var index = 0; index < scoreTexts.Length; index++)
            {
                if (scoreTexts[index] != null)
                    scoreTexts[index].gameObject.SetActive(false);
            }
        }

        public void ShowHit(Vector3 position, Vector3 normal, int points, int zone)
        {
            if (!visualFeedback)
                return;
            if (sparks != null)
            {
                var emit = new ParticleSystem.EmitParams { position = position + normal * 0.02f, applyShapeToPosition = true };
                // A handful of sparks; fewer when the player asked for reduced flashing.
                sparks.transform.rotation = Quaternion.LookRotation(normal.sqrMagnitude > 0.001f ? normal : Vector3.back);
                sparks.Emit(emit, HouseOfGhosts.Menu.MenuSettings.ReduceFlashing ? 3 : zone >= 3 ? 14 : 8);
            }
            var label = zone >= 3 ? $"BULLSEYE +{points}" : $"+{points}";
            ShowText(position + normal * 0.08f + Vector3.up * 0.12f, label, zone >= 3 ? k_Bullseye : zone == 2 ? k_Inner : k_Normal);
        }

        public void ShowText(Vector3 position, string text, Color color)
        {
            if (!visualFeedback || scoreTexts.Length == 0)
                return;
            var index = m_NextText;
            m_NextText = (m_NextText + 1) % scoreTexts.Length;
            var label = scoreTexts[index];
            if (label == null)
                return;
            label.text = text;
            label.color = color;
            label.transform.position = position;
            FaceViewer(label.transform);
            label.gameObject.SetActive(true);
            m_TextStart[index] = position;
            m_TextTimers[index] = textLifetime;
        }

        void Update()
        {
            for (var index = 0; index < scoreTexts.Length; index++)
            {
                if (m_TextTimers[index] <= 0f)
                    continue;
                m_TextTimers[index] -= Time.deltaTime;
                var label = scoreTexts[index];
                if (label == null)
                    continue;
                if (m_TextTimers[index] <= 0f)
                {
                    label.gameObject.SetActive(false);
                    continue;
                }
                var progress = 1f - m_TextTimers[index] / textLifetime;
                label.transform.position = m_TextStart[index] + Vector3.up * (textRise * progress);
                var color = label.color;
                color.a = Mathf.Clamp01(2f - progress * 2f);
                label.color = color;
            }
        }

        static void FaceViewer(Transform label)
        {
            if (!TrainingPlayer.HasPlayer)
                return;
            var away = label.position - TrainingPlayer.HeadPosition;
            away.y = 0f;
            if (away.sqrMagnitude > 0.001f)
                label.rotation = Quaternion.LookRotation(away);
        }
    }
}
