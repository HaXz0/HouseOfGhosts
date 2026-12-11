using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Manages all standalone Holy Pistol VFX in gameplay using pre-warmed zero-GC pools
/// tailored for standalone Meta Quest 3 performance.
/// Attach alongside HolyPistolController on HolyPistol.prefab.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(HolyPistolController))]
public class HolyPistolVFXHandler : MonoBehaviour
{
    private sealed class PooledVfxSlot
    {
        public GameObject Root;
        public ParticleSystem[] Systems;
        public bool Active;
        public float DeactivateAtTime;
    }

    private sealed class VfxPool
    {
        public PooledVfxSlot[] Slots;
        public int NextIndex;
        public float AutoDeactivateDuration;
    }

    [Header("Muzzle Flash VFX")]
    [Tooltip("Played at MuzzlePoint immediately when a Holy Pistol shot fires.")]
    [SerializeField] private GameObject muzzleFlashSolarCrossPrefab;

    [Header("Ghost Banishment VFX (Exposed Ghost Hit)")]
    [Tooltip("Main vertical sacred golden cross spawned where the exposed ghost is hit.")]
    [SerializeField] private GameObject ghostHitSacredCrossPrefab;

    [Tooltip("Sharp instant impact flash spawned on top of the exposed ghost hit point.")]
    [SerializeField] private GameObject ghostHitImpactFlashPrefab;

    [Tooltip("Sacred circular seal projected onto the real floor directly underneath the banished ghost.")]
    [SerializeField] private GameObject ghostHitFloorSealPrefab;

    [Header("Environment & Cloak Impact VFX")]
    [Tooltip("Holy spark burst when a shot hits a wall, floor, furniture, or other solid obstacle.")]
    [SerializeField] private GameObject wallImpactHolyBurstPrefab;

    [Tooltip("Glowing sacred rune scar left briefly on solid surfaces when a shot misses the ghost.")]
    [SerializeField] private GameObject wallImpactRuneScorchPrefab;

    [Tooltip("Ethereal ward ripple when a shot hits a cloaked (unexposed) ghost.")]
    [SerializeField] private GameObject cloakDeflectPrefab;

    [Header("Round 6 Special Final Bullet Impacts")]
    [Tooltip("Charred soot crater + molten gold/crimson lightning cracks left when a Special Final Bullet misses onto a wall/floor.")]
    [SerializeField] private GameObject specialWallCraterScorchPrefab;

    [Tooltip("Molten flame blast + flying charred dark wall rock debris chunks when a Special Final Bullet hits a wall/floor.")]
    [SerializeField] private GameObject specialWallDebrisBurstPrefab;

    [Tooltip("Crimson Reality-Tear / Veil Shatter VFX when a Special Final Bullet rips through an invisible/cloaked ghost.")]
    [SerializeField] private GameObject specialCloakVeilTearPrefab;

    [Header("Barrel Cooldown & Ready Pulse VFX")]
    [Tooltip("Brief golden pulse played around MuzzlePoint right when the shot cooldown finishes, then hides again while holding ready.")]
    [SerializeField] private GameObject barrelReadyAuraPrefab;

    [Tooltip("Blazing crimson-red aura played around MuzzlePoint while the Round 6 Special Final Bullet is loaded & chambered.")]
    [SerializeField] private GameObject specialFinalBarrelAuraPrefab;

    [Tooltip("Rising hot embers around MuzzlePoint while the pistol is cooling down after a shot (clears completely when ready).")]
    [SerializeField] private GameObject cooldownEmbersPrefab;

    [Tooltip("Golden confirmation burst when a Holy Bullet is loaded into the pistol.")]
    [SerializeField] private GameObject reloadBurstPrefab;

    [SerializeField] private bool enableBarrelStatusVfx = true;
    [SerializeField] private bool playReloadBurstOnPistol = true;

    [Tooltip("How long (seconds) the Barrel Ready Aura flashes when cooldown ends before turning completely invisible again.")]
    [Range(0.2f, 2.5f)]
    [SerializeField] private float readyPulseDuration = 0.8f;

