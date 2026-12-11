using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace HouseOfGhosts.Menu
{
    /// <summary>
    /// Night mood for the main menu, applied at runtime only (the scene file and project lighting settings are not changed;
    /// everything is restored when the menu scene unloads):
    /// cold moonlight tint, distance fog, a warm porch light with a soft breathing flicker that brightens when the player
    /// aims at ENTER THE HOUSE, a quiet lamp hum and spatial wind. One realtime light without shadows: cheap on Quest.
    /// "Reduce flashing" turns the flicker and light dips off.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MenuAtmosphere : MonoBehaviour
    {
        [SerializeField] MenuEnvironmentBinding binding;

        [Header("Fog")]
        [SerializeField] bool applyFog = true;
        [SerializeField] Color fogColor = new Color(0.055f, 0.07f, 0.085f, 1f);
        [SerializeField, Range(0f, 0.2f)] float fogDensity = 0.03f;

        [Header("Moonlight")]
        [SerializeField] Color moonColor = new Color(0.56f, 0.64f, 0.8f, 1f);
        [SerializeField, Range(0f, 2f)] float moonIntensity = 0.45f;
        [SerializeField] Color ambientColor = new Color(0.09f, 0.11f, 0.15f, 1f);

        [Header("Porch light")]
        [SerializeField] Color porchColor = new Color(1f, 0.71f, 0.42f, 1f);
        [SerializeField, Min(0f)] float porchIntensity = 2.4f;
        [SerializeField, Min(0.5f)] float porchRange = 7f;
        [SerializeField, Range(1f, 2f)] float focusBoost = 1.35f;
        [SerializeField, Range(0f, 0.2f)] float flickerAmount = 0.06f;

        Light m_Porch;
        Light m_CreatedPorch;
        float m_Focus;
        float m_FocusTarget;
        float m_Dip = 1f;
        Coroutine m_DipRoutine;

        bool m_SavedFog;
        Color m_SavedFogColor;
        float m_SavedFogDensity;
        FogMode m_SavedFogMode;
        UnityEngine.Rendering.AmbientMode m_SavedAmbientMode;
        Color m_SavedAmbient;
        Color m_SavedMoonColor;
        float m_SavedMoonIntensity;
        bool m_Applied;

        public void Initialize(MenuEnvironmentBinding environment)
        {
            binding = environment;
        }

        void Start()
        {
            ApplyLighting();
            CreatePorchLight();
            CreateAudio();
        }

        void OnDestroy()
        {
            RestoreLighting();
        }

        /// <summary>0 = normal, 1 = player is focusing the primary action.</summary>
        public void SetFocus(bool focused)
        {
            m_FocusTarget = focused ? 1f : 0f;
        }

        /// <summary>Brief porch-light dip (supernatural event). Ignored with Reduce Flashing.</summary>
        public bool DipPorchLight()
        {
            if (m_Porch == null || MenuSettings.ReduceFlashing || !isActiveAndEnabled)
                return false;
            if (m_DipRoutine != null)
                StopCoroutine(m_DipRoutine);
            m_DipRoutine = StartCoroutine(Dip());
            return true;
        }

        void Update()
        {
            if (m_Porch == null)
                return;

            m_Focus = Mathf.MoveTowards(m_Focus, m_FocusTarget, Time.unscaledDeltaTime * 2.5f);
            var flicker = 1f;
            if (!MenuSettings.ReduceFlashing)
            {
                // Slow breathing noise, never faster than a few Hz: atmospheric, not strobing.
                var noise = Mathf.PerlinNoise(Time.unscaledTime * 0.9f, 0.37f) - 0.5f;
                flicker = 1f + noise * 2f * flickerAmount;
            }
            m_Porch.intensity = porchIntensity * Mathf.Lerp(1f, focusBoost, m_Focus) * flicker * m_Dip;
        }

        IEnumerator Dip()
        {
            var elapsed = 0f;
            const float k_Down = 0.12f;
            const float k_Hold = 0.25f;
            const float k_Up = 0.6f;
            while (elapsed < k_Down + k_Hold + k_Up)
            {
                elapsed += Time.unscaledDeltaTime;
                if (elapsed < k_Down)
                    m_Dip = Mathf.Lerp(1f, 0.35f, elapsed / k_Down);
                else if (elapsed < k_Down + k_Hold)
                    m_Dip = 0.35f;
                else
                    m_Dip = Mathf.Lerp(0.35f, 1f, (elapsed - k_Down - k_Hold) / k_Up);
                yield return null;
            }
            m_Dip = 1f;
            m_DipRoutine = null;
        }

        void ApplyLighting()
        {
            m_SavedFog = RenderSettings.fog;
            m_SavedFogColor = RenderSettings.fogColor;
            m_SavedFogDensity = RenderSettings.fogDensity;
            m_SavedFogMode = RenderSettings.fogMode;
            m_SavedAmbientMode = RenderSettings.ambientMode;
            m_SavedAmbient = RenderSettings.ambientLight;
            m_Applied = true;

            if (applyFog)
            {
                RenderSettings.fog = true;
                RenderSettings.fogMode = FogMode.ExponentialSquared;
                RenderSettings.fogColor = fogColor;
                RenderSettings.fogDensity = fogDensity;
            }
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = ambientColor;

            var moon = binding != null ? binding.moonLight : null;
            if (moon != null)
            {
                m_SavedMoonColor = moon.color;
                m_SavedMoonIntensity = moon.intensity;
                moon.color = moonColor;
                moon.intensity = moonIntensity;
            }

            var camera = Camera.main;
            if (camera != null && camera.clearFlags == CameraClearFlags.SolidColor)
                camera.backgroundColor = fogColor;
        }

        void RestoreLighting()
        {
            if (!m_Applied)
                return;
            RenderSettings.fog = m_SavedFog;
            RenderSettings.fogColor = m_SavedFogColor;
            RenderSettings.fogDensity = m_SavedFogDensity;
            RenderSettings.fogMode = m_SavedFogMode;
            RenderSettings.ambientMode = m_SavedAmbientMode;
            RenderSettings.ambientLight = m_SavedAmbient;
            var moon = binding != null ? binding.moonLight : null;
            if (moon != null)
            {
                moon.color = m_SavedMoonColor;
                moon.intensity = m_SavedMoonIntensity;
            }
            if (m_CreatedPorch != null)
                Destroy(m_CreatedPorch.gameObject);
        }

        void CreatePorchLight()
        {
            if (binding == null)
                return;
            m_Porch = binding.porchLight;
            if (m_Porch == null && binding.porchLightAnchor != null)
            {
                var lightObject = new GameObject("Porch Light (runtime)");
                lightObject.transform.SetParent(binding.porchLightAnchor, false);
                m_CreatedPorch = lightObject.AddComponent<Light>();
                m_CreatedPorch.type = LightType.Point;
                m_CreatedPorch.color = porchColor;
                m_CreatedPorch.range = porchRange;
                m_CreatedPorch.shadows = LightShadows.None;
                m_CreatedPorch.renderMode = LightRenderMode.ForcePixel;
                m_Porch = m_CreatedPorch;
                CreateLampGlow(binding.porchLightAnchor);
            }
            else if (m_Porch != null)
            {
                CreateLampGlow(m_Porch.transform);
            }
            if (m_Porch != null)
                m_Porch.intensity = porchIntensity;
        }

        // A soft glow sprite so the porch light has a visible source without needing a lamp model or an extra shader.
        void CreateLampGlow(Transform anchor)
        {
            var canvasObject = new GameObject("Porch Lamp Glow", typeof(RectTransform), typeof(Canvas));
            var rect = (RectTransform)canvasObject.transform;
            rect.SetParent(anchor, false);
            rect.sizeDelta = new Vector2(100f, 100f);
            rect.localScale = Vector3.one * 0.004f;
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var glow = new GameObject("Glow", typeof(RectTransform), typeof(Image));
            glow.transform.SetParent(rect, false);
            var image = glow.GetComponent<Image>();
            image.sprite = MenuIcons.Glow;
            image.color = new Color(porchColor.r, porchColor.g, porchColor.b, 0.85f);
            image.raycastTarget = false;
            ((RectTransform)glow.transform).sizeDelta = new Vector2(100f, 100f);
            var core = new GameObject("Core", typeof(RectTransform), typeof(Image));
            core.transform.SetParent(rect, false);
            var coreImage = core.GetComponent<Image>();
            coreImage.sprite = MenuIcons.Glow;
            coreImage.color = new Color(1f, 0.93f, 0.8f, 1f);
            coreImage.raycastTarget = false;
            ((RectTransform)core.transform).sizeDelta = new Vector2(34f, 34f);
            canvasObject.AddComponent<MenuFaceCamera>();
        }

        void CreateAudio()
        {
            var audio = MenuAudio.Instance;
            if (audio == null || audio.Library == null || binding == null)
                return;

            if (m_Porch != null)
                audio.CreateLoopEmitter(audio.Library.lampHum, m_Porch.transform, AudioCategory.Ambience, 0.6f, 6f);

            var emitters = 0;
            foreach (var point in binding.windEmitters)
            {
                if (point == null)
                    continue;
                audio.CreateLoopEmitter(audio.Library.windLoop, point, AudioCategory.Ambience, 3f, 40f);
                emitters++;
            }
            if (emitters == 0 && binding.menuAnchor != null)
                audio.CreateLoopEmitter(audio.Library.windLoop, binding.menuAnchor, AudioCategory.Ambience, 4f, 40f);
        }
    }
}
