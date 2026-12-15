using UnityEngine;

namespace HouseOfGhosts.Pointer
{
    /// <summary>
    /// Look and feel of the laser pointer. One asset lives in Resources/HouseOfGhostsLaserPointer/LaserPointerStyle;
    /// change it in the Inspector, also while the game is running in the Editor. When the asset is missing the
    /// defaults below are used, so the pointer still works.
    /// </summary>
    [CreateAssetMenu(menuName = "House of Ghosts/Laser Pointer Style", fileName = "LaserPointerStyle")]
    public sealed class LaserPointerStyle : ScriptableObject
    {
        public const string ResourcePath = "HouseOfGhostsLaserPointer/LaserPointerStyle";
        public const string BeamShaderName = "House of Ghosts/Laser Pointer Beam";
        public const string CursorShaderName = "House of Ghosts/Laser Pointer Cursor";

        [Header("Colours (a cold spirit light, so it stands out against the warm gold and ivory of the menus)")]
        [Tooltip("Bright centre of the beam and of the cursor.")]
        public Color core = new Color(0.90f, 1f, 0.98f, 1f);
        [Tooltip("Glow around the beam and colour of the cursor ring. Alpha sets how strong the glow is.")]
        public Color glow = new Color(0.20f, 0.92f, 0.82f, 0.9f);
        [Tooltip("Dark rim that keeps the pointer readable on bright surfaces. Alpha sets how strong it is.")]
        public Color rim = new Color(0.03f, 0.035f, 0.045f, 0.62f);

        [Header("Beam")]
        [Tooltip("Total beam width for every metre between the eye and that part of the beam. Keeps the far end visible.")]
        [Min(0.0005f)] public float beamWidthPerMetre = 0.013f;
        [Min(0.001f)] public float beamMinWidth = 0.007f;
        [Min(0.001f)] public float beamMaxWidth = 0.04f;
        [Tooltip("Part of the beam width that is the bright centre.")]
        [Range(0.05f, 0.8f)] public float beamCore = 0.22f;
        [Tooltip("How far in front of the controller the beam starts, in metres.")]
        [Min(0f)] public float beamStartOffset = 0.04f;
        [Tooltip("Length over which the beam fades in at the hand, in metres.")]
        [Min(0.001f)] public float beamStartFade = 0.12f;
        [Tooltip("Brightness of the beam where it reaches the cursor. Lower makes the cursor stand out more.")]
        [Range(0.05f, 1f)] public float beamEndBrightness = 0.8f;
        [Tooltip("Strength of the slow light that travels along the beam. 0 turns it off.")]
        [Range(0f, 0.5f)] public float shimmer = 0.12f;
        [Tooltip("Speed of that light, in metres per second.")]
        [Min(0f)] public float shimmerSpeed = 0.9f;

        [Header("Cursor")]
        [Tooltip("Cursor radius for every metre between the eye and the cursor, so it looks the same size at any distance.")]
        [Min(0.001f)] public float cursorRadiusPerMetre = 0.026f;
        [Min(0.001f)] public float cursorMinRadius = 0.006f;
        [Min(0.001f)] public float cursorMaxRadius = 0.09f;
        [Tooltip("How far the cursor floats in front of the surface, in metres.")]
        [Min(0f)] public float cursorLift = 0.0015f;

        [Header("Behaviour")]
        [Tooltip("Seconds to appear.")]
        [Min(0f)] public float fadeInTime = 0.06f;
        [Tooltip("Seconds to disappear.")]
        [Min(0f)] public float fadeOutTime = 0.14f;
        [Tooltip("The pointer already appears this far outside the edge of a menu, in metres, so it is easy to find the menu.")]
        [Min(0f)] public float aimMargin = 0.06f;
        [Tooltip("Opacity while the pointer is on a menu but not on anything that can be pressed.")]
        [Range(0.1f, 1f)] public float aimOpacity = 0.8f;
        [Tooltip("How fast the cursor ring closes on something that can be pressed.")]
        [Min(1f)] public float hoverSpeed = 16f;
        [Tooltip("How fast the cursor reacts to the trigger.")]
        [Min(1f)] public float pressSpeed = 30f;
        [Tooltip("Seconds the ring that spreads out on a press takes.")]
        [Min(0.05f)] public float rippleTime = 0.32f;

        [Header("Rendering")]
        [Tooltip("Menus are drawn in sorting order. The pointer must be above every menu (pause menu: 30) and below the screen fader (32000).")]
        public int sortingOrder = 31000;
        public Shader beamShader;
        public Shader cursorShader;

        static LaserPointerStyle s_Current;

        /// <summary>Counts up whenever the asset is edited, so running pointers pick the change up.</summary>
        public int Version { get; private set; }

        /// <summary>The asset in Resources, or built-in defaults when there is none.</summary>
        public static LaserPointerStyle Current
        {
            get
            {
                if (s_Current != null)
                    return s_Current;

                s_Current = Resources.Load<LaserPointerStyle>(ResourcePath);
                if (s_Current == null)
                {
                    s_Current = CreateInstance<LaserPointerStyle>();
                    s_Current.name = "LaserPointerStyle (defaults)";
                    s_Current.hideFlags = HideFlags.HideAndDontSave;
                }
                return s_Current;
            }
        }

        public Shader BeamShader => beamShader != null ? beamShader : FindShader(BeamShaderName);
        public Shader CursorShader => cursorShader != null ? cursorShader : FindShader(CursorShaderName);

        // Sprites/Default is in every build, so a missing shader gives a plain pointer instead of a pink one.
        static Shader FindShader(string shaderName)
        {
            var shader = Shader.Find(shaderName);
            return shader != null ? shader : Shader.Find("Sprites/Default");
        }

        void OnValidate()
        {
            beamMaxWidth = Mathf.Max(beamMaxWidth, beamMinWidth);
            cursorMaxRadius = Mathf.Max(cursorMaxRadius, cursorMinRadius);
            Version++;
        }
    }
}