    [Tooltip("Stops emitting Cooldown Embers slightly before cooldown reaches 0 so embers taper off naturally before clearing completely.")]
    [Range(0.0f, 1.0f)]
    [SerializeField] private float cooldownEmberStopLeadTime = 0.45f;

    [SerializeField] private Vector3 barrelAuraLocalOffset = Vector3.zero;
    [SerializeField] private Vector3 cooldownEmbersLocalOffset = new Vector3(0f, 0.015f, -0.02f);

    [Header("Placement & Quest 3 Pooling Settings")]
    [Tooltip("Pre-warmed instances per one-shot VFX prefab (2 is plenty for a 3-second cooldown pistol).")]
    [Range(1, 6)]
    [SerializeField] private int poolSlotsPerEffect = 2;

    [Tooltip("Surface offset along wall normal so wall impacts and rune scars never z-fight.")]
    [SerializeField] private float wallNormalOffset = 0.018f;

    [Tooltip("Surface offset along floor normal so the Ghost Hit Floor Seal sits cleanly above the floor.")]
    [SerializeField] private float floorSealOffset = 0.025f;

    [Tooltip("Maximum downward raycast distance to find the floor below a banished ghost.")]
    [SerializeField] private float floorSealMaxDropDistance = 3.5f;

    [Tooltip("Layers considered solid floors when projecting GhostHit_FloorSeal.")]
    [SerializeField] private LayerMask floorRaycastMask = ~0;

    private HolyPistolController m_Pistol;
    private Transform m_PoolContainer;
    private readonly List<VfxPool> m_AllPools = new List<VfxPool>(8);
    private readonly RaycastHit[] m_FloorHitBuffer = new RaycastHit[12];

    private VfxPool m_MuzzleFlashPool;
    private VfxPool m_GhostCrossPool;
    private VfxPool m_GhostImpactFlashPool;
    private VfxPool m_GhostFloorSealPool;
    private VfxPool m_WallBurstPool;
    private VfxPool m_WallScorchPool;
    private VfxPool m_CloakDeflectPool;
    private VfxPool m_ReloadBurstPool;
    private VfxPool m_SpecialWallCraterPool;
    private VfxPool m_SpecialWallDebrisPool;
    private VfxPool m_SpecialCloakTearPool;

    private GameObject m_BarrelReadyAuraInstance;
    private ParticleSystem[] m_BarrelReadyAuraSystems;
    private GameObject m_SpecialFinalBarrelAuraInstance;
    private ParticleSystem[] m_SpecialFinalBarrelAuraSystems;
    private bool m_IsShowingSpecialBarrelAura = false;
    private GameObject m_CooldownEmbersInstance;
    private ParticleSystem[] m_CooldownEmbersSystems;
    private bool m_WasCoolingDown = false;
    private bool m_EmbersEmissionStoppedEarly = false;
    private float m_ReadyPulseRemaining = 0f;
    private bool m_IsInitialized = false;

    private void Awake()
    {
        m_Pistol = GetComponent<HolyPistolController>();
    }

    private void OnEnable()
    {
        if (m_Pistol == null)
            m_Pistol = GetComponent<HolyPistolController>();

        if (m_Pistol != null)
        {
            m_Pistol.OnShotFiredVfx += HandleShotFiredVfx;
            m_Pistol.OnBulletArrivedVfx += HandleBulletArrivedVfx;
            m_Pistol.OnAmmoAddedVfx += HandleAmmoAddedVfx;
            m_Pistol.OnSlideRackedVfx += HandleSlideRackedVfx;
        }

        if (m_IsInitialized)
        {
            ResetBarrelStatusVfx();
        }
    }

    private void Start()
    {
        InitializePoolsAndStatusVfx();
        ResetBarrelStatusVfx();
    }

