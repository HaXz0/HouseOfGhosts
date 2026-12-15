using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Locomotion;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Comfort;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Movement;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Turning;
using UnityEngine.XR.Interaction.Toolkit.Samples.StarterAssets;

/// <summary>
/// Applies <see cref="ComfortSettings"/> to the XR Origin's locomotion providers and tunneling vignette.
/// Create it once (e.g. in Start) with <see cref="FindInScene"/>; it does not search the scene again afterwards.
/// </summary>
public sealed class PlayerComfortRig
{
    readonly List<LocomotionVignetteProvider> m_VignetteProviders = new List<LocomotionVignetteProvider>();

    ControllerInputActionManager[] m_InputManagers;
    DynamicMoveProvider[] m_MoveProviders;
    SnapTurnProvider[] m_SnapTurnProviders;
    ContinuousTurnProvider[] m_ContinuousTurnProviders;
    LocomotionProvider[] m_LocomotionProviders;
    TunnelingVignetteController m_VignetteController;

    public float DefaultMoveSpeed => m_MoveProviders.Length > 0 ? m_MoveProviders[0].moveSpeed : 2.5f;
    public float DefaultSnapAngle => m_SnapTurnProviders.Length > 0 ? m_SnapTurnProviders[0].turnAmount : 45f;
    public float DefaultTurnSpeed => m_ContinuousTurnProviders.Length > 0 ? m_ContinuousTurnProviders[0].turnSpeed : 60f;

    public static PlayerComfortRig FindInScene()
    {
        return new PlayerComfortRig
        {
            m_InputManagers = Object.FindObjectsByType<ControllerInputActionManager>(FindObjectsInactive.Include, FindObjectsSortMode.None),
            m_MoveProviders = Object.FindObjectsByType<DynamicMoveProvider>(FindObjectsInactive.Include, FindObjectsSortMode.None),
            m_SnapTurnProviders = Object.FindObjectsByType<SnapTurnProvider>(FindObjectsInactive.Include, FindObjectsSortMode.None),
            m_ContinuousTurnProviders = Object.FindObjectsByType<ContinuousTurnProvider>(FindObjectsInactive.Include, FindObjectsSortMode.None),
            m_LocomotionProviders = Object.FindObjectsByType<LocomotionProvider>(FindObjectsInactive.Include, FindObjectsSortMode.None),
        };
    }

    public ComfortSettings LoadSettings()
    {
        return ComfortSettings.Load(DefaultMoveSpeed, DefaultSnapAngle, DefaultTurnSpeed);
    }

    public void Apply(ComfortSettings settings)
    {
        foreach (var inputManager in m_InputManagers)
        {
            inputManager.independentTurning = true;
            inputManager.smoothMotionEnabled = settings.SmoothMovement;
            inputManager.smoothTurnEnabled = settings.SmoothTurning;
        }

        foreach (var moveProvider in m_MoveProviders)
            moveProvider.moveSpeed = settings.MoveSpeed;

        foreach (var snapTurnProvider in m_SnapTurnProviders)
        {
            snapTurnProvider.turnAmount = settings.SnapAngle;
            snapTurnProvider.enableTurnAround = false;
        }

        foreach (var turnProvider in m_ContinuousTurnProviders)
        {
            turnProvider.turnSpeed = settings.TurnSpeed;
            turnProvider.enableTurnAround = false;
        }

        ApplyVignette(settings);
    }

