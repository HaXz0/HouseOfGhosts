using UnityEngine;

/// <summary>
/// Subtle, VR-comfortable haunted house light flicker & gloom breathing for Quest 3.
/// Avoids harsh strobe flashes; creates organic dying-filament sputters or eerie slow pulsing.
/// Zero allocations per frame and zero real-time shadows required.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Light))]
public class CreepyHorrorLightFlicker : MonoBehaviour
{
    public enum FlickerStyle
    {
        SubtleDyingBulb = 0,   // Steady dim glow with occasional tense sputter dips
        EerieSlowBreath = 1,   // Unsettling slow breathing rise/fall for haunted corridors
        FaintUnstableHum = 2   // Very gentle filament tremor suitable near player spawn
    }

    [Header("Flicker Mode")]
    [SerializeField] private FlickerStyle style = FlickerStyle.SubtleDyingBulb;

    [Tooltip("Base intensity of this light when stable (automatically captured from Light.intensity if <= 0).")]
    [Min(0f)]
    [SerializeField] private float baseIntensity = 0f;

    [Header("VR-Safe Modulation")]
    [Tooltip("Minimum multiplier during the deepest sputter/dip (keeps dips eerie without harsh black-to-bright strobing).")]
    [Range(0.05f, 1.0f)]
    [SerializeField] private float minIntensityMultiplier = 0.28f;

    [Tooltip("Maximum multiplier during subtle surges.")]
    [Range(0.8f, 1.35f)]
    [SerializeField] private float maxIntensityMultiplier = 1.08f;

    [Tooltip("How smoothly intensity transitions toward the target (lower = softer, more VR-comfortable).")]
    [Range(2f, 30f)]
    [SerializeField] private float dampingSpeed = 11f;

    [Header("Dying Bulb Sputter Timing (SubtleDyingBulb Only)")]
    [Tooltip("Minimum seconds between eerie sputter dips.")]
    [Range(1.0f, 15.0f)]
    [SerializeField] private float minSputterInterval = 3.2f;

    [Tooltip("Maximum seconds between eerie sputter dips.")]
    [Range(2.0f, 25.0f)]
    [SerializeField] private float maxSputterInterval = 9.5f;

    private Light m_Light;
    private float m_NoiseSeed;
    private float m_CurrentMultiplier = 1f;
    private float m_NextSputterTime;
    private float m_SputterEndTime;
    private float m_SputterDepth = 0.35f;

    private void Awake()
    {
        m_Light = GetComponent<Light>();
        if (baseIntensity <= 0.001f && m_Light != null)
        {
            baseIntensity = m_Light.intensity;
        }

        m_NoiseSeed = Random.Range(0f, 100f);
        ScheduleNextSputter();
    }

    private void OnEnable()
    {
        if (m_Light == null)
            m_Light = GetComponent<Light>();
        m_CurrentMultiplier = 1f;
        ScheduleNextSputter();
    }

    private void Update()
    {
        if (m_Light == null || !m_Light.enabled)
            return;

        float t = Time.time;
        float targetMult = 1f;

        switch (style)
        {
            case FlickerStyle.SubtleDyingBulb:
                float organicHum = Mathf.PerlinNoise(m_NoiseSeed, t * 2.4f);
                targetMult = Mathf.Lerp(0.84f, maxIntensityMultiplier, organicHum);

                if (t >= m_NextSputterTime)
                {
                    if (t < m_SputterEndTime)
                    {
                        float stutter = Mathf.PerlinNoise(m_NoiseSeed + 19.3f, t * 14.0f);
                        targetMult = Mathf.Lerp(m_SputterDepth, 0.72f, stutter);
                    }
                    else
                    {
                        ScheduleNextSputter();
                    }
                }
                break;

            case FlickerStyle.EerieSlowBreath:
                float wave = 0.5f + 0.5f * Mathf.Sin(t * 0.85f + m_NoiseSeed);
                float drift = Mathf.PerlinNoise(m_NoiseSeed + 7.1f, t * 0.45f);
                targetMult = Mathf.Lerp(minIntensityMultiplier, maxIntensityMultiplier, wave * 0.72f + drift * 0.28f);
                break;

            case FlickerStyle.FaintUnstableHum:
                float slow = Mathf.PerlinNoise(m_NoiseSeed, t * 1.3f);
                float fine = Mathf.PerlinNoise(m_NoiseSeed + 31.7f, t * 6.5f);
                float combined = slow * 0.75f + fine * 0.25f;
                targetMult = Mathf.Lerp(Mathf.Max(0.68f, minIntensityMultiplier), maxIntensityMultiplier, combined);
                break;
        }

        float blend = 1f - Mathf.Exp(-dampingSpeed * Time.deltaTime);
        m_CurrentMultiplier = Mathf.Lerp(m_CurrentMultiplier, targetMult, blend);
        m_Light.intensity = baseIntensity * m_CurrentMultiplier;
    }

    private void ScheduleNextSputter()
    {
        float minWait = Mathf.Max(0.8f, minSputterInterval);
        float maxWait = Mathf.Max(minWait + 0.5f, maxSputterInterval);
        m_NextSputterTime = Time.time + Random.Range(minWait, maxWait);
        m_SputterEndTime = m_NextSputterTime + Random.Range(0.22f, 0.65f);
        m_SputterDepth = Random.Range(minIntensityMultiplier, Mathf.Lerp(minIntensityMultiplier, 0.65f, 0.45f));
    }
}