    private void OnDisable()
    {
        if (m_Pistol != null)
        {
            m_Pistol.OnShotFiredVfx -= HandleShotFiredVfx;
            m_Pistol.OnBulletArrivedVfx -= HandleBulletArrivedVfx;
            m_Pistol.OnAmmoAddedVfx -= HandleAmmoAddedVfx;
            m_Pistol.OnSlideRackedVfx -= HandleSlideRackedVfx;
        }

        ResetBarrelStatusVfx();
    }

    private void OnDestroy()
    {
        if (m_PoolContainer != null)
        {
            Destroy(m_PoolContainer.gameObject);
            m_PoolContainer = null;
        }
    }

    private void Update()
    {
        if (!m_IsInitialized)
            return;

        UpdateBarrelStatusVfx();
        RecycleFinishedPoolSlots();
    }

    private void InitializePoolsAndStatusVfx()
    {
        if (m_IsInitialized)
            return;

        m_IsInitialized = true;

        GameObject containerObj = new GameObject($"{gameObject.name}_VFX_Pool");
        m_PoolContainer = containerObj.transform;

        int slots = Mathf.Clamp(poolSlotsPerEffect, 1, 6);
        m_MuzzleFlashPool = CreatePool(muzzleFlashSolarCrossPrefab, slots, 0.75f);
        m_GhostCrossPool = CreatePool(ghostHitSacredCrossPrefab, slots, 2.25f);
        m_GhostImpactFlashPool = CreatePool(ghostHitImpactFlashPrefab, slots, 0.75f);
        m_GhostFloorSealPool = CreatePool(ghostHitFloorSealPrefab, slots, 2.25f);
        m_WallBurstPool = CreatePool(wallImpactHolyBurstPrefab, slots, 1.35f);
        m_WallScorchPool = CreatePool(wallImpactRuneScorchPrefab, slots, 3.25f);
        m_CloakDeflectPool = CreatePool(cloakDeflectPrefab, slots, 0.95f);
        m_ReloadBurstPool = CreatePool(reloadBurstPrefab, slots, 0.95f);
        m_SpecialWallCraterPool = CreatePool(specialWallCraterScorchPrefab, slots, 4.60f);
        m_SpecialWallDebrisPool = CreatePool(specialWallDebrisBurstPrefab, slots, 2.20f);
        m_SpecialCloakTearPool = CreatePool(specialCloakVeilTearPrefab, slots, 1.85f);

        if (enableBarrelStatusVfx)
        {
            Transform muzzle = m_Pistol != null ? m_Pistol.MuzzlePoint : transform;
            CreateBarrelStatusInstance(barrelReadyAuraPrefab, muzzle, barrelAuraLocalOffset, "BarrelReadyAura_VFX", out m_BarrelReadyAuraInstance, out m_BarrelReadyAuraSystems);
            CreateBarrelStatusInstance(specialFinalBarrelAuraPrefab, muzzle, barrelAuraLocalOffset, "SpecialFinalBarrelAura_VFX", out m_SpecialFinalBarrelAuraInstance, out m_SpecialFinalBarrelAuraSystems);
            CreateBarrelStatusInstance(cooldownEmbersPrefab, muzzle, cooldownEmbersLocalOffset, "CooldownEmbers_VFX", out m_CooldownEmbersInstance, out m_CooldownEmbersSystems);
        }
    }

    private VfxPool CreatePool(GameObject prefab, int slotCount, float fallbackDuration)
    {
        if (prefab == null || m_PoolContainer == null)
            return null;

        float computedDuration = EstimateEffectDuration(prefab, fallbackDuration);
        VfxPool pool = new VfxPool
        {
            Slots = new PooledVfxSlot[slotCount],
            NextIndex = 0,
            AutoDeactivateDuration = computedDuration
        };

        for (int i = 0; i < slotCount; i++)
        {
            GameObject inst = Instantiate(prefab, m_PoolContainer, false);
            inst.name = $"{prefab.name}_Pool_{i}";
            ParticleSystem[] systems = inst.GetComponentsInChildren<ParticleSystem>(true);
            StopParticleArray(systems, ParticleSystemStopBehavior.StopEmittingAndClear);
            inst.SetActive(false);

            pool.Slots[i] = new PooledVfxSlot
            {
                Root = inst,
                Systems = systems,
                Active = false,
                DeactivateAtTime = 0f
            };
        }

        m_AllPools.Add(pool);
        return pool;
    }

