using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

/// <summary>
/// Manages Round 6 (The Final Round):
/// 1) Sputters out and disables the flashlight without modifying Leo's FlashlightController.cs.
/// 2) Pauses normal Holy Bullet spawns and blocks normal bullets from banishing the ghost.
/// 3) Keeps the ghost visible in an eerie crimson Final Confrontation state (no full cloak without flashlight).
/// 4) Spawns the crimson-glowing Special Final Magazine (auto-respawns after 2.5s if missed so players never softlock).
/// 5) Launches the 5-stage Round6FinaleSequence when the Special Final Bullet hits the ghost!
/// </summary>
[DisallowMultipleComponent]
public class Round6FinaleManager : MonoBehaviour
{
    public static Round6FinaleManager Instance { get; private set; }

    [Header("Round 6 Settings")]
    [Tooltip("Round number that triggers the Final Round rules (default 6).")]
    [SerializeField] private int finalRoundNumber = 6;

    [Tooltip("If true, the flashlight sputters out and stays unusable throughout Round 6.")]
    [SerializeField] private bool disableFlashlightInFinalRound = true;

    [Tooltip("If true, normal Holy Bullets cannot banish the ghost in Round 6 — only the Special Final Bullet works.")]
    [SerializeField] private bool blockNormalBulletsInFinalRound = true;

    [Tooltip("Seconds to wait before respawning the Special Final Magazine if the player misses their shot.")]
    [Range(0.5f, 10.0f)]
    [SerializeField] private float specialBulletMissRespawnDelay = 2.5f;

    [Header("Special Final Bullet / Magazine Prefab & Spawns")]
    [Tooltip("Crimson-glowing SpecialFinalBulletPickup.prefab spawned during Round 6.")]
    [SerializeField] private HolyBulletPickup specialFinalBulletPrefab;

    [Tooltip("Optional preferred spawn points (e.g., Attic spots). Falls back cleanly to HolyBulletSpawner zones if empty.")]
    [SerializeField] private List<Transform> preferredSpecialSpawnPoints = new List<Transform>();

    [Header("References (Auto-Found If Empty)")]
    [SerializeField] private RoundManager roundManager;
    [SerializeField] private DangerMeter dangerMeter;
    [SerializeField] private GhostAI ghostAI;
    [SerializeField] private GhostTarget ghostTarget;
    [SerializeField] private HolyBulletSpawner bulletSpawner;
    [SerializeField] private HolyPistolController holyPistol;
    [SerializeField] private FlashlightController flashlightController;
    [SerializeField] private FlashlightCaptureDetector flashlightDetector;
    [SerializeField] private Round6FinaleSequence finaleSequence;
    [SerializeField] private Transform playerHead;

    [Header("Editor Play Mode Testing Shortcuts")]
    [Tooltip("F6 = Jump straight into Round 6 (kills flashlight + spawns Special Final Mag). F7 = Preview full 5-stage Finale VFX immediately!")]
    [SerializeField] private bool enableKeyboardTestShortcuts = true;

    [Header("Current State (Read Only)")]
    [SerializeField] private bool isRound6Active = false;
    [SerializeField] private bool isFinaleSequencePlaying = false;

    [Header("Events")]
    public UnityEvent onRound6Started;
    public UnityEvent onFlashlightFailed;
    public UnityEvent<Vector3> onSpecialFinalBulletSpawned;
    public UnityEvent onSpecialFinalBulletMissed;

    private HolyBulletPickup m_ActiveSpecialPickup;
    private Coroutine m_FlashlightFlickerCoroutine;
    private Coroutine m_SpecialRespawnCoroutine;
    private bool m_FlashlightLockedOff = false;
    private readonly RaycastHit[] m_FloorRayHits = new RaycastHit[12];

