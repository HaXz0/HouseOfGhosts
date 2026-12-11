using System;
using HouseOfGhosts.Menu;
using UnityEngine;

namespace HouseOfGhosts.Training
{
    public enum InvestigationStep
    {
        Idle,
        Equip,
        Enter,
        Search,
        Capture,
        Return,
        Done,
    }

    /// <summary>
    /// The final exercise: a short investigation in the mock house that strings the real mechanics together.
    /// Take the flashlight and pistol, enter, find the training ghost (by listening and with the beam), capture her
    /// with the real capture code, walk back out. Spawn room and lighting are randomised, the run is timed, and
    /// Reset restores everything without reloading the scene. The ghost is a harmless <c>GhostTarget</c> test dummy;
    /// the game's GhostAI and round system are not used here.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class InvestigationSimulationController : MonoBehaviour
    {
        [Header("Ghost")]
        public GhostTarget ghost;
        public TrainingGhostMotor motor;
        [Tooltip("One spawn point per room; the matching zone keeps the ghost inside that room.")]
        public Transform[] ghostSpawns = Array.Empty<Transform>();
        public TrainingZone[] spawnRooms = Array.Empty<TrainingZone>();
        [Tooltip("Looping 3D sound on the ghost so she can be located by ear, like in the game.")]
        public AudioSource ghostVoice;

        [Header("Player and zones")]
        public BeltSlot flashlightSlot;
        public BeltSlot pistolSlot;
        public TrainingZone houseZone;
        public TrainingZone exitZone;

        [Header("House")]
        [Tooltip("Lamps that may be on or off in a randomised run.")]
        public Light[] houseLights = Array.Empty<Light>();
        [Tooltip("Lamp used for the optional flicker event near the ghost. Never flashes when 'reduce flashing' is on.")]
        public Light eventLight;
        public GameObject resetRoot;

        [Header("Options")]
        public bool randomLighting = true;
        public bool supernaturalEvents = true;
        [Tooltip("Seconds for grade S / A / B. Slower is C.")]
        public Vector3 gradeTimes = new Vector3(90f, 150f, 240f);

        public event Action Changed;
        public event Action<InvestigationSimulationController, bool> Finished;

        public InvestigationStep Step => m_Step;
        public bool IsRunning => m_Step != InvestigationStep.Idle && m_Step != InvestigationStep.Done;
        public float Elapsed => m_Elapsed;
        public string StatusMessage => m_Status;
        public RangeGrade LastGrade => m_Grade;
        public float LastTime => m_LastTime;
        public bool LastCaptureByPistol => m_ByPistol;
        public bool HasResult => m_HasResult;
        public int LastSpawnIndex => m_SpawnIndex;
        public bool IsSupported => ghost != null && motor != null && ghostSpawns.Length > 0;

        InvestigationStep m_Step = InvestigationStep.Idle;
        System.Random m_Random = new System.Random();
        float[] m_BaseIntensity = Array.Empty<float>();
        bool[] m_BaseEnabled = Array.Empty<bool>();
        float m_Elapsed;
        float m_LastTime;
        float m_UiTimer;
        float m_EventTimer;
        float m_EventBase;
        float m_FlickerTime;
        string m_Status = "Ready";
        RangeGrade m_Grade = RangeGrade.None;
        bool m_ByPistol;
        bool m_HasResult;
        bool m_Hooked;
        int m_SpawnIndex = -1;
        float m_LitTime;

        public void SetSeed(int seed) => m_Random = new System.Random(seed);

        void Awake()
        {
            m_BaseIntensity = new float[houseLights.Length];
            m_BaseEnabled = new bool[houseLights.Length];
            for (var index = 0; index < houseLights.Length; index++)
            {
                if (houseLights[index] == null)
                    continue;
                m_BaseIntensity[index] = houseLights[index].intensity;
                m_BaseEnabled[index] = houseLights[index].enabled;
            }
            if (eventLight != null)
                m_EventBase = eventLight.intensity;
        }

        void Start()
        {
            Hook();
            if (ghost != null)
            {
                ghost.SetSuppressAutoDummyRespawn(true);
                ghost.gameObject.SetActive(false);
            }
            if (!IsSupported)
                m_Status = "Simulation ghost not found in this scene.";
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

        /// <summary>Starts a fresh run. A run that is already going is reset first.</summary>
        public bool StartExercise()
        {
            Hook();
            if (!IsSupported)
            {
                m_Status = "Simulation ghost not found in this scene.";
                Changed?.Invoke();
                return false;
            }
            RestoreHouse();

            m_SpawnIndex = m_Random.Next(ghostSpawns.Length);
            var spawn = ghostSpawns[m_SpawnIndex];
            ghost.gameObject.SetActive(true);
            ghost.SetSuppressAutoDummyRespawn(true);
            ghost.ResetTarget();
            motor.area = m_SpawnIndex < spawnRooms.Length ? spawnRooms[m_SpawnIndex] : houseZone;
            motor.behaviour = TrainingGhostBehaviour.Wander;
            motor.visibility = TrainingGhostVisibility.Solid;
            motor.speed = 0.6f;
            motor.transform.position = spawn.position;
            motor.Teleport(spawn.position);
            motor.enabled = true;
            if (ghostVoice != null)
                ghostVoice.Play();

            if (randomLighting)
            {
                for (var index = 0; index < houseLights.Length; index++)
                {
                    if (houseLights[index] != null)
                        houseLights[index].enabled = m_BaseEnabled[index] && m_Random.NextDouble() > 0.4;
                }
            }

            m_Elapsed = 0f;
            m_LitTime = 0f;
            m_ByPistol = false;
            m_HasResult = false;
            m_EventTimer = 6f;
            m_FlickerTime = 0f;
            SetStep(InvestigationStep.Equip, "Take your flashlight and Holy Pistol.");
            return true;
        }

        /// <summary>Stops the run and restores the house, lights, ghost and doors. Works in every state.</summary>
        public void ResetExercise()
        {
            var wasRunning = IsRunning;
            RestoreHouse();
            m_Elapsed = 0f;
            SetStep(InvestigationStep.Idle, IsSupported ? "Ready" : "Simulation ghost not found in this scene.");
            TrainingAudio.Play(TrainingSound.Reset, transform.position);
            if (wasRunning)
                Finished?.Invoke(this, false);
        }

        void RestoreHouse()
        {
            if (ghost != null)
            {
                if (ghost.gameObject.activeSelf)
                    ghost.ResetTarget();
                ghost.gameObject.SetActive(false);
            }
            if (motor != null)
                motor.enabled = false;
            if (ghostVoice != null)
                ghostVoice.Stop();
            for (var index = 0; index < houseLights.Length; index++)
            {
                if (houseLights[index] == null)
                    continue;
                houseLights[index].enabled = m_BaseEnabled[index];
                houseLights[index].intensity = m_BaseIntensity[index];
            }
            if (eventLight != null)
                eventLight.intensity = m_EventBase;
            TrainingUtil.ResetAllIn(resetRoot);
        }

        void Update()
        {
            Tick(Time.deltaTime);
        }

        /// <summary>Advances the exercise. Public so tests can step it.</summary>
        public void Tick(float deltaTime)
        {
            if (!IsRunning || deltaTime <= 0f)
                return;
            m_Elapsed += deltaTime;

            var head = TrainingPlayer.HasPlayer ? TrainingPlayer.HeadPosition : Vector3.positiveInfinity;
            var inHouse = TrainingPlayer.HasPlayer && houseZone.ContainsXZ(head);

            switch (m_Step)
            {
                case InvestigationStep.Equip:
                    if (HasEquipment())
                        SetStep(InvestigationStep.Enter, "Enter the house through the front door.");
                    break;
                case InvestigationStep.Enter:
                    if (inHouse)
                        SetStep(InvestigationStep.Search, "Find the ghost. Listen, and sweep the rooms with your flashlight.");
                    break;
                case InvestigationStep.Search:
                    if (ghost.isActiveAndEnabled && ghost.IsIlluminated)
                    {
                        m_LitTime += deltaTime;
                        if (m_LitTime >= 0.5f)
                            SetStep(InvestigationStep.Capture, "Ghost found. Keep her lit and banish her with the Holy Pistol, or burn her out with the beam.");
                    }
                    break;
                case InvestigationStep.Return:
                    if (TrainingPlayer.HasPlayer && exitZone.ContainsXZ(head))
                        Complete();
                    break;
            }

            UpdateEvents(deltaTime, inHouse);

            m_UiTimer += deltaTime;
            if (m_UiTimer >= 1f)
            {
                m_UiTimer = 0f;
                Changed?.Invoke();
            }
        }

        /// <summary>True when both tools are with the player: in a hand or on the belt.</summary>
        public bool HasEquipment()
        {
            return SlotReady(flashlightSlot) && SlotReady(pistolSlot);
        }

        static bool SlotReady(BeltSlot slot)
        {
            // A missing slot never blocks the exercise.
            return slot == null || slot.Item == null || slot.IsHolstered || slot.Item.isSelected;
        }

        void UpdateEvents(float deltaTime, bool inHouse)
        {
            if (eventLight == null)
                return;
            var allowed = supernaturalEvents && TrainingFacilityManager.OptionalEffects && !MenuSettings.ReduceFlashing;
            if (m_FlickerTime > 0f)
            {
                m_FlickerTime -= deltaTime;
                // A slow, soft dip in brightness; no strobing.
                var wave = 0.55f + 0.45f * Mathf.Sin(m_FlickerTime * 9f);
                eventLight.intensity = m_FlickerTime > 0f && allowed ? m_EventBase * wave : m_EventBase;
                return;
            }
            if (!allowed || !inHouse || (m_Step != InvestigationStep.Search && m_Step != InvestigationStep.Capture))
                return;
            m_EventTimer -= deltaTime;
            if (m_EventTimer <= 0f)
            {
                m_EventTimer = 14f + (float)m_Random.NextDouble() * 10f;
                m_FlickerTime = 1.6f;
                TrainingAudio.Play(TrainingSound.GhostEnergy, eventLight.transform.position, 0.5f);
            }
        }

        void OnPistolCapture() => m_ByPistol = true;

        void OnCaptured()
        {
            if (!IsRunning)
                return;
            if (ghostVoice != null)
                ghostVoice.Stop();
            if (motor != null)
                motor.enabled = false;
            SetStep(InvestigationStep.Return, "Ghost captured. Return to the exit marker outside the front door.");
        }

        void Complete()
        {
            m_LastTime = m_Elapsed;
            m_Grade = m_Elapsed <= gradeTimes.x ? RangeGrade.S : m_Elapsed <= gradeTimes.y ? RangeGrade.A : m_Elapsed <= gradeTimes.z ? RangeGrade.B : RangeGrade.C;
            m_HasResult = true;
            var best = TrainingPrefs.GetFloat("Investigation.BestTime", 0f);
            if (best <= 0f || m_Elapsed < best)
            {
                TrainingPrefs.SetFloat("Investigation.BestTime", m_Elapsed);
                TrainingPrefs.Save();
            }
            RestoreHouse();
            SetStep(InvestigationStep.Done, "Investigation complete.");
            TrainingAudio.Play(TrainingSound.ChallengeComplete, transform.position);
            Finished?.Invoke(this, true);
        }

        public static float BestTime => TrainingPrefs.GetFloat("Investigation.BestTime", 0f);

        void SetStep(InvestigationStep step, string status)
        {
            m_Step = step;
            m_Status = status;
            Changed?.Invoke();
        }
    }
}