    private static void CreateBarrelStatusInstance(
        GameObject prefab,
        Transform parent,
        Vector3 localOffset,
        string instanceName,
        out GameObject instance,
        out ParticleSystem[] systems)
    {
        instance = null;
        systems = null;

        if (prefab == null || parent == null)
            return;

        instance = Instantiate(prefab, parent, false);
        instance.name = instanceName;
        instance.transform.localPosition = localOffset;
        instance.transform.localRotation = Quaternion.identity;

        systems = instance.GetComponentsInChildren<ParticleSystem>(true);
        StopParticleArray(systems, ParticleSystemStopBehavior.StopEmittingAndClear);
        instance.SetActive(false);
    }

    private void HandleShotFiredVfx(HolyPistolController.ShotVfxData shot)
    {
        if (!m_IsInitialized)
            InitializePoolsAndStatusVfx();

        Quaternion muzzleRot = SafeLookRotation(shot.MuzzleDirection);
        PlayPooledVfx(m_MuzzleFlashPool, shot.MuzzlePosition, muzzleRot);
        UpdateBarrelStatusVfx();
    }

    private void HandleBulletArrivedVfx(HolyPistolController.ShotVfxData shot)
    {
        if (!m_IsInitialized)
            InitializePoolsAndStatusVfx();

        Vector3 safeNormal = shot.HitNormal.sqrMagnitude > 0.0001f
            ? shot.HitNormal.normalized
            : (-shot.MuzzleDirection.normalized);
        Quaternion surfaceRot = SafeLookRotation(safeNormal);

        switch (shot.Outcome)
        {
            case HolyPistolController.ShotHitOutcome.ExposedGhost:
                PlayPooledVfx(m_GhostCrossPool, shot.HitPoint + safeNormal * 0.08f, Quaternion.identity);
                PlayPooledVfx(m_GhostImpactFlashPool, shot.HitPoint + safeNormal * 0.05f, Quaternion.identity);
                SpawnGhostFloorSeal(shot.HitPoint);
                break;

            case HolyPistolController.ShotHitOutcome.SpecialFinalGhost:
                // Round6FinaleSequence drives the full 5-stage Boss Banishment VFX — play only a sharp impact flash here!
                PlayPooledVfx(m_GhostImpactFlashPool, shot.HitPoint + safeNormal * 0.05f, Quaternion.identity);
                break;

            case HolyPistolController.ShotHitOutcome.SpecialFinalWall:
                // Molten charred crater + branching gold-crimson cracks + flying charred debris burst!
                PlayPooledVfx(m_SpecialWallCraterPool, shot.HitPoint + safeNormal * wallNormalOffset, surfaceRot);
                PlayPooledVfx(m_SpecialWallDebrisPool, shot.HitPoint + safeNormal * (wallNormalOffset + 0.01f), surfaceRot);
                break;

            case HolyPistolController.ShotHitOutcome.SpecialFinalCloak:
                // Crimson Reality-Tear / Veil Shatter ripping through an invisible/cloaked ghost!
                PlayPooledVfx(m_SpecialCloakTearPool, shot.HitPoint + safeNormal * 0.05f, surfaceRot);
                PlayPooledVfx(m_GhostImpactFlashPool, shot.HitPoint + safeNormal * 0.05f, Quaternion.identity);
                break;

            case HolyPistolController.ShotHitOutcome.CloakedGhost:
                PlayPooledVfx(m_CloakDeflectPool, shot.HitPoint + safeNormal * 0.04f, surfaceRot);
                break;

            case HolyPistolController.ShotHitOutcome.WallOrSurface:
                PlayPooledVfx(m_WallBurstPool, shot.HitPoint + safeNormal * (wallNormalOffset + 0.005f), surfaceRot);
                PlayPooledVfx(m_WallScorchPool, shot.HitPoint + safeNormal * wallNormalOffset, surfaceRot);
                break;
        }
    }

