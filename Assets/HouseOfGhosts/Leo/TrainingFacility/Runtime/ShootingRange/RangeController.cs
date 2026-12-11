using System;
using System.Collections.Generic;
using HouseOfGhosts.Menu;
using UnityEngine;

namespace HouseOfGhosts.Training
{
    public enum RangeState
    {
        Ready,
        Starting,
        Active,
        Paused,
        Completed,
        Resetting,
        Error,
    }

    /// <summary>What the scoreboard shows when a challenge ends. Every number is measured, none is estimated.</summary>
    public struct RangeResult
    {
        public string challengeId;
        public string displayName;
        public RangeMode mode;
        public RangeDifficulty difficulty;
        public float duration;
        public int score;
        public RangeGrade grade;
        public bool newRecord;
        public int previousBest;
        public int hits;
        public int shots;
        public bool hasAccuracy;
        public float accuracy;
        public int bestStreak;
        public int targetsActivated;
        public int targetsExpired;
        public int bullseyes;
        public int wavesCleared;
        public bool assisted;
    }

    /// <summary>
    /// Runs the shooting range: free practice and the data-driven challenges, one at a time. It owns the targets,
    /// the timer and the score; the terminal and scoreboard only display it and call its public methods.
    /// Only one run can exist: Start is ignored unless the range is Ready or Completed, and leaving the range for a
    /// while stops the run so the room can never stay locked.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RangeController : MonoBehaviour
    {
        public const int ConfigStationary = 0;
        public const int ConfigMoving = 1;
        public const int ConfigReactive = 2;
        public const int ConfigAll = 3;
        public static readonly string[] ConfigNames = { "STATIONARY", "MOVING", "REACTIVE", "ALL" };

        [Header("Data")]
        [Tooltip("Index 0 must be the free practice definition.")]
        public RangeChallengeDefinition[] challenges = Array.Empty<RangeChallengeDefinition>();
        public TrainingTarget[] targets = Array.Empty<TrainingTarget>();

        [Header("Scene")]
        public HolyPistolShotRelay relay;
        public RangeEffects effects;
        public Transform soundOrigin;
        [Tooltip("Carriage of the stationary targets; moved along its local Z by the target-distance setting.")]
        public Transform stationaryRack;
        public float[] rackDistances = { 0f, 4f, 8f };
        public string[] rackDistanceNames = { "NEAR", "MID", "FAR" };
        public TrainingZone rangeZone;
        [Tooltip("Seconds the player may be outside the range before a running challenge stops by itself.")]
        public float abandonSeconds = 25f;
        public float countdownSeconds = 3f;

        public event Action StateChanged;
        public event Action StatsChanged;
        public event Action SettingsChanged;
        public event Action<RangeResult> ChallengeFinished;
        /// <summary>Raised for every accepted hit, with the points it scored.</summary>
        public event Action<TrainingHit, int> HitScored;

        public RangeState State => m_State;
        public RangeSession Session => m_Session;
        public string StatusMessage => m_Status;
        public float TimeRemaining => m_TimeRemaining;
        public float Countdown => m_Countdown;
        public int ChallengeIndex => m_ChallengeIndex;
        public RangeChallengeDefinition Challenge => challenges.Length > 0 ? challenges[Mathf.Clamp(m_ChallengeIndex, 0, challenges.Length - 1)] : null;
        public RangeDifficulty Difficulty => m_Difficulty;
        public int DurationIndex => m_DurationIndex;
        public int FreeConfig => m_FreeConfig;
        public int DistanceIndex => m_DistanceIndex;
        public bool UnlimitedAmmo => m_UnlimitedAmmo;
        public bool RapidFireAssist => m_RapidAssist;
        public bool VisualFeedback => m_Visual;
        public bool AudioFeedback => m_Audio;
        public bool IsFreePractice => Challenge == null || Challenge.mode == RangeMode.FreePractice;
        public bool IsRunning => m_State == RangeState.Starting || m_State == RangeState.Active || m_State == RangeState.Paused;
        public bool HasLastResult => m_HasResult;
        public RangeResult LastResult => m_LastResult;
        public int EnduranceWaves => Challenge != null ? Challenge.waves : 0;
        public int PersonalBest => Challenge != null ? RangeRecords.GetBest(Challenge.challengeId, (int)m_Difficulty, m_RapidAssist) : 0;

        readonly RangeSession m_Session = new RangeSession();
        readonly List<TrainingTarget> m_Pick = new List<TrainingTarget>();
        readonly List<TrainingTarget> m_WaveTargets = new List<TrainingTarget>();
        System.Random m_Random = new System.Random();
        float[] m_Reraise = Array.Empty<float>();
        RangeState m_State = RangeState.Ready;
        string m_Status = string.Empty;
        int m_ChallengeIndex;
        RangeDifficulty m_Difficulty = RangeDifficulty.Normal;
        int m_DurationIndex = 1;
        int m_FreeConfig = ConfigStationary;
        int m_DistanceIndex;
        bool m_UnlimitedAmmo = true;
        bool m_RapidAssist;
        bool m_Visual = true;
        bool m_Audio = true;
        float m_TimeRemaining;
        float m_Countdown;
        int m_LastBeep;
        float m_SpawnTimer;
        float m_WaveGap;
        float m_StateTimer;
        float m_AwayTimer;
        bool m_AssistUsed;
        bool m_HasResult;
        RangeResult m_LastResult;
        bool m_Initialized;
        Vector3 m_RackOrigin;

        void Awake()
        {
            Initialize();
        }

        void OnEnable()
        {
            HolyPistolShotRelay.ShotFired += OnShot;
        }

        void OnDisable()
        {
            HolyPistolShotRelay.ShotFired -= OnShot;
        }

        void Start()
        {
            LoadSettings();
            ResetRange();
        }

        void Update()
        {
            Tick(Time.deltaTime);
        }

        /// <summary>Hooks the targets. Safe to call more than once (tests call it without waiting for Awake).</summary>
        public void Initialize()
        {
            if (m_Initialized)
                return;
            m_Initialized = true;
            m_Reraise = new float[targets.Length];
            for (var index = 0; index < targets.Length; index++)
            {
                m_Reraise[index] = -1f;
                if (targets[index] == null)
                    continue;
                targets[index].Hit += OnTargetHit;
                targets[index].Expired += OnTargetExpired;
                targets[index].Blocked += OnTargetBlocked;
            }
            if (stationaryRack != null)
                m_RackOrigin = stationaryRack.localPosition;
        }

        /// <summary>Makes random target choices repeatable (tests).</summary>
        public void SetSeed(int seed) => m_Random = new System.Random(seed);

        // ---------- Settings ----------

        void LoadSettings()
        {
            m_ChallengeIndex = Mathf.Clamp(TrainingPrefs.GetInt("Range.Challenge", 0), 0, Mathf.Max(0, challenges.Length - 1));
            m_Difficulty = (RangeDifficulty)Mathf.Clamp(TrainingPrefs.GetInt("Range.Difficulty", 1), 0, 2);
            m_DurationIndex = Mathf.Clamp(TrainingPrefs.GetInt("Range.Duration", 1), 0, 2);
            m_FreeConfig = Mathf.Clamp(TrainingPrefs.GetInt("Range.FreeConfig", 0), 0, ConfigAll);
            m_DistanceIndex = Mathf.Clamp(TrainingPrefs.GetInt("Range.Distance", 0), 0, Mathf.Max(0, rackDistances.Length - 1));
            m_UnlimitedAmmo = TrainingPrefs.GetBool("Range.UnlimitedAmmo", true);
            m_RapidAssist = TrainingPrefs.GetBool("Range.RapidAssist", false);
            m_Visual = TrainingPrefs.GetBool("Range.Visual", true);
            m_Audio = TrainingPrefs.GetBool("Range.Audio", true);
            ApplyToggles();
            ApplyDistance();
        }

        void SaveSettings()
        {
            TrainingPrefs.SetInt("Range.Challenge", m_ChallengeIndex);
            TrainingPrefs.SetInt("Range.Difficulty", (int)m_Difficulty);
            TrainingPrefs.SetInt("Range.Duration", m_DurationIndex);
            TrainingPrefs.SetInt("Range.FreeConfig", m_FreeConfig);
            TrainingPrefs.SetInt("Range.Distance", m_DistanceIndex);
            TrainingPrefs.SetBool("Range.UnlimitedAmmo", m_UnlimitedAmmo);
            TrainingPrefs.SetBool("Range.RapidAssist", m_RapidAssist);
            TrainingPrefs.SetBool("Range.Visual", m_Visual);
            TrainingPrefs.SetBool("Range.Audio", m_Audio);
            TrainingPrefs.Save();
            SettingsChanged?.Invoke();
        }

        void ApplyToggles()
        {
            if (relay != null)
            {
                relay.unlimitedAmmo = m_UnlimitedAmmo;
                relay.rapidFireAssist = m_RapidAssist;
            }
            TrainingTarget.VisualFeedback = m_Visual;
            TrainingAudio.RangeFeedbackEnabled = m_Audio;
            if (effects != null)
                effects.visualFeedback = m_Visual;
        }

        void ApplyDistance()
        {
            if (stationaryRack == null || rackDistances.Length == 0)
                return;
            var offset = rackDistances[Mathf.Clamp(m_DistanceIndex, 0, rackDistances.Length - 1)];
            stationaryRack.localPosition = m_RackOrigin + new Vector3(0f, 0f, offset);
        }

        /// <summary>Challenge, difficulty, duration, distance and target set can only change while nothing is running.</summary>
        public bool CanConfigure => m_State == RangeState.Ready || m_State == RangeState.Completed || m_State == RangeState.Error;

        public bool SelectChallenge(int index)
        {
            if (!CanConfigure || index < 0 || index >= challenges.Length)
                return false;
            m_ChallengeIndex = index;
            m_DurationIndex = Mathf.Clamp(Challenge.defaultDuration, 0, 2);
            SaveSettings();
            ResetRange();
            return true;
        }

        public bool SetDifficulty(RangeDifficulty difficulty)
        {
            if (!CanConfigure)
                return false;
            m_Difficulty = difficulty;
            SaveSettings();
            return true;
        }

        public bool SetDuration(int index)
        {
            if (!CanConfigure)
                return false;
            m_DurationIndex = Mathf.Clamp(index, 0, 2);
            SaveSettings();
            return true;
        }

        public bool SetFreeConfig(int config)
        {
            if (!CanConfigure)
                return false;
            m_FreeConfig = Mathf.Clamp(config, 0, ConfigAll);
            SaveSettings();
            if (m_State == RangeState.Ready)
                EnterReady();
            return true;
        }

        public bool SetDistance(int index)
        {
            if (!CanConfigure)
                return false;
            m_DistanceIndex = Mathf.Clamp(index, 0, Mathf.Max(0, rackDistances.Length - 1));
            ApplyDistance();
            SaveSettings();
            return true;
        }

        public void SetUnlimitedAmmo(bool value) { m_UnlimitedAmmo = value; ApplyToggles(); SaveSettings(); }

        public void SetRapidFireAssist(bool value)
        {
            m_RapidAssist = value;
            if (value && IsRunning)
                m_AssistUsed = true;
            ApplyToggles();
            SaveSettings();
        }

        public void SetVisualFeedback(bool value) { m_Visual = value; ApplyToggles(); SaveSettings(); }
        public void SetAudioFeedback(bool value) { m_Audio = value; ApplyToggles(); SaveSettings(); }

        /// <summary>Back to the default configuration. Personal bests are kept.</summary>
        public bool ResetConfiguration()
        {
            if (!CanConfigure)
                return false;
            m_ChallengeIndex = 0;
            m_Difficulty = RangeDifficulty.Normal;
            m_DurationIndex = 1;
            m_FreeConfig = ConfigStationary;
            m_DistanceIndex = 0;
            m_UnlimitedAmmo = true;
            m_RapidAssist = false;
            m_Visual = true;
            m_Audio = true;
            ApplyToggles();
            ApplyDistance();
            SaveSettings();
            ResetRange();
            return true;
        }

        // ---------- Run control ----------

        /// <summary>Starts the selected challenge. Returns false when a run already exists or the range has an error.</summary>
        public bool StartChallenge()
        {
            Initialize();
            if (m_State != RangeState.Ready && m_State != RangeState.Completed)
                return false;
            if (IsFreePractice)
            {
                EnterReady();
                return false;
            }
            if (!Validate())
                return false;

            FoldAll(false);
            m_Session.Reset();
            m_HasResult = false;
            m_AssistUsed = m_RapidAssist;
            m_AwayTimer = 0f;
            m_Countdown = Mathf.Max(0f, countdownSeconds);
            m_LastBeep = Mathf.CeilToInt(m_Countdown) + 1;
            m_TimeRemaining = Challenge.DurationAt(m_DurationIndex);
            SetState(RangeState.Starting, "Get ready");
            StatsChanged?.Invoke();
            if (m_Countdown <= 0f)
                BeginActive();
            return true;
        }

        /// <summary>Stops whatever is running and returns the range to free practice. Always allowed.</summary>
        public void StopChallenge()
        {
            if (m_State == RangeState.Resetting)
                return;
            FoldAll(false);
            m_StateTimer = 0.7f;
            Play(TrainingSound.Reset);
            SetState(RangeState.Resetting, "Resetting targets");
        }

        public bool RestartChallenge()
        {
            if (IsFreePractice)
            {
                ResetRange();
                return true;
            }
            FoldAll(true);
            m_State = RangeState.Ready;
            return StartChallenge();
        }

        /// <summary>Full reset: folds every target, clears the tally and re-checks the weapon. Recovers from Error.</summary>
        public void ResetRange()
        {
            Initialize();
            if (relay != null)
                relay.RefreshPistols();
            FoldAll(true);
            m_Session.Reset();
            m_HasResult = false;
            StatsChanged?.Invoke();
            if (Validate())
                EnterReady();
        }

        /// <summary>After a finished challenge: back to free practice without changing the selected challenge.</summary>
        public void ReturnToFreePractice()
        {
            m_HasResult = false;
            m_ChallengeIndex = 0;
            SaveSettings();
            ResetRange();
        }

        bool Validate()
        {
            if (targets.Length == 0)
            {
                SetState(RangeState.Error, "No targets are connected to the range.");
                return false;
            }
            if (challenges.Length == 0 || Challenge == null)
            {
                SetState(RangeState.Error, "No challenge data found.");
                return false;
            }
            if (relay == null || relay.PistolCount == 0)
            {
                SetState(RangeState.Error, "No Holy Pistol found in this scene. Press RESET after equipping one.");
                return false;
            }
            return true;
        }

        void EnterReady()
        {
            FoldAll(true);
            m_Session.Reset();
            if (IsFreePractice)
            {
                for (var index = 0; index < targets.Length; index++)
                {
                    if (targets[index] != null && InFreeConfig(targets[index]))
                        Raise(index, 0f);
                }
                SetMovers(1f, true);
                SetState(RangeState.Ready, "Free practice");
            }
            else
            {
                SetState(RangeState.Ready, "Ready. Press START");
            }
            StatsChanged?.Invoke();
        }

        bool InFreeConfig(TrainingTarget target)
        {
            switch (m_FreeConfig)
            {
                case ConfigStationary: return target.kind == TrainingTargetKind.Stationary || target.kind == TrainingTargetKind.Destructible;
                case ConfigMoving: return target.kind == TrainingTargetKind.Moving;
                case ConfigReactive: return target.kind == TrainingTargetKind.Reactive || target.kind == TrainingTargetKind.Paranormal;
                default: return true;
            }
        }

        void BeginActive()
        {
            var challenge = Challenge;
            m_SpawnTimer = 0.6f;
            m_WaveGap = 0f;
            m_Session.Wave = 0;
            m_WaveTargets.Clear();
            Play(TrainingSound.ChallengeStart);
            SetState(RangeState.Active, challenge.displayName);

            switch (challenge.mode)
            {
                case RangeMode.Precision:
                    RaiseKind(TrainingTargetKind.Stationary, 0f);
                    break;
                case RangeMode.Tracking:
                    RaiseKind(TrainingTargetKind.Moving, 0f);
                    SetMovers(challenge.moverSpeed * RangeChallengeDefinition.Pick(challenge.speedScale, m_Difficulty), true);
                    break;
                case RangeMode.Paranormal:
                    SetMovers(challenge.moverSpeed * RangeChallengeDefinition.Pick(challenge.speedScale, m_Difficulty), true);
                    break;
                case RangeMode.Endurance:
                    SetMovers(challenge.moverSpeed * RangeChallengeDefinition.Pick(challenge.speedScale, m_Difficulty), true);
                    m_WaveGap = 0.5f;
                    break;
            }
            StatsChanged?.Invoke();
        }

        void Finish()
        {
            var challenge = Challenge;
            FoldAll(false);
            SetMovers(1f, false);
            var assisted = m_AssistUsed || m_RapidAssist;
            var previous = RangeRecords.GetBest(challenge.challengeId, (int)m_Difficulty, assisted);
            m_LastResult = new RangeResult
            {
                challengeId = challenge.challengeId,
                displayName = challenge.displayName,
                mode = challenge.mode,
                difficulty = m_Difficulty,
                duration = challenge.DurationAt(m_DurationIndex),
                score = m_Session.Score,
                grade = challenge.GradeFor(m_Session.Score, m_DurationIndex),
                previousBest = previous,
                newRecord = RangeRecords.Submit(challenge.challengeId, (int)m_Difficulty, assisted, m_Session.Score),
                hits = m_Session.Hits,
                shots = m_Session.Shots,
                hasAccuracy = m_Session.HasAccuracy,
                accuracy = m_Session.Accuracy,
                bestStreak = m_Session.BestStreak,
                targetsActivated = m_Session.TargetsActivated,
                targetsExpired = m_Session.TargetsExpired,
                bullseyes = m_Session.Bullseyes,
                wavesCleared = m_Session.Wave,
                assisted = assisted,
            };
            m_HasResult = true;
            Play(m_LastResult.newRecord ? TrainingSound.PersonalRecord : TrainingSound.ChallengeComplete);
            SetState(RangeState.Completed, m_LastResult.newRecord ? "New personal record" : "Challenge complete");
            StatsChanged?.Invoke();
            ChallengeFinished?.Invoke(m_LastResult);
        }

        // ---------- Frame update ----------

        /// <summary>Advances the range by <paramref name="deltaTime"/> seconds. Public so tests can step it.</summary>
        public void Tick(float deltaTime)
        {
            if (!m_Initialized)
                Initialize();

            if (m_State == RangeState.Active && GamePause.IsPaused)
                SetState(RangeState.Paused, "Paused");
            else if (m_State == RangeState.Paused && !GamePause.IsPaused)
                SetState(RangeState.Active, Challenge != null ? Challenge.displayName : string.Empty);

            if (deltaTime <= 0f)
                return;

            UpdateExposure();
            UpdateReraise(deltaTime);

            switch (m_State)
            {
                case RangeState.Starting:
                    m_Countdown -= deltaTime;
                    var whole = Mathf.CeilToInt(m_Countdown);
                    if (whole < m_LastBeep && whole > 0)
                    {
                        m_LastBeep = whole;
                        Play(TrainingSound.Countdown);
                        StateChanged?.Invoke();
                    }
                    if (m_Countdown <= 0f)
                        BeginActive();
                    CheckAbandoned(deltaTime);
                    break;

                case RangeState.Active:
                    var before = Mathf.CeilToInt(m_TimeRemaining);
                    m_TimeRemaining -= deltaTime;
                    UpdateMode(deltaTime);
                    if (m_State != RangeState.Active)
                        break;
                    if (m_TimeRemaining <= 0f)
                    {
                        m_TimeRemaining = 0f;
                        Finish();
                        break;
                    }
                    if (Mathf.CeilToInt(m_TimeRemaining) != before)
                        StatsChanged?.Invoke();
                    CheckAbandoned(deltaTime);
                    break;

                case RangeState.Resetting:
                    m_StateTimer -= deltaTime;
                    if (m_StateTimer <= 0f)
                    {
                        m_ChallengeIndex = Mathf.Clamp(m_ChallengeIndex, 0, Mathf.Max(0, challenges.Length - 1));
                        if (Validate())
                            EnterReady();
                    }
                    break;
            }
        }

        void CheckAbandoned(float deltaTime)
        {
            if (abandonSeconds <= 0f || !TrainingPlayer.HasPlayer || rangeZone.size.sqrMagnitude < 0.01f)
                return;
            if (rangeZone.ContainsXZ(TrainingPlayer.HeadPosition, 0.5f))
            {
                m_AwayTimer = 0f;
                return;
            }
            m_AwayTimer += deltaTime;
            if (m_AwayTimer >= abandonSeconds)
            {
                m_AwayTimer = 0f;
                StopChallenge();
            }
        }

        void UpdateExposure()
        {
            var probe = TrainingFlashlightProbe.Instance;
            if (probe == null || !probe.BeamOn)
                return;
            for (var index = 0; index < targets.Length; index++)
            {
                var target = targets[index];
                if (target == null || !target.requiresExposure || !target.IsUp)
                    continue;
                var center = target.faceCenter != null ? target.faceCenter.position : target.transform.position;
                if (probe.Illuminates(center, target.transform))
                    target.ReportExposed();
            }
        }

        void UpdateReraise(float deltaTime)
        {
            for (var index = 0; index < m_Reraise.Length; index++)
            {
                if (m_Reraise[index] < 0f)
                    continue;
                m_Reraise[index] -= deltaTime;
                if (m_Reraise[index] > 0f)
                    continue;
                m_Reraise[index] = -1f;
                var canRaise = m_State == RangeState.Active || (m_State == RangeState.Ready && IsFreePractice);
                if (canRaise && targets[index] != null)
                    Raise(index, 0f);
            }
        }

        void UpdateMode(float deltaTime)
        {
            var challenge = Challenge;
            switch (challenge.mode)
            {
                case RangeMode.Reaction:
                    UpdateSpawner(deltaTime, challenge, TrainingTargetKind.Reactive);
                    break;
                case RangeMode.Paranormal:
                    UpdateSpawner(deltaTime, challenge, TrainingTargetKind.Paranormal);
                    break;
                case RangeMode.Endurance:
                    UpdateWaves(deltaTime, challenge);
                    break;
            }
        }

        void UpdateSpawner(float deltaTime, RangeChallengeDefinition challenge, TrainingTargetKind kind)
        {
            m_SpawnTimer -= deltaTime;
            if (m_SpawnTimer > 0f)
                return;

            var up = 0;
            m_Pick.Clear();
            for (var index = 0; index < targets.Length; index++)
            {
                var target = targets[index];
                if (target == null || target.kind != kind)
                    continue;
                if (target.IsDown && m_Reraise[index] < 0f)
                    m_Pick.Add(target);
                else if (target.IsUp)
                    up++;
            }

            if (m_Pick.Count == 0 || up >= Mathf.Max(1, challenge.maxSimultaneous))
            {
                m_SpawnTimer = 0.25f;
                return;
            }

            var chosen = m_Pick[m_Random.Next(m_Pick.Count)];
            var window = challenge.activeWindow * RangeChallengeDefinition.Pick(challenge.windowScale, m_Difficulty);
            Raise(Array.IndexOf(targets, chosen), window);
            m_SpawnTimer = challenge.spawnInterval * RangeChallengeDefinition.Pick(challenge.intervalScale, m_Difficulty);
        }

        void UpdateWaves(float deltaTime, RangeChallengeDefinition challenge)
        {
            if (m_WaveGap > 0f)
            {
                m_WaveGap -= deltaTime;
                if (m_WaveGap <= 0f)
                    StartWave(challenge);
                return;
            }

            for (var index = 0; index < m_WaveTargets.Count; index++)
            {
                if (!m_WaveTargets[index].IsDown)
                    return;
            }

            // Wave over: every target was hit or timed out.
            var cleared = true;
            for (var index = 0; index < m_WaveTargets.Count; index++)
            {
                if (m_WaveTargets[index].HitCount == 0)
                    cleared = false;
            }
            if (cleared && m_WaveTargets.Count > 0)
                m_Session.AddBonus(Mathf.RoundToInt(challenge.waveClearBonus * m_Session.Multiplier));
            StatsChanged?.Invoke();

            if (m_Session.Wave >= challenge.waves)
            {
                Finish();
                return;
            }
            m_WaveGap = 1.5f;
        }

        void StartWave(RangeChallengeDefinition challenge)
        {
            m_Session.Wave++;
            m_Session.Multiplier = 1f + challenge.multiplierPerWave * (m_Session.Wave - 1);
            m_WaveTargets.Clear();
            m_Pick.Clear();
            for (var index = 0; index < targets.Length; index++)
            {
                if (targets[index] != null && targets[index].kind != TrainingTargetKind.Destructible)
                    m_Pick.Add(targets[index]);
            }

            var count = Mathf.Min(m_Pick.Count, challenge.firstWaveTargets + m_Session.Wave - 1);
            // Later waves get less time per target; the window never drops below the pistol's real firing pace.
            var perTarget = challenge.activeWindow * RangeChallengeDefinition.Pick(challenge.windowScale, m_Difficulty);
            var window = Mathf.Max(4f, perTarget * count * Mathf.Lerp(1f, 0.7f, (m_Session.Wave - 1f) / Mathf.Max(1f, challenge.waves - 1f)));
            for (var pick = 0; pick < count; pick++)
            {
                var choice = m_Random.Next(m_Pick.Count);
                var target = m_Pick[choice];
                m_Pick.RemoveAt(choice);
                target.ResetTarget();
                if (target.Mover != null)
                    target.Mover.running = true;
                m_WaveTargets.Add(target);
                Raise(Array.IndexOf(targets, target), window);
            }
            Play(TrainingSound.TargetMove);
            StatsChanged?.Invoke();
        }

        // ---------- Target helpers ----------

        void Raise(int index, float lifetime)
        {
            if (index < 0 || index >= targets.Length || targets[index] == null)
                return;
            targets[index].Activate(lifetime);
            m_Session.RegisterTargetActivated();
            if (m_State == RangeState.Active)
                Play(TrainingSound.TargetActivate, targets[index].transform.position, 0.6f);
        }

        void RaiseKind(TrainingTargetKind kind, float lifetime)
        {
            for (var index = 0; index < targets.Length; index++)
            {
                if (targets[index] != null && targets[index].kind == kind)
                    Raise(index, lifetime);
            }
        }

        void FoldAll(bool instant)
        {
            for (var index = 0; index < targets.Length; index++)
            {
                m_Reraise[index] = -1f;
                if (targets[index] == null)
                    continue;
                if (instant)
                    targets[index].ResetTarget();
                else
                    targets[index].Deactivate();
            }
            m_WaveTargets.Clear();
            if (instant)
                SetMovers(1f, false);
        }

        void SetMovers(float speed, bool running)
        {
            for (var index = 0; index < targets.Length; index++)
            {
                var mover = targets[index] != null ? targets[index].Mover : null;
                if (mover == null)
                    continue;
                mover.SpeedMultiplier = speed;
                if (running)
                    mover.running = true;
                else
                    mover.ResetMotion();
            }
        }

        // ---------- Events from targets and the weapon ----------

        bool Counting => m_State == RangeState.Active || (m_State == RangeState.Ready && IsFreePractice);

        void OnShot(TrainingShot shot)
        {
            if (!Counting)
                return;
            if (m_RapidAssist && m_State == RangeState.Active)
                m_AssistUsed = true;
            if (m_Session.RegisterShot(shot.shotId, shot.accepted))
                StatsChanged?.Invoke();
        }

        void OnTargetHit(TrainingTarget target, TrainingHit hit)
        {
            if (!Counting)
                return;
            var points = m_Session.RegisterHit(hit.shotId, hit.basePoints, hit.zone);
            if (points <= 0)
                return;

            Play(TrainingSound.TargetHit, hit.position, 1f, hit.zone >= 3 ? 0.25f : 0f);
            if (effects != null)
                effects.ShowHit(hit.position, hit.normal, points, hit.zone);
            HitScored?.Invoke(hit, points);

            var index = Array.IndexOf(targets, target);
            var mode = Challenge != null ? Challenge.mode : RangeMode.FreePractice;
            target.Deactivate();
            if (index >= 0 && (mode == RangeMode.FreePractice || mode == RangeMode.Precision || mode == RangeMode.Tracking))
                m_Reraise[index] = Challenge != null ? Mathf.Max(0.3f, Challenge.reraiseDelay) : 1f;
            StatsChanged?.Invoke();
        }

        void OnTargetExpired(TrainingTarget target)
        {
            if (m_State != RangeState.Active)
                return;
            m_Session.RegisterTargetExpired();
            StatsChanged?.Invoke();
        }

        void OnTargetBlocked(TrainingTarget target)
        {
            if (!Counting)
                return;
            Play(TrainingSound.GhostEnergy, target.transform.position, 0.8f);
            if (effects != null)
                effects.ShowText(target.transform.position + Vector3.up * 0.4f, "USE FLASHLIGHT", new Color(0.7f, 0.5f, 1f));
        }

        void SetState(RangeState state, string status)
        {
            m_State = state;
            m_Status = status;
            StateChanged?.Invoke();
        }

        void Play(TrainingSound sound)
        {
            Play(sound, soundOrigin != null ? soundOrigin.position : transform.position, 1f);
        }

        void Play(TrainingSound sound, Vector3 position, float volume, float pitchOffset = 0f)
        {
            if (!m_Audio && sound != TrainingSound.Reset)
                return;
            TrainingAudio.Play(sound, position, volume, pitchOffset);
        }
    }
}
