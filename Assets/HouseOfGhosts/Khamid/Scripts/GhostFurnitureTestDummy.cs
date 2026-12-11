using System.Collections;
using UnityEngine;

/// <summary>
/// Testing component for KhamidPlayground: keeps 1 dedicated test-dummy ghost inside a
/// GhostFurnitureContainer (CupboardStation or DrawerStation) so you can repeatedly test
/// the pre-open clues (cold seam mist + purple UV handprint), glowing-eyes reveal, burst-out
/// materialization, Flashlight slow/peeling, and Holy Pistol banishment without waiting for GhostAI.
/// Reserves the container so the real GhostAI never collides with the test dummy.
/// </summary>
[DefaultExecutionOrder(-30)]
[RequireComponent(typeof(GhostFurnitureContainer))]
[DisallowMultipleComponent]
public class GhostFurnitureTestDummy : MonoBehaviour
{
    public enum DummyState
    {
        HiddenInside = 0,
        Emerging = 1,
        EmergedWaiting = 2,
        SuckingBackIn = 3,
        WaitingForCloseToRearm = 4
    }

    [Header("Dummy Target")]
    [Tooltip("Dedicated GhostTarget test dummy (isTestDummy = true). Auto-created as a capsule if left empty.")]
    [SerializeField] private GhostTarget dummyTarget;

    [Tooltip("Optional reference material (Mat_GhostSpectral) used if the dummy capsule is auto-created.")]
    [SerializeField] private Material spectralMaterial;

    [Tooltip("Optional capture VFX prefab (VFX_GhostSoulDustDispersion) used if auto-created.")]
    [SerializeField] private GameObject captureVfxPrefab;

    [Tooltip("Optional peeling ash VFX prefab (VFX_GhostPeelingAshLoop) used if auto-created.")]
    [SerializeField] private GameObject peelingAshVfxPrefab;

    [Header("Reveal & Reset Settings")]
    [Tooltip("Suspense beat (seconds) where glowing eyes + coiled mist stare out of the newly opened cupboard/drawer.")]
    [Range(0.05f, 0.75f)]
    [SerializeField] private float revealSuspenseSeconds = 0.22f;

    [Tooltip("Seconds for the dummy ghost body to materialize from inside to EmergePoint.")]
    [Range(0.15f, 1.0f)]
    [SerializeField] private float emergeDuration = 0.36f;

    [Tooltip("Seconds for the dummy to dissolve back into the crack when you close the cupboard/drawer without shooting it.")]
    [Range(0.15f, 1.0f)]
    [SerializeField] private float suckBackDuration = 0.34f;

    [Tooltip("Open ratio at or below which the cupboard/drawer counts as closed again and re-arms the dummy inside.")]
    [Range(0.02f, 0.35f)]
    [SerializeField] private float closeResetRatio = 0.15f;

    [Tooltip("Seconds after banishing the dummy before closing the furniture re-arms a fresh ghost inside.")]
    [Range(0.5f, 8.0f)]
    [SerializeField] private float postCaptureCooldown = 2.0f;

    [Header("Hover Visuals (When Emerged)")]
    [SerializeField] private float hoverAmplitude = 0.06f;
    [SerializeField] private float hoverFrequency = 2.4f;
    [SerializeField] private Color spectralBlueRim = new Color(0.16f, 0.72f, 1.0f, 1.0f);
    [SerializeField] private Color suckInPurpleRim = new Color(0.58f, 0.22f, 1.0f, 1.0f);

    [Header("Current State (Read Only)")]
    [SerializeField] private DummyState currentState = DummyState.HiddenInside;

    private GhostFurnitureContainer m_Container;
    private Transform m_PlayerHead;
    private Vector3 m_DummyBaseScale = Vector3.one;
    private Vector3 m_EmergedBasePosition;
    private float m_HoverPhase = 0f;
    private float m_PostCaptureTimer = 0f;
    private Coroutine m_TransitionCoroutine;

    public DummyState CurrentState => currentState;

    private void Awake()
    {
        m_Container = GetComponent<GhostFurnitureContainer>();
        if (m_Container != null)
        {
            // Reserve immediately in Awake (execution order -30) so GhostAI skips this test station on Frame 0!
            m_Container.SetReservedForTestDummy(true);
        }
    }