    private void HandleAmmoAddedVfx()
    {
        if (!m_IsInitialized)
            InitializePoolsAndStatusVfx();

        // In manual reload mode, HolyBulletPickup already spawns PickupBurst right at the magwell on insertion.
        bool skipDuplicateBurst = m_Pistol != null && m_Pistol.RequireManualReload;
        if (!skipDuplicateBurst && playReloadBurstOnPistol && m_ReloadBurstPool != null)
        {
            Vector3 burstPos = m_Pistol != null
                ? m_Pistol.transform.position + Vector3.up * 0.05f
                : transform.position + Vector3.up * 0.05f;
            PlayPooledVfx(m_ReloadBurstPool, burstPos, Quaternion.identity);
        }

        UpdateBarrelStatusVfx();
    }

    private void HandleSlideRackedVfx()
    {
        if (!m_IsInitialized)
            InitializePoolsAndStatusVfx();

        if (!enableBarrelStatusVfx || m_Pistol == null || !m_Pistol.CanFire)
            return;

        // Flash a crisp 0.8s BarrelReadyAura cue right when racking the slide chambers round #1.
        HideBarrelVfx(m_CooldownEmbersInstance, m_CooldownEmbersSystems);
        ShowAndPlayBarrelVfx(m_BarrelReadyAuraInstance, m_BarrelReadyAuraSystems);
        m_ReadyPulseRemaining = Mathf.Max(0.15f, readyPulseDuration);
    }

    private void SpawnGhostFloorSeal(Vector3 ghostHitPoint)
    {
        if (m_GhostFloorSealPool == null)
            return;

        Vector3 rayOrigin = ghostHitPoint + Vector3.up * 0.25f;
        int hitCount = Physics.RaycastNonAlloc(
            rayOrigin,
            Vector3.down,
            m_FloorHitBuffer,
            floorSealMaxDropDistance,
            floorRaycastMask,
            QueryTriggerInteraction.Ignore);

        bool foundFloor = false;
        float closestDist = float.MaxValue;
        Vector3 floorPoint = ghostHitPoint;
        Vector3 floorNormal = Vector3.up;

        for (int i = 0; i < hitCount; i++)
        {
            RaycastHit hit = m_FloorHitBuffer[i];
            if (hit.collider == null)
                continue;

            // Skip ghost, pistol, and bullet pickup colliders so the seal always lands on the actual room floor.
            if (hit.collider.GetComponentInParent<GhostTarget>() != null)
                continue;
            if (hit.collider.GetComponentInParent<HolyPistolController>() != null)
                continue;
            if (hit.collider.GetComponentInParent<HolyBulletPickup>() != null)
                continue;

            if (hit.distance < closestDist)
            {
                closestDist = hit.distance;
                floorPoint = hit.point;
                floorNormal = hit.normal.sqrMagnitude > 0.001f ? hit.normal.normalized : Vector3.up;
                foundFloor = true;
            }
        }

        if (foundFloor)
        {
            Quaternion floorRot = Quaternion.FromToRotation(Vector3.up, floorNormal);
            PlayPooledVfx(m_GhostFloorSealPool, floorPoint + floorNormal * floorSealOffset, floorRot);
        }
        else
        {
            // Fallback below the hit point if a ghost was banished far above any floor collider.
            PlayPooledVfx(m_GhostFloorSealPool, ghostHitPoint + Vector3.down * 1.0f, Quaternion.identity);
        }
    }