    public bool IsRound6Active => isRound6Active;
    public bool IsFinaleSequencePlaying => isFinaleSequencePlaying;
    public bool ShouldBlockNormalBullets => isRound6Active && blockNormalBulletsInFinalRound;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Debug.LogWarning("[Round6FinaleManager] Duplicate Round6FinaleManager found in scene.", this);
        }
        Instance = this;

        if (finaleSequence == null)
        {
            finaleSequence = GetComponent<Round6FinaleSequence>();
        }
    }

    private void Start()
    {
        ResolveReferences();

        if (roundManager != null)
        {
            roundManager.onRoundStarted.AddListener(HandleRoundStarted);
            if (roundManager.CurrentRound >= finalRoundNumber)
            {
                ActivateRound6();
            }
        }
    }

    private void OnDestroy()
    {
        if (roundManager != null)
        {
            roundManager.onRoundStarted.RemoveListener(HandleRoundStarted);
        }

        if (Instance == this)
        {
            Instance = null;
        }
    }

    private void Update()
    {
        if (!enableKeyboardTestShortcuts || Keyboard.current == null)
            return;

        if (Keyboard.current.f6Key.wasPressedThisFrame)
        {
            DebugJumpToRound6Now();
        }

        if (Keyboard.current.f7Key.wasPressedThisFrame)
        {
            DebugPreviewFullFinaleVfxNow();
        }
    }

    private void LateUpdate()
    {
        // Keep Leo's FlashlightController beam locked OFF during Round 6 without editing Leo's script!
        if (m_FlashlightLockedOff && flashlightController != null && flashlightController.IsOn)
        {
            flashlightController.SetBeamEnabled(false);
        }
    }

    private void ResolveReferences()
    {
        if (roundManager == null) roundManager = RoundManager.Instance != null ? RoundManager.Instance : FindFirstObjectByType<RoundManager>();
        if (dangerMeter == null) dangerMeter = DangerMeter.Instance != null ? DangerMeter.Instance : FindFirstObjectByType<DangerMeter>();
        if (ghostAI == null) ghostAI = FindFirstObjectByType<GhostAI>();
        if (ghostTarget == null && ghostAI != null) ghostTarget = ghostAI.GetComponent<GhostTarget>();
        if (bulletSpawner == null) bulletSpawner = HolyBulletSpawner.Instance != null ? HolyBulletSpawner.Instance : FindFirstObjectByType<HolyBulletSpawner>();
        if (holyPistol == null) holyPistol = HolyPistolController.Instance != null ? HolyPistolController.Instance : FindFirstObjectByType<HolyPistolController>();
        if (flashlightController == null) flashlightController = FindFirstObjectByType<FlashlightController>();
        if (flashlightDetector == null) flashlightDetector = FindFirstObjectByType<FlashlightCaptureDetector>();
        if (finaleSequence == null) finaleSequence = GetComponent<Round6FinaleSequence>() ?? FindFirstObjectByType<Round6FinaleSequence>();
        if (playerHead == null && Camera.main != null) playerHead = Camera.main.transform;
    }

    private void HandleRoundStarted(int roundNumber)
    {
        if (roundNumber >= finalRoundNumber)
        {
            ActivateRound6();
        }
    }

    public void ActivateRound6()
    {
        if (isRound6Active)
            return;

        ResolveReferences();
        isRound6Active = true;
        isFinaleSequencePlaying = false;

        Debug.Log("[Round6FinaleManager] === ROUND 6: THE FINAL ROUND! Flashlight failing, normal bullets ineffective — find the CRIMSON Special Final Magazine! ===");

        if (disableFlashlightInFinalRound)
        {
            if (m_FlashlightFlickerCoroutine != null)
            {
                StopCoroutine(m_FlashlightFlickerCoroutine);
            }
            m_FlashlightFlickerCoroutine = StartCoroutine(FlashlightFailureSequence());
        }

        if (bulletSpawner != null)
        {
            bulletSpawner.SetSpawningPaused(true, clearActiveNormalPickups: true);
        }

        if (ghostAI != null)
        {
            ghostAI.SetRound6FinalConfrontation(true);
        }

        SpawnSpecialFinalBullet();
        onRound6Started?.Invoke();
    }

    private IEnumerator FlashlightFailureSequence()
    {
        if (flashlightController != null)
        {
            // Dramatic dying-battery sputter before locking completely dead
            float[] sputterDurations = { 0.14f, 0.08f, 0.16f, 0.07f, 0.12f, 0.06f };
            bool beamState = false;
            for (int i = 0; i < sputterDurations.Length; i++)
            {
                flashlightController.SetBeamEnabled(beamState);
                beamState = !beamState;
                yield return new WaitForSeconds(sputterDurations[i]);
            }

            flashlightController.SetBeamEnabled(false);
        }

        m_FlashlightLockedOff = true;
        if (flashlightDetector != null)
        {
            flashlightDetector.SetDisabledForRound6(true);
        }

        Debug.Log("[Round6FinaleManager] Flashlight is dead and unusable for the Final Round!");
        onFlashlightFailed?.Invoke();
    }

    public void SpawnSpecialFinalBullet(bool nearPlayerForTesting = false)
    {
        if (specialFinalBulletPrefab == null)
        {
            Debug.LogError("[Round6FinaleManager] No specialFinalBulletPrefab assigned!", this);
            return;
        }

        if (m_ActiveSpecialPickup != null && !m_ActiveSpecialPickup.IsCollected)
            return;

        Vector3 spawnPos = ResolveSpecialBulletSpawnPosition(nearPlayerForTesting);
        m_ActiveSpecialPickup = Instantiate(specialFinalBulletPrefab, spawnPos, Quaternion.identity);
        m_ActiveSpecialPickup.name = "SpecialFinalBulletPickup_Round6";
        m_ActiveSpecialPickup.InitializeFromSpawner(null, null);

        Debug.Log($"[Round6FinaleManager] Spawned CRIMSON Special Final Magazine at {spawnPos:F2}!");
        onSpecialFinalBulletSpawned?.Invoke(spawnPos);
    }

    private Vector3 ResolveSpecialBulletSpawnPosition(bool nearPlayerForTesting)
    {
        if (nearPlayerForTesting && playerHead != null)
        {
            Vector3 fwd = playerHead.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
            Vector3 candidate = playerHead.position + fwd.normalized * 1.15f;
            if (Physics.Raycast(candidate + Vector3.up * 0.5f, Vector3.down, out RaycastHit hit, 3.0f, ~0, QueryTriggerInteraction.Ignore))
            {
                return hit.point + Vector3.up * 0.12f;
            }
            return new Vector3(candidate.x, 0.85f, candidate.z);
        }

        if (preferredSpecialSpawnPoints != null && preferredSpecialSpawnPoints.Count > 0)
        {
            List<Transform> valid = new List<Transform>();
            for (int i = 0; i < preferredSpecialSpawnPoints.Count; i++)
            {
                if (preferredSpecialSpawnPoints[i] != null && preferredSpecialSpawnPoints[i].gameObject.activeInHierarchy)
                {
                    valid.Add(preferredSpecialSpawnPoints[i]);
                }
            }

            if (valid.Count > 0)
            {
                Transform chosen = valid[Random.Range(0, valid.Count)];
                return chosen.position;
            }
        }

        if (bulletSpawner != null && bulletSpawner.TrySelectSpawnLocation(null, out _, out Vector3 spawnerPos))
        {
            return spawnerPos;
        }

        return transform.position + Vector3.up * 0.5f;
    }

    /// <summary>
    /// Called by HolyPistolController if the player fires the Special Final Bullet and misses the ghost.
    /// Schedules an automatic respawn so Round 6 can never softlock!
    /// </summary>
    public void NotifySpecialBulletMissed()
    {
        if (!isRound6Active || isFinaleSequencePlaying)
            return;

        if (roundManager != null && (roundManager.IsGameWon || roundManager.IsGameLost))
            return;

        Debug.Log($"[Round6FinaleManager] Special Final Bullet missed! Respawning a new Crimson Special Magazine in {specialBulletMissRespawnDelay:F1}s...");
        onSpecialFinalBulletMissed?.Invoke();

        if (m_SpecialRespawnCoroutine != null)
        {
            StopCoroutine(m_SpecialRespawnCoroutine);
        }
        m_SpecialRespawnCoroutine = StartCoroutine(RespawnSpecialBulletAfterMiss());
    }

    private IEnumerator RespawnSpecialBulletAfterMiss()
    {
        yield return new WaitForSeconds(specialBulletMissRespawnDelay);
        m_SpecialRespawnCoroutine = null;

        if (!isRound6Active || isFinaleSequencePlaying)
            yield break;

        if (holyPistol != null && holyPistol.HasSpecialFinalBulletLoaded)
            yield break;

        SpawnSpecialFinalBullet(nearPlayerForTesting: false);
    }

    /// <summary>
    /// Called by GhostTarget when struck by the Special Final Bullet.
    /// Pauses DangerMeter, freezes GhostAI into the crimson trap, and runs the 5-stage Boss Banishment VFX!
    /// </summary>
    public bool BeginBossFinale(GhostTarget target, Vector3 hitPoint, System.Action onFinaleCompleted)
    {
        if (isFinaleSequencePlaying)
            return false;

        ResolveReferences();
        if (finaleSequence == null)
        {
            Debug.LogWarning("[Round6FinaleManager] Missing Round6FinaleSequence — completing capture immediately.", this);
            onFinaleCompleted?.Invoke();
            return false;
        }

        isFinaleSequencePlaying = true;

        if (dangerMeter != null)
        {
            dangerMeter.SetPausedForFinale(true);
        }

        // Ground the finale stage neatly on the real floor right beneath the ghost (skipping ghost/player/pickup colliders!)
        Vector3 floorAnchor = target != null ? target.transform.position : hitPoint;
        int hitCount = Physics.RaycastNonAlloc(floorAnchor + Vector3.up * 1.2f, Vector3.down, m_FloorRayHits, 6.0f, ~0, QueryTriggerInteraction.Ignore);
        bool foundFloor = false;
        float closestFloorDist = float.MaxValue;
        for (int i = 0; i < hitCount; i++)
        {
            RaycastHit hit = m_FloorRayHits[i];
            Collider col = hit.collider;
            if (col == null || col.attachedRigidbody != null)
                continue;
            if (col.GetComponentInParent<GhostTarget>() != null)
                continue;
            if (hit.normal.y < 0.55f)
                continue;

            if (hit.distance < closestFloorDist)
            {
                closestFloorDist = hit.distance;
                floorAnchor = hit.point;
                foundFloor = true;
            }
        }

        if (!foundFloor && target != null)
        {
            floorAnchor = new Vector3(target.transform.position.x, 0f, target.transform.position.z);
        }

        GhostAI targetAI = target != null ? target.GetComponent<GhostAI>() : ghostAI;
        if (targetAI != null)
        {
            targetAI.EnterFinalBanishmentTrap();
        }

        finaleSequence.PlayFinale(target, targetAI, floorAnchor, playerHead, () =>
        {
            isFinaleSequencePlaying = false;
            onFinaleCompleted?.Invoke();
        });

        return true;
    }

    [ContextMenu("Test: Jump To Round 6 Now (F6)")]
    public void DebugJumpToRound6Now()
    {
        if (!Application.isPlaying)
        {
            Debug.LogWarning("[Round6FinaleManager] Enter Play Mode to test Round 6.");
            return;
        }

        ResolveReferences();
        if (roundManager != null)
        {
            roundManager.JumpToFinalRoundForTesting();
        }
        else
        {
            ActivateRound6();
        }

        // Also place a Special Final Magazine conveniently in front of the player for instant VR testing!
        if (m_ActiveSpecialPickup != null)
        {
            Destroy(m_ActiveSpecialPickup.gameObject);
            m_ActiveSpecialPickup = null;
        }
        SpawnSpecialFinalBullet(nearPlayerForTesting: true);
    }

    [ContextMenu("Test: Preview Full Round 6 Finale VFX Now (F7)")]
    public void DebugPreviewFullFinaleVfxNow()
    {
        if (!Application.isPlaying)
        {
            Debug.LogWarning("[Round6FinaleManager] Enter Play Mode to preview the Round 6 Finale VFX.");
            return;
        }

        ResolveReferences();
        if (finaleSequence == null)
            return;

        Vector3 anchorPos;
        if (ghostTarget != null && ghostTarget.gameObject.activeInHierarchy)
        {
            anchorPos = ghostTarget.transform.position;
            ghostTarget.CaptureBySpecialFinalBullet(anchorPos + Vector3.up * 1.0f, Vector3.forward);
            return;
        }

        // Fallback preview right in front of the camera if the ghost is currently hidden/captured
        if (playerHead != null)
        {
            Vector3 fwd = playerHead.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
            anchorPos = playerHead.position + fwd.normalized * 3.2f;
            anchorPos.y = 0f;
        }
        else
        {
            anchorPos = Vector3.zero;
        }

        finaleSequence.PlayFinale(null, null, anchorPos, playerHead, () =>
        {
            Debug.Log("[Round6FinaleManager] Standalone Round 6 Finale VFX preview finished!");
        });
    }
}
