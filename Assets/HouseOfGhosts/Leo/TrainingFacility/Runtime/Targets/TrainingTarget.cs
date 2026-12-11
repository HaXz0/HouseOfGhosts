using System;
using UnityEngine;

namespace HouseOfGhosts.Training
{
    /// <summary>
    /// A fictional range target (arcade disc, pop-up panel, hologram ghost or breakable prop). It does not know any
    /// weapon: <see cref="HolyPistolShotRelay"/> hands it the real shot that struck its collider. A target can be hit
    /// once per shot and only while it is active, so duplicate collision or event reports never score twice.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TrainingTarget : MonoBehaviour
    {
        public enum State
        {
            Down,
            Rising,
            Up,
            Falling,
        }

        [Header("Identity")]
        public string targetId = "target";
        public TrainingTargetKind kind = TrainingTargetKind.Stationary;
        [Min(1)] public int basePoints = 100;

        [Header("Rings (0 = no rings)")]
        [Tooltip("Radius of the scoring face in metres. Hits within 25% score zone 3, within 60% zone 2.")]
        [Min(0f)] public float ringRadius = 0f;
        public Transform faceCenter;

        [Header("Parts")]
        [Tooltip("Solid (non-trigger) collider the shot must strike. Disabled while the target is down.")]
        public Collider hitCollider;
        [Tooltip("Rotates around its local X axis: down angle when folded, 0 when up. Leave empty for holograms.")]
        public Transform flipPivot;
        public float downAngle = 88f;
        public float flipSpeed = 320f;
        public Renderer[] glowRenderers = Array.Empty<Renderer>();
        [Tooltip("Hidden while the target is down (hologram ghosts, breakable props).")]
        public GameObject visualRoot;
        public bool hideWhenDown;

        [Header("Colours")]
        [ColorUsage(false, true)] public Color idleGlow = new Color(0.06f, 0.07f, 0.07f);
        [ColorUsage(false, true)] public Color activeGlow = new Color(0.79f, 0.61f, 0.27f);
        [ColorUsage(false, true)] public Color hitGlow = new Color(0.44f, 0.9f, 0.6f);
        [ColorUsage(false, true)] public Color blockedGlow = new Color(0.55f, 0.3f, 0.9f);

        [Header("Paranormal")]
        [Tooltip("The target is cloaked and cannot be hit until the flashlight (normal mode) lights it, like the ghost in the game.")]
        public bool requiresExposure;
        [Tooltip("Seconds the target stays vulnerable after the beam leaves it.")]
        public float exposureLinger = 0.6f;
        [Tooltip("Hologram flicker: seconds visible / seconds faded. 0 = no flicker.")]
        public float flickerVisible = 0f;
        public float flickerHidden = 0f;

        /// <summary>Range terminal toggle: glow flashes on hits.</summary>
        public static bool VisualFeedback = true;

        public event Action<TrainingTarget, TrainingHit> Hit;
        /// <summary>Raised when a shot struck the target but it was cloaked (not exposed by the flashlight).</summary>
        public event Action<TrainingTarget> Blocked;
        /// <summary>Raised when the active time ran out without a hit.</summary>
        public event Action<TrainingTarget> Expired;

        public State CurrentState => m_State;
        public bool IsUp => m_State == State.Up || m_State == State.Rising;
        public bool IsDown => m_State == State.Down;
        public bool IsExposed => !requiresExposure || m_ExposureTimer > 0f;
        public bool IsFlickerVisible => m_FlickerVisible;
        public TargetMover Mover => m_Mover;
        public int HitCount => m_HitCount;

        State m_State = State.Down;
        TargetMover m_Mover;
        MaterialPropertyBlock m_Block;
        float m_Angle;
        float m_Lifetime;
        float m_FlashTimer;
        Color m_FlashColor;
        float m_ExposureTimer;
        float m_FlickerTimer;
        bool m_FlickerVisible = true;
        int m_LastShotId = int.MinValue;
        int m_HitCount;
        bool m_Initialized;
        Color m_AppliedGlow = new Color(-1f, 0f, 0f);

        static readonly int s_EmissionId = Shader.PropertyToID("_EmissionColor");

        void Awake()
        {
            Initialize();
        }

        void Initialize()
        {
            if (m_Initialized)
                return;
            m_Initialized = true;
            m_Mover = GetComponentInParent<TargetMover>();
            m_Block = new MaterialPropertyBlock();
            m_Angle = downAngle;
            ApplyPose();
            ApplyDownState();
        }

        void Update()
        {
            Tick(Time.deltaTime);
        }

        /// <summary>Raises the target. <paramref name="lifetime"/> &gt; 0 lowers it again after that many seconds (reactive targets).</summary>
        public void Activate(float lifetime = 0f)
        {
            Initialize();
            m_Lifetime = lifetime;
            m_ExposureTimer = 0f;
            m_FlickerTimer = 0f;
            m_FlickerVisible = true;
            if (m_State == State.Up || m_State == State.Rising)
                return;
            m_State = flipPivot != null ? State.Rising : State.Up;
            if (flipPivot == null)
                m_Angle = 0f;
            if (visualRoot != null)
                visualRoot.SetActive(true);
            if (hitCollider != null)
                hitCollider.enabled = true;
            RefreshGlow();
        }

        public void Deactivate(bool instant = false)
        {
            Initialize();
            m_Lifetime = 0f;
            if (m_State == State.Down)
                return;
            if (hitCollider != null)
                hitCollider.enabled = false;
            if (instant || flipPivot == null)
            {
                m_State = State.Down;
                m_Angle = downAngle;
                ApplyPose();
                ApplyDownState();
            }
            else
            {
                m_State = State.Falling;
            }
            RefreshGlow();
        }

        /// <summary>Puts the target back to its folded start state and forgets earlier shots.</summary>
        public void ResetTarget()
        {
            Initialize();
            Deactivate(true);
            m_LastShotId = int.MinValue;
            m_HitCount = 0;
            m_FlashTimer = 0f;
            m_ExposureTimer = 0f;
            if (m_Mover != null)
                m_Mover.ResetMotion();
            RefreshGlow();
        }

        /// <summary>Called every frame while a flashlight beam (normal mode) covers the target.</summary>
        public void ReportExposed()
        {
            m_ExposureTimer = Mathf.Max(0.05f, exposureLinger);
        }

        /// <summary>
        /// A real weapon shot struck this target's collider. Returns true when the hit counts.
        /// The same shot id is never accepted twice.
        /// </summary>
        public bool ReceiveShot(int shotId, Vector3 point, Vector3 normal, float time)
        {
            Initialize();
            if (shotId == m_LastShotId)
                return false;
            if (m_State != State.Up && m_State != State.Rising)
                return false;
            if (!m_FlickerVisible)
                return false;
            if (!IsExposed)
            {
                m_LastShotId = shotId;
                Flash(blockedGlow, 0.35f);
                Blocked?.Invoke(this);
                return false;
            }

            m_LastShotId = shotId;
            m_HitCount++;
            var hit = new TrainingHit
            {
                targetId = targetId,
                shotId = shotId,
                position = point,
                normal = normal,
                time = time,
                basePoints = basePoints,
                zone = ZoneFor(point),
                target = this,
            };
            Flash(hitGlow, 0.22f);
            Hit?.Invoke(this, hit);
            return true;
        }

        /// <summary>3 = bullseye, 2 = inner ring, 1 = outer ring or a target without rings.</summary>
        public int ZoneFor(Vector3 worldPoint)
        {
            if (ringRadius <= 0.001f)
                return 1;
            var center = faceCenter != null ? faceCenter : transform;
            var local = center.InverseTransformPoint(worldPoint);
            local.z = 0f;
            var scale = center.lossyScale;
            var distance = new Vector2(local.x * scale.x, local.y * scale.y).magnitude;
            var normalized = distance / ringRadius;
            if (normalized <= 0.25f)
                return 3;
            return normalized <= 0.6f ? 2 : 1;
        }

        /// <summary>Advances animation and timers. Public so tests can step a target without waiting for frames.</summary>
        public void Tick(float deltaTime)
        {
            if (!m_Initialized)
                Initialize();

            if (m_State == State.Rising)
            {
                m_Angle = Mathf.MoveTowards(m_Angle, 0f, flipSpeed * deltaTime);
                ApplyPose();
                if (m_Angle <= 0.01f)
                    m_State = State.Up;
            }
            else if (m_State == State.Falling)
            {
                m_Angle = Mathf.MoveTowards(m_Angle, downAngle, flipSpeed * deltaTime);
                ApplyPose();
                if (m_Angle >= downAngle - 0.01f)
                {
                    m_State = State.Down;
                    ApplyDownState();
                }
            }

            if (m_ExposureTimer > 0f)
            {
                m_ExposureTimer -= deltaTime;
                if (m_ExposureTimer <= 0f)
                    RefreshGlow();
            }

            if (IsUp && flickerVisible > 0f && flickerHidden > 0f)
            {
                m_FlickerTimer += deltaTime;
                var period = flickerVisible + flickerHidden;
                var visible = m_FlickerTimer % period < flickerVisible;
                if (visible != m_FlickerVisible)
                {
                    m_FlickerVisible = visible;
                    if (visualRoot != null)
                        visualRoot.SetActive(visible);
                    if (hitCollider != null)
                        hitCollider.enabled = visible;
                }
            }

            if (m_FlashTimer > 0f)
            {
                m_FlashTimer -= deltaTime;
                if (m_FlashTimer <= 0f)
                    RefreshGlow();
            }

            if (m_Lifetime > 0f && m_State == State.Up)
            {
                m_Lifetime -= deltaTime;
                if (m_Lifetime <= 0f)
                {
                    Deactivate();
                    Expired?.Invoke(this);
                }
            }
        }

        void Flash(Color color, float seconds)
        {
            if (!VisualFeedback)
                return;
            m_FlashColor = color;
            m_FlashTimer = seconds;
            SetGlow(color);
        }

        void RefreshGlow()
        {
            if (m_FlashTimer > 0f)
            {
                SetGlow(m_FlashColor);
                return;
            }
            if (!IsUp)
                SetGlow(idleGlow);
            else if (requiresExposure && !IsExposed)
                SetGlow(Color.Lerp(idleGlow, blockedGlow, 0.45f));
            else
                SetGlow(activeGlow);
        }

        void SetGlow(Color color)
        {
            if (m_Block == null || color == m_AppliedGlow)
                return;
            m_AppliedGlow = color;
            for (var index = 0; index < glowRenderers.Length; index++)
            {
                var glowRenderer = glowRenderers[index];
                if (glowRenderer == null)
                    continue;
                glowRenderer.GetPropertyBlock(m_Block);
                m_Block.SetColor(s_EmissionId, color);
                glowRenderer.SetPropertyBlock(m_Block);
            }
        }

        void ApplyPose()
        {
            if (flipPivot != null)
                flipPivot.localRotation = Quaternion.Euler(m_Angle, 0f, 0f);
        }

        void ApplyDownState()
        {
            if (hitCollider != null)
                hitCollider.enabled = false;
            if (visualRoot != null && hideWhenDown)
                visualRoot.SetActive(false);
            RefreshGlow();
        }
    }
}