    private void ResetBarrelStatusVfx()
    {
        m_WasCoolingDown = false;
        m_EmbersEmissionStoppedEarly = false;
        m_ReadyPulseRemaining = 0f;
        m_IsShowingSpecialBarrelAura = false;
        HideBarrelVfx(m_BarrelReadyAuraInstance, m_BarrelReadyAuraSystems);
        HideBarrelVfx(m_SpecialFinalBarrelAuraInstance, m_SpecialFinalBarrelAuraSystems);
        HideBarrelVfx(m_CooldownEmbersInstance, m_CooldownEmbersSystems);
    }

    private void UpdateBarrelStatusVfx()
    {
        if (!enableBarrelStatusVfx || m_Pistol == null)
        {
            if (m_WasCoolingDown || m_ReadyPulseRemaining > 0f)
            {
                ResetBarrelStatusVfx();
            }
            return;
        }

        float cooldownLeft = m_Pistol.CooldownRemaining;
        bool isCoolingDown = cooldownLeft > 0.001f;

        // Show blazing crimson barrel aura continuously while the Round 6 Special Final Bullet is loaded & chambered!
        bool shouldShowSpecialAura = m_Pistol.HasSpecialFinalBulletLoaded && m_Pistol.CanFire;
        if (shouldShowSpecialAura != m_IsShowingSpecialBarrelAura)
        {
            m_IsShowingSpecialBarrelAura = shouldShowSpecialAura;
            if (shouldShowSpecialAura)
                ShowAndPlayBarrelVfx(m_SpecialFinalBarrelAuraInstance, m_SpecialFinalBarrelAuraSystems);
            else
                HideBarrelVfx(m_SpecialFinalBarrelAuraInstance, m_SpecialFinalBarrelAuraSystems);
        }

        if (isCoolingDown)
        {
            if (!m_WasCoolingDown)
            {
                // Shot just fired: cancel any previous ready pulse and start cooldown embers.
                m_WasCoolingDown = true;
                m_EmbersEmissionStoppedEarly = false;
                m_ReadyPulseRemaining = 0f;
                HideBarrelVfx(m_BarrelReadyAuraInstance, m_BarrelReadyAuraSystems);
                ShowAndPlayBarrelVfx(m_CooldownEmbersInstance, m_CooldownEmbersSystems);
            }
            else if (!m_EmbersEmissionStoppedEarly && cooldownEmberStopLeadTime > 0.01f && cooldownLeft <= cooldownEmberStopLeadTime)
            {
                // Taper off new ember spawns just before cooldown ends so particles clear cleanly at 0s.
                m_EmbersEmissionStoppedEarly = true;
                StopParticleArray(m_CooldownEmbersSystems, ParticleSystemStopBehavior.StopEmitting);
            }

            return;
        }

        if (m_WasCoolingDown)
        {
            // Cooldown just finished: immediately hide & clear cooldown embers, then fire brief ready pulse if loaded.
            m_WasCoolingDown = false;
            m_EmbersEmissionStoppedEarly = false;
            HideBarrelVfx(m_CooldownEmbersInstance, m_CooldownEmbersSystems);

            if (m_Pistol.CanFire)
            {
                ShowAndPlayBarrelVfx(m_BarrelReadyAuraInstance, m_BarrelReadyAuraSystems);
                m_ReadyPulseRemaining = Mathf.Max(0.15f, readyPulseDuration);
            }
            else
            {
                m_ReadyPulseRemaining = 0f;
                HideBarrelVfx(m_BarrelReadyAuraInstance, m_BarrelReadyAuraSystems);
            }

            return;
        }

        if (m_ReadyPulseRemaining > 0f)
        {
            if (!m_Pistol.CanFire)
            {
                m_ReadyPulseRemaining = 0f;
                HideBarrelVfx(m_BarrelReadyAuraInstance, m_BarrelReadyAuraSystems);
                return;
            }

            m_ReadyPulseRemaining -= Time.deltaTime;
            if (m_ReadyPulseRemaining <= 0f)
            {
                m_ReadyPulseRemaining = 0f;
                HideBarrelVfx(m_BarrelReadyAuraInstance, m_BarrelReadyAuraSystems);
            }
        }
    }