    private void Start()
    {
        if (Camera.main != null)
        {
            m_PlayerHead = Camera.main.transform;
        }

        EnsureDummyTargetExists();

        if (dummyTarget != null)
        {
            m_DummyBaseScale = dummyTarget.transform.localScale;
            dummyTarget.SetSuppressAutoDummyRespawn(true);
            HideDummyInsideImmediately();
        }
    }

    private void OnDestroy()
    {
        if (m_Container != null)
        {
            m_Container.SetReservedForTestDummy(false);
            m_Container.SetOccupied(false);
        }
    }

    private void Update()
    {
        if (m_Container == null || dummyTarget == null)
            return;

        if (m_PlayerHead == null && Camera.main != null)
        {
            m_PlayerHead = Camera.main.transform;
        }

        switch (currentState)
        {
            case DummyState.HiddenInside:
                // Track InteriorPosition so the parked dummy follows Sliding Drawer cleanly
                dummyTarget.transform.position = m_Container.InteriorPosition;
                if (m_Container.IsOpenPastRevealThreshold)
                {
                    StartTransition(EmergeRoutine());
                }
                break;

            case DummyState.EmergedWaiting:
                if (dummyTarget.IsCaptured)
                {
                    m_PostCaptureTimer = postCaptureCooldown;
                    currentState = DummyState.WaitingForCloseToRearm;
                    break;
                }

                // Closing the cupboard or drawer without shooting sucks the dummy smoothly back inside!
                if (m_Container.OpenRatio <= closeResetRatio)
                {
                    StartTransition(SuckBackInRoutine());
                    break;
                }

                UpdateEmergedHoverAndFacing();
                break;

            case DummyState.WaitingForCloseToRearm:
                if (m_PostCaptureTimer > 0f)
                {
                    m_PostCaptureTimer -= Time.deltaTime;
                }
                else if (m_Container.OpenRatio <= closeResetRatio)
                {
                    HideDummyInsideImmediately();
                }
                break;
        }
    }

    [ContextMenu("Re-Hide Dummy Inside Now")]
    public void HideDummyInsideImmediately()
    {
        StopActiveTransition();
        if (m_Container == null || dummyTarget == null)
            return;

        dummyTarget.ResetTarget();
        dummyTarget.SetSuppressAutoDummyRespawn(true);
        dummyTarget.transform.localScale = m_DummyBaseScale;
        dummyTarget.transform.position = m_Container.InteriorPosition;
        dummyTarget.SetSpectralState(0f, false, suckInPurpleRim, 0f);
        dummyTarget.SetContainerHidden(true);

        m_Container.SetReservedForTestDummy(true);
        m_Container.SetOccupied(true);
        currentState = DummyState.HiddenInside;
    }

    private void StartTransition(IEnumerator routine)
    {
        StopActiveTransition();
        m_TransitionCoroutine = StartCoroutine(routine);
    }

    private void StopActiveTransition()
    {
        if (m_TransitionCoroutine != null)
        {
            StopCoroutine(m_TransitionCoroutine);
            m_TransitionCoroutine = null;
        }
    }