    /// <summary>
    /// Spawns the tunneling vignette prefab on the player camera and links it to the locomotion providers.
    /// </summary>
    public void CreateVignette(GameObject vignettePrefab, Transform playerCamera, ComfortSettings settings)
    {
        if (playerCamera == null || vignettePrefab == null || m_VignetteController != null)
            return;

        var vignetteObject = Object.Instantiate(vignettePrefab, playerCamera, false);
        vignetteObject.name = "Player Tunneling Vignette";
        m_VignetteController = vignetteObject.GetComponent<TunnelingVignetteController>();
        if (m_VignetteController == null)
            m_VignetteController = vignetteObject.AddComponent<TunnelingVignetteController>();

        m_VignetteProviders.Clear();
        foreach (var locomotionProvider in m_LocomotionProviders)
        {
            if (!(locomotionProvider is ContinuousMoveProvider) &&
                !(locomotionProvider is SnapTurnProvider) &&
                !(locomotionProvider is ContinuousTurnProvider) &&
                !(locomotionProvider is TeleportationProvider))
                continue;

            m_VignetteProviders.Add(new LocomotionVignetteProvider
            {
                locomotionProvider = locomotionProvider,
                enabled = true,
            });
        }

        m_VignetteController.locomotionVignetteProviders = m_VignetteProviders;
        ApplyVignette(settings);
    }

    // One lock shared by every PlayerComfortRig in the scene (pause menu, wrist menu, calibration, main menu).
    // Each system suppresses under its own owner; locomotion only comes back when the last owner lets go, so closing
    // calibration inside the pause menu can no longer give the player their stick back while the game is paused.
    static readonly Dictionary<LocomotionProvider, bool> s_SavedStates = new Dictionary<LocomotionProvider, bool>();
    static readonly List<object> s_Owners = new List<object>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        s_SavedStates.Clear();
        s_Owners.Clear();
    }

    /// <summary>True while any system holds the locomotion lock.</summary>
    public static bool LocomotionSuppressed => s_Owners.Count > 0;

    /// <summary>Temporarily disables all locomotion for this rig as owner. Prefer the overload with an explicit owner.</summary>
    public void SuppressLocomotion() => SuppressLocomotion(this);

    public void RestoreLocomotion() => RestoreLocomotion(this);

    /// <summary>
    /// Disables all locomotion until <paramref name="owner"/> calls <see cref="RestoreLocomotion(object)"/>.
    /// Calling it twice with the same owner is harmless.
    /// </summary>
    public void SuppressLocomotion(object owner)
    {
        if (owner == null)
            owner = this;
        PruneOwners();
        if (!s_Owners.Contains(owner))
            s_Owners.Add(owner);

        foreach (var provider in m_LocomotionProviders)
        {
            if (provider == null || s_SavedStates.ContainsKey(provider))
                continue;
            s_SavedStates[provider] = provider.enabled;
            provider.enabled = false;
        }
    }

    /// <summary>Releases <paramref name="owner"/>'s lock; locomotion returns when no other owner holds it.</summary>
    public void RestoreLocomotion(object owner)
    {
        if (owner == null)
            owner = this;
        s_Owners.Remove(owner);
        PruneOwners();
        if (s_Owners.Count > 0)
            return;

        foreach (var providerState in s_SavedStates)
        {
            if (providerState.Key != null)
                providerState.Key.enabled = providerState.Value;
        }

        s_SavedStates.Clear();
    }

    /// <summary>Drops every owner and restores locomotion (scene changes, safety net).</summary>
    public static void ReleaseAllLocomotionLocks()
    {
        s_Owners.Clear();
        foreach (var providerState in s_SavedStates)
        {
            if (providerState.Key != null)
                providerState.Key.enabled = providerState.Value;
        }
        s_SavedStates.Clear();
    }

    static void PruneOwners()
    {
        // A destroyed component (scene change) can never release its lock; forget it.
        for (var i = s_Owners.Count - 1; i >= 0; i--)
        {
            if (s_Owners[i] is Object unityObject && unityObject == null)
                s_Owners.RemoveAt(i);
        }
        if (s_Owners.Count == 0)
        {
            var stale = false;
            foreach (var key in s_SavedStates.Keys)
            {
                if (key == null)
                {
                    stale = true;
                    break;
                }
            }
            if (stale)
                s_SavedStates.Clear();
        }
    }

    void ApplyVignette(ComfortSettings settings)
    {
        if (m_VignetteController == null)
            return;

        var parameters = m_VignetteController.defaultParameters;
        parameters.apertureSize = settings.VignetteEnabled ? Mathf.Lerp(1f, 0.35f, settings.VignetteStrength) : 1f;
        m_VignetteController.defaultParameters = parameters;
    }
}