    private static void ShowAndPlayBarrelVfx(GameObject instance, ParticleSystem[] systems)
    {
        if (instance == null)
            return;

        if (!instance.activeSelf)
        {
            instance.SetActive(true);
        }

        if (systems == null)
            return;

        for (int i = 0; i < systems.Length; i++)
        {
            ParticleSystem ps = systems[i];
            if (ps == null)
                continue;

            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ps.Play(true);
        }
    }

    private static void HideBarrelVfx(GameObject instance, ParticleSystem[] systems)
    {
        StopParticleArray(systems, ParticleSystemStopBehavior.StopEmittingAndClear);
        if (instance != null && instance.activeSelf)
        {
            instance.SetActive(false);
        }
    }

    private void PlayPooledVfx(VfxPool pool, Vector3 position, Quaternion rotation)
    {
        if (pool == null || pool.Slots == null || pool.Slots.Length == 0)
            return;

        int idx = pool.NextIndex;
        pool.NextIndex = (pool.NextIndex + 1) % pool.Slots.Length;

        PooledVfxSlot slot = pool.Slots[idx];
        if (slot == null || slot.Root == null)
            return;

        slot.Root.transform.SetPositionAndRotation(position, rotation);
        if (!slot.Root.activeSelf)
        {
            slot.Root.SetActive(true);
        }

        if (slot.Systems != null)
        {
            for (int i = 0; i < slot.Systems.Length; i++)
            {
                ParticleSystem ps = slot.Systems[i];
                if (ps == null)
                    continue;

                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                ps.Play(true);
            }
        }

        slot.Active = true;
        slot.DeactivateAtTime = Time.time + pool.AutoDeactivateDuration;
    }

    private void RecycleFinishedPoolSlots()
    {
        float now = Time.time;
        for (int p = 0; p < m_AllPools.Count; p++)
        {
            PooledVfxSlot[] slots = m_AllPools[p].Slots;
            if (slots == null)
                continue;

            for (int i = 0; i < slots.Length; i++)
            {
                PooledVfxSlot slot = slots[i];
                if (!slot.Active || now < slot.DeactivateAtTime)
                    continue;

                slot.Active = false;
                if (slot.Root != null && slot.Root.activeSelf)
                {
                    slot.Root.SetActive(false);
                }
            }
        }
    }

    private static float EstimateEffectDuration(GameObject prefab, float fallbackDuration)
    {
        float maxTime = fallbackDuration;
        ParticleSystem[] systems = prefab.GetComponentsInChildren<ParticleSystem>(true);
        for (int i = 0; i < systems.Length; i++)
        {
            ParticleSystem ps = systems[i];
            if (ps == null)
                continue;

            ParticleSystem.MainModule main = ps.main;
            if (main.loop)
                continue;

            float lifetimeMax = main.startLifetime.mode == ParticleSystemCurveMode.TwoConstants
                ? main.startLifetime.constantMax
                : main.startLifetime.constant;
            float delayMax = main.startDelay.mode == ParticleSystemCurveMode.TwoConstants
                ? main.startDelay.constantMax
                : main.startDelay.constant;

            float total = delayMax + main.duration + lifetimeMax + 0.20f;
            if (total > maxTime)
            {
                maxTime = total;
            }
        }

        return maxTime;
    }

    private static void StopParticleArray(ParticleSystem[] systems, ParticleSystemStopBehavior stopBehavior)
    {
        if (systems == null)
            return;

        for (int i = 0; i < systems.Length; i++)
        {
            if (systems[i] != null)
            {
                systems[i].Stop(true, stopBehavior);
            }
        }
    }

    private static Quaternion SafeLookRotation(Vector3 forward)
    {
        if (forward.sqrMagnitude < 0.0001f)
            return Quaternion.identity;

        Vector3 dir = forward.normalized;
        Vector3 up = Mathf.Abs(Vector3.Dot(dir, Vector3.up)) > 0.985f ? Vector3.forward : Vector3.up;
        return Quaternion.LookRotation(dir, up);
    }
}