    private IEnumerator EmergeRoutine()
    {
        currentState = DummyState.Emerging;

        // 1. Suspense beat: glowing eyes + coiled dark mist stare out of the newly opened cupboard/drawer!
        m_Container.PlayInteriorRevealVfx();
        float suspense = Mathf.Max(0.05f, revealSuspenseSeconds);
        float s = 0f;
        while (s < suspense)
        {
            s += Time.deltaTime;
            yield return null;
        }

        // 2. Burst outward to VR-safe emerge point in front of the furniture
        Vector3 startPos = m_Container.InteriorPosition;
        Vector3 emergePos = m_Container.GetSafeEmergePosition(m_PlayerHead);
        m_Container.PlayBurstEmergeVfx(emergePos);
        m_Container.SetOccupied(false);

        dummyTarget.SetContainerHidden(false);
        FacePlayerHorizontally(emergePos);

        Vector3 startScale = Vector3.Scale(m_DummyBaseScale, new Vector3(0.42f, 0.65f, 0.42f));
        float dur = Mathf.Max(0.12f, emergeDuration);
        float t = 0f;
        while (t < dur)
        {
            if (dummyTarget.IsCaptured)
            {
                m_PostCaptureTimer = postCaptureCooldown;
                currentState = DummyState.WaitingForCloseToRearm;
                m_TransitionCoroutine = null;
                yield break;
            }

            t += Time.deltaTime;
            float u = Mathf.Clamp01(t / dur);
            float easeOut = 1f - Mathf.Pow(1f - u, 3f);

            dummyTarget.transform.position = Vector3.Lerp(startPos, emergePos, easeOut);
            dummyTarget.transform.localScale = Vector3.Lerp(startScale, m_DummyBaseScale, easeOut);
            dummyTarget.SetSpectralState(easeOut, true, spectralBlueRim, Mathf.Lerp(2.15f, 1.45f, easeOut));
            yield return null;
        }

        m_EmergedBasePosition = emergePos;
        m_HoverPhase = 0f;
        dummyTarget.transform.position = emergePos;
        dummyTarget.transform.localScale = m_DummyBaseScale;
        dummyTarget.SetSpectralState(1.0f, false, spectralBlueRim, 1.45f);

        currentState = DummyState.EmergedWaiting;
        m_TransitionCoroutine = null;
    }

    private IEnumerator SuckBackInRoutine()
    {
        currentState = DummyState.SuckingBackIn;
        Vector3 startPos = dummyTarget.transform.position;
        Vector3 crackPos = m_Container.CrackLeakPosition;
        float dur = Mathf.Max(0.12f, suckBackDuration);

        m_Container.PlaySuckInVfx(startPos);

        float t = 0f;
        while (t < dur)
        {
            if (dummyTarget.IsCaptured)
            {
                m_PostCaptureTimer = postCaptureCooldown;
                currentState = DummyState.WaitingForCloseToRearm;
                m_TransitionCoroutine = null;
                yield break;
            }

            t += Time.deltaTime;
            float u = Mathf.Clamp01(t / dur);
            float ease = u * u * (3f - 2f * u);

            dummyTarget.transform.position = Vector3.Lerp(startPos, crackPos, ease);
            dummyTarget.transform.localScale = Vector3.Lerp(m_DummyBaseScale, Vector3.Scale(m_DummyBaseScale, new Vector3(0.22f, 0.55f, 0.22f)), ease);
            dummyTarget.SetSpectralState(1f - ease, true, suckInPurpleRim, Mathf.Lerp(1.8f, 0.5f, ease));
            yield return null;
        }

        m_TransitionCoroutine = null;
        HideDummyInsideImmediately();
    }

    private void UpdateEmergedHoverAndFacing()
    {
        m_HoverPhase += Time.deltaTime * hoverFrequency;
        float yOff = Mathf.Sin(m_HoverPhase) * hoverAmplitude;
        dummyTarget.transform.position = new Vector3(m_EmergedBasePosition.x, m_EmergedBasePosition.y + yOff, m_EmergedBasePosition.z);
        FacePlayerHorizontally(m_EmergedBasePosition);
    }

    private void FacePlayerHorizontally(Vector3 fromPos)
    {
        if (m_PlayerHead == null)
            return;

        Vector3 dir = m_PlayerHead.position - fromPos;
        dir.y = 0f;
        if (dir.sqrMagnitude > 0.001f)
        {
            Quaternion targetRot = Quaternion.LookRotation(dir.normalized, Vector3.up);
            dummyTarget.transform.rotation = Quaternion.Slerp(dummyTarget.transform.rotation, targetRot, Time.deltaTime * 8f);
        }
    }

    private void EnsureDummyTargetExists()
    {
        if (dummyTarget != null)
            return;

        GameObject capsule = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        capsule.name = $"{gameObject.name}_GhostDummy";
        capsule.transform.position = m_Container != null ? m_Container.InteriorPosition : transform.position;
        capsule.transform.rotation = Quaternion.identity;
        capsule.transform.localScale = Vector3.one;

        dummyTarget = capsule.AddComponent<GhostTarget>();
    }
}
