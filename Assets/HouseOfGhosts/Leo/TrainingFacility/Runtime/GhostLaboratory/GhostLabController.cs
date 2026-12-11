using System;
using UnityEngine;

namespace HouseOfGhosts.Training
{
    public enum GhostLabScenario
    {
        Sandbox,
        DetectStationary,
        ObserveMoving,
        LocateIntermittent,
        FlashlightCapture,
        PistolCapture,
        FullCapture,
    }

    public enum GhostLabState
    {
        Idle,
        Running,
        Completed,
        Unavailable,
    }

    /// <summary>
    /// The paranormal laboratory. It practises the game's real ghost-hunting code on one of Khamid's
    /// <c>GhostTarget</c> test dummies: Leo's flashlight plus Khamid's <c>FlashlightCaptureDetector</c> light and slow
    /// her, the flashlight burn (the real <c>requiredCaptureDuration</c>) or one Holy Pistol shot captures her.
    /// Movement comes from <see cref="TrainingGhostMotor"/>, not from the game's GhostAI. The ghost cannot hurt the
    /// player and the emergency reset always returns the room to its start state.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class GhostLabController : MonoBehaviour
    {
        public static readonly string[] ScenarioNames =
        {
            "SANDBOX", "DETECT", "OBSERVE", "LOCATE", "FLASHLIGHT BURN", "PISTOL BANISH", "FULL CAPTURE",
        };

        public static readonly string[] ScenarioDescriptions =
        {
            "Free experimentation. Set the ghost up with the controls below. She comes back a few seconds after a capture.",
            "A calm ghost stands in the containment area. Find her with the flashlight and keep the beam on her for 2 seconds.",
            "The ghost wanders. Keep the beam on her for 4 seconds in total. Notice how the light slows her down.",
            "The ghost appears and disappears in different places. Catch her in the beam on 3 separate appearances.",
            "Capture with light only: hold the normal beam on her until she burns out. This is slow on purpose.",
            "Find her with the flashlight in one hand and banish her with one Holy Pistol shot from the other. A shot only hits a ghost you can see.",
            "The real thing: dim room, evasive ghost that fades in and out. Capture her any way you can.",
        };

        [Header("Scene")]
        public GhostTarget ghost;
        public TrainingGhostMotor motor;
        public Transform ghostHome;
        public TrainingZone containment;
        public TrainingZone roomZone;
        public Light[] roomLights = Array.Empty<Light>();
        [Tooltip("Light intensity multipliers for Bright / Dim / Dark.")]
        public float[] lightLevels = { 1f, 0.35f, 0.08f };
        public TrainingEquipmentStation[] stations = Array.Empty<TrainingEquipmentStation>();
        public AudioSource containmentHum;
        [Tooltip("Seconds until the sandbox ghost comes back after a capture.")]
        public float sandboxRespawnDelay = 3.5f;

        public event Action Changed;
        public event Action<GhostLabController> ScenarioCompleted;

        public GhostLabState State => m_State;
        public GhostLabScenario Scenario => m_Scenario;
        public TrainingGhostBehaviour Behaviour => m_Behaviour;
        public TrainingGhostVisibility Visibility => m_Visibility;
        public int SpeedPreset => m_Speed;
        public int Lighting => m_Lighting;
        public string StatusMessage => m_Status;
        public int Captures => m_Captures;
        /// <summary>0..1 progress of the running scenario's goal (beam time, appearances, or the real capture progress).</summary>
        public float GoalProgress => m_GoalProgress;
        public bool IsSupported => ghost != null && motor != null;

        static readonly float[] k_Speeds = { 0.55f, 0.95f, 1.5f };

        GhostLabState m_State = GhostLabState.Idle;
        GhostLabScenario m_Scenario = GhostLabScenario.Sandbox;
        TrainingGhostBehaviour m_Behaviour = TrainingGhostBehaviour.Passive;
        TrainingGhostVisibility m_Visibility = TrainingGhostVisibility.Solid;
        int m_Speed = 1;
        int m_Lighting;
        string m_Status = "Idle";
        float[] m_BaseIntensity = Array.Empty<float>();
        float m_BeamTime;
        int m_Appearances;
        bool m_WasLit;
        bool m_CapturedByPistol;
        int m_Captures;
        float m_GoalProgress;
        float m_RespawnTimer = -1f;
        float m_UiTimer;
        bool m_Hooked;
        float m_TargetLight = 1f;
        float m_CurrentLight = 1f;

        void Awake()
        {
            m_BaseIntensity = new float[roomLights.Length];
            for (var index = 0; index < roomLights.Length; index++)
                m_BaseIntensity[index] = roomLights[index] != null ? roomLights[index].intensity : 0f;
        }

        void Start()
        {
            Hook();
            if (!IsSupported)
            {
                m_State = GhostLabState.Unavailable;
                m_Status = "Ghost training target not found in this scene.";
            }
            else
            {
                ghost.SetSuppressAutoDummyRespawn(true);
                ghost.gameObject.SetActive(false);
            }
            Changed?.Invoke();
        }

        void OnDestroy()
        {
            if (m_Hooked && ghost != null)
            {
                ghost.onGhostCaptured.RemoveListener(OnCaptured);
                ghost.onCapturedByHolyPistol.RemoveListener(OnPistolCapture);
            }
        }

        void Hook()
        {
            if (m_Hooked || ghost == null)
                return;
            m_Hooked = true;
            ghost.onGhostCaptured.AddListener(OnCaptured);
            ghost.onCapturedByHolyPistol.AddListener(OnPistolCapture);
        }

        // ---------- Configuration (sandbox) ----------

        public void SetBehaviour(TrainingGhostBehaviour value) { m_Behaviour = value; ApplyGhostSettings(); Changed?.Invoke(); }
        public void SetVisibility(TrainingGhostVisibility value) { m_Visibility = value; ApplyGhostSettings(); Changed?.Invoke(); }
        public void SetSpeed(int preset) { m_Speed = Mathf.Clamp(preset, 0, 2); ApplyGhostSettings(); Changed?.Invoke(); }

        public void SetLighting(int level)
        {
            m_Lighting = Mathf.Clamp(level, 0, 2);
            m_TargetLight = lightLevels[Mathf.Clamp(m_Lighting, 0, lightLevels.Length - 1)];
            Changed?.Invoke();
        }

        void ApplyGhostSettings()
        {
            if (motor == null)
                return;
            motor.behaviour = m_Behaviour;
            motor.visibility = m_Visibility;
            motor.speed = k_Speeds[m_Speed];
            motor.area = containment;
        }

        // ---------- Scenarios ----------

        public bool StartScenario(GhostLabScenario scenario)
        {
            Hook();
            if (!IsSupported)
            {
                m_State = GhostLabState.Unavailable;
                m_Status = "Ghost training target not found in this scene.";
                Changed?.Invoke();
                return false;
            }

            m_Scenario = scenario;
            switch (scenario)
            {
                case GhostLabScenario.DetectStationary: Preset(TrainingGhostBehaviour.Passive, TrainingGhostVisibility.Solid, 1, 1); break;
                case GhostLabScenario.ObserveMoving: Preset(TrainingGhostBehaviour.Wander, TrainingGhostVisibility.Solid, 1, 1); break;
                case GhostLabScenario.LocateIntermittent: Preset(TrainingGhostBehaviour.Wander, TrainingGhostVisibility.Intermittent, 0, 1); break;
                case GhostLabScenario.FlashlightCapture: Preset(TrainingGhostBehaviour.Wander, TrainingGhostVisibility.Solid, 0, 1); break;
                case GhostLabScenario.PistolCapture: Preset(TrainingGhostBehaviour.Wander, TrainingGhostVisibility.Solid, 1, 1); break;
                case GhostLabScenario.FullCapture: Preset(TrainingGhostBehaviour.Evasive, TrainingGhostVisibility.Flicker, 1, 2); break;
            }

            m_BeamTime = 0f;
            m_Appearances = 0;
            m_WasLit = false;
            m_CapturedByPistol = false;
            m_GoalProgress = 0f;
            m_RespawnTimer = -1f;
            SpawnGhost();
            m_State = GhostLabState.Running;
            m_Status = ScenarioNames[(int)scenario];
            if (containmentHum != null && !containmentHum.isPlaying)
                containmentHum.Play();
            TrainingAudio.Play(TrainingSound.GhostEnergy, ghost.transform.position, 0.7f);
            Changed?.Invoke();
            return true;
        }

        void Preset(TrainingGhostBehaviour behaviour, TrainingGhostVisibility visibility, int speed, int lighting)
        {
            m_Behaviour = behaviour;
            m_Visibility = visibility;
            m_Speed = speed;
            SetLighting(lighting);
        }

        /// <summary>Brings the ghost back at a fresh position without changing the scenario.</summary>
        public void Respawn()
        {
            if (!IsSupported)
                return;
            SpawnGhost();
            if (m_State != GhostLabState.Running)
            {
                m_State = GhostLabState.Running;
                m_Scenario = GhostLabScenario.Sandbox;
                m_Status = ScenarioNames[0];
            }
            Changed?.Invoke();
        }

        void SpawnGhost()
        {
            ghost.gameObject.SetActive(true);
            ghost.SetSuppressAutoDummyRespawn(true);
            ghost.ResetTarget();
            ApplyGhostSettings();
            var position = ghostHome != null ? ghostHome.position : containment.center;
            if (m_Behaviour != TrainingGhostBehaviour.Passive)
            {
                var random = motor.RandomPoint();
                position = new Vector3(random.x, position.y, random.z);
            }
            motor.transform.position = new Vector3(position.x, ghostHome != null ? ghostHome.position.y : position.y, position.z);
            motor.Teleport(motor.transform.position);
            motor.enabled = true;
        }

        /// <summary>
        /// Emergency reset: ends the exercise, removes the ghost, restores the lights, recalls the lab's equipment and
        /// leaves the room ready to use. Safe to press at any time, any number of times.
        /// </summary>
        public void EmergencyReset()
        {
            m_RespawnTimer = -1f;
            m_GoalProgress = 0f;
            if (ghost != null)
            {
                if (ghost.gameObject.activeSelf)
                    ghost.ResetTarget();
                ghost.gameObject.SetActive(false);
            }
            if (motor != null)
                motor.enabled = false;
            m_Lighting = 0;
            m_TargetLight = lightLevels.Length > 0 ? lightLevels[0] : 1f;
            m_CurrentLight = m_TargetLight;
            ApplyLight(m_CurrentLight);
            if (containmentHum != null)
                containmentHum.Stop();
            for (var index = 0; index < stations.Length; index++)
            {
                if (stations[index] != null)
                    stations[index].Recall();
            }
            m_Scenario = GhostLabScenario.Sandbox;
            m_State = IsSupported ? GhostLabState.Idle : GhostLabState.Unavailable;
            m_Status = IsSupported ? "Idle" : "Ghost training target not found in this scene.";
            TrainingAudio.Play(TrainingSound.Reset, transform.position);
            Changed?.Invoke();
        }

        void Update()
        {
            Tick(Time.deltaTime);
        }

        /// <summary>Advances scenario goals and the gradual light change. Public so tests can step it.</summary>
        public void Tick(float deltaTime)
        {
            if (deltaTime <= 0f)
                return;

            // Lights change gradually, never as a flash.
            if (!Mathf.Approximately(m_CurrentLight, m_TargetLight))
            {
                m_CurrentLight = Mathf.MoveTowards(m_CurrentLight, m_TargetLight, deltaTime * 0.8f);
                ApplyLight(m_CurrentLight);
            }

            if (m_State != GhostLabState.Running || ghost == null)
                return;

            // Nothing moves while the player is somewhere else in the facility.
            var playerNear = !TrainingPlayer.HasPlayer || roomZone.size.sqrMagnitude < 0.01f || roomZone.ContainsXZ(TrainingPlayer.HeadPosition, 1.5f);
            if (motor != null && motor.enabled != playerNear && ghost.gameObject.activeSelf)
                motor.enabled = playerNear;

            if (m_RespawnTimer >= 0f)
            {
                m_RespawnTimer -= deltaTime;
                if (m_RespawnTimer < 0f)
                    SpawnGhost();
                return;
            }

            var lit = ghost.isActiveAndEnabled && ghost.IsIlluminated;
            if (lit)
                m_BeamTime += deltaTime;
            // One count per appearance: she has to vanish before the next one can count.
            if (lit && !m_WasLit)
            {
                m_Appearances++;
                m_WasLit = true;
            }
            if (motor != null && motor.IsHiddenNow)
                m_WasLit = false;

            switch (m_Scenario)
            {
                case GhostLabScenario.DetectStationary:
                    m_GoalProgress = Mathf.Clamp01(m_BeamTime / 2f);
                    if (m_BeamTime >= 2f) Complete("Ghost detected.");
                    break;
                case GhostLabScenario.ObserveMoving:
                    m_GoalProgress = Mathf.Clamp01(m_BeamTime / 4f);
                    if (m_BeamTime >= 4f) Complete("Observation complete.");
                    break;
                case GhostLabScenario.LocateIntermittent:
                    m_GoalProgress = Mathf.Clamp01(m_Appearances / 3f);
                    if (m_Appearances >= 3) Complete("Located 3 times.");
                    break;
                default:
                    m_GoalProgress = ghost.CurrentProgressNormalized;
                    break;
            }

            m_UiTimer += deltaTime;
            if (m_UiTimer >= 0.25f)
            {
                m_UiTimer = 0f;
                Changed?.Invoke();
            }
        }

        void OnPistolCapture() => m_CapturedByPistol = true;

        void OnCaptured()
        {
            m_Captures++;
            if (m_State != GhostLabState.Running)
                return;
            switch (m_Scenario)
            {
                case GhostLabScenario.FlashlightCapture:
                    if (m_CapturedByPistol)
                    {
                        // Valid capture, but not the exercise: bring her back and say why.
                        m_CapturedByPistol = false;
                        m_Status = "That was the pistol. This exercise is light only.";
                        m_RespawnTimer = sandboxRespawnDelay;
                        Changed?.Invoke();
                    }
                    else
                    {
                        Complete("Captured with the flashlight.");
                    }
                    break;
                case GhostLabScenario.PistolCapture:
                    if (m_CapturedByPistol)
                    {
                        Complete("Banished with the Holy Pistol.");
                    }
                    else
                    {
                        m_Status = "Captured with light. Now try the pistol.";
                        m_RespawnTimer = sandboxRespawnDelay;
                        Changed?.Invoke();
                    }
                    break;
                case GhostLabScenario.FullCapture:
                    Complete(m_CapturedByPistol ? "Ghost banished." : "Ghost captured.");
                    break;
                default:
                    // Sandbox and observation scenarios: she simply comes back.
                    m_CapturedByPistol = false;
                    m_RespawnTimer = sandboxRespawnDelay;
                    Changed?.Invoke();
                    break;
            }
        }

        void Complete(string message)
        {
            m_State = GhostLabState.Completed;
            m_Status = message;
            m_GoalProgress = 1f;
            if (motor != null)
                motor.enabled = false;
            SetLighting(0);
            TrainingAudio.Play(TrainingSound.ModuleComplete, transform.position, 0.8f);
            Changed?.Invoke();
            ScenarioCompleted?.Invoke(this);
        }

        void ApplyLight(float multiplier)
        {
            for (var index = 0; index < roomLights.Length; index++)
            {
                if (roomLights[index] != null && index < m_BaseIntensity.Length)
                    roomLights[index].intensity = m_BaseIntensity[index] * multiplier;
            }
        }
    }
}
