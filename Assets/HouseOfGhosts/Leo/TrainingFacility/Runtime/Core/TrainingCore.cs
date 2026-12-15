using System;
using System.Collections.Generic;
using Unity.XR.CoreUtils;
using UnityEngine;

namespace HouseOfGhosts.Training
{
    /// <summary>
    /// Every PlayerPrefs key of the Training Facility starts with "HoG.Training." so nothing here can collide with
    /// gameplay saves, comfort settings or menu settings.
    /// </summary>
    public static class TrainingPrefs
    {
        public const string Prefix = "HoG.Training.";

        /// <summary>Tests set this to keep their keys apart from the player's real training record.</summary>
        public const string TestScopeKey = Prefix + "__TestScope";

        /// <summary>
        /// Extra key prefix. Empty in the game. Automated tests set it (and <see cref="TestScopeKey"/>, which survives the
        /// domain reload of entering play mode) so they never read or write the player's real training record.
        /// </summary>
        public static string Scope
        {
            get
            {
                if (s_Scope == null)
                    s_Scope = Application.isEditor ? PlayerPrefs.GetString(TestScopeKey, string.Empty) : string.Empty;
                return s_Scope;
            }
            set => s_Scope = value ?? string.Empty;
        }

        static string s_Scope;

        public static string Key(string name)
        {
            var key = Prefix + Scope + name;
            // Tests run inside a scope and remember what they touched, so they can clean up after themselves.
            if (Scope.Length > 0)
                s_ScopedKeys.Add(key);
            return key;
        }

        static readonly System.Collections.Generic.HashSet<string> s_ScopedKeys = new System.Collections.Generic.HashSet<string>();

        /// <summary>Deletes every key used while a scope was set, then leaves the scope.</summary>
        public static void ClearScope()
        {
            foreach (var key in s_ScopedKeys)
                PlayerPrefs.DeleteKey(key);
            s_ScopedKeys.Clear();
            Scope = string.Empty;
        }
        public static int GetInt(string name, int fallback = 0) => PlayerPrefs.GetInt(Key(name), fallback);
        public static void SetInt(string name, int value) => PlayerPrefs.SetInt(Key(name), value);
        public static float GetFloat(string name, float fallback = 0f) => PlayerPrefs.GetFloat(Key(name), fallback);
        public static void SetFloat(string name, float value) => PlayerPrefs.SetFloat(Key(name), value);
        public static bool GetBool(string name, bool fallback = false) => PlayerPrefs.GetInt(Key(name), fallback ? 1 : 0) != 0;
        public static void SetBool(string name, bool value) => PlayerPrefs.SetInt(Key(name), value ? 1 : 0);
        public static string GetString(string name, string fallback = "") => PlayerPrefs.GetString(Key(name), fallback);
        public static void SetString(string name, string value) => PlayerPrefs.SetString(Key(name), value ?? string.Empty);
        public static bool Has(string name) => PlayerPrefs.HasKey(Key(name));
        public static void Delete(string name) => PlayerPrefs.DeleteKey(Key(name));
        public static void Save() => PlayerPrefs.Save();
    }

    /// <summary>Finds the player's XR Origin and head camera once and caches them. No per-frame scene searches.</summary>
    public static class TrainingPlayer
    {
        static XROrigin s_Origin;
        static Camera s_Head;

        public static XROrigin Origin
        {
            get
            {
                if (s_Origin == null)
                    s_Origin = UnityEngine.Object.FindFirstObjectByType<XROrigin>();
                return s_Origin;
            }
        }

        public static Camera Head
        {
            get
            {
                if (s_Head == null)
                {
                    var origin = Origin;
                    s_Head = origin != null && origin.Camera != null ? origin.Camera : Camera.main;
                }
                return s_Head;
            }
        }

        public static bool HasPlayer => Head != null;
        public static Vector3 HeadPosition => Head != null ? Head.transform.position : Vector3.zero;

        /// <summary>Head position projected to the rig's floor height.</summary>
        public static Vector3 FeetPosition
        {
            get
            {
                var head = HeadPosition;
                var origin = Origin;
                return new Vector3(head.x, origin != null ? origin.transform.position.y : 0f, head.z);
            }
        }

        public static void Forget()
        {
            s_Origin = null;
            s_Head = null;
        }
    }

    /// <summary>Anything that can be put back to its starting state (equipment, props, exercises).</summary>
    public interface ITrainingResettable
    {
        void ResetToStart();
    }

    /// <summary>Axis-aligned box in world space used for room and zone checks (cheap, no physics triggers).</summary>
    [Serializable]
    public struct TrainingZone
    {
        public Vector3 center;
        public Vector3 size;

        public TrainingZone(Vector3 center, Vector3 size)
        {
            this.center = center;
            this.size = size;
        }

        public bool Contains(Vector3 point, float margin = 0f)
        {
            var half = size * 0.5f + Vector3.one * margin;
            var local = point - center;
            return Mathf.Abs(local.x) <= half.x && Mathf.Abs(local.y) <= half.y && Mathf.Abs(local.z) <= half.z;
        }

        /// <summary>Horizontal check only; use for floor markers so the player's height does not matter.</summary>
        public bool ContainsXZ(Vector3 point, float margin = 0f)
        {
            var local = point - center;
            return Mathf.Abs(local.x) <= size.x * 0.5f + margin && Mathf.Abs(local.z) <= size.z * 0.5f + margin;
        }
    }

    /// <summary>Small helper so components never allocate when they look up their siblings.</summary>
    public static class TrainingUtil
    {
        static readonly List<ITrainingResettable> s_Resettables = new List<ITrainingResettable>();

        public static void ResetAllIn(GameObject root)
        {
            if (root == null)
                return;
            s_Resettables.Clear();
            root.GetComponentsInChildren(true, s_Resettables);
            for (var index = 0; index < s_Resettables.Count; index++)
                s_Resettables[index].ResetToStart();
            s_Resettables.Clear();
        }

        public static string FormatTime(float seconds)
        {
            seconds = Mathf.Max(0f, seconds);
            var whole = Mathf.CeilToInt(seconds);
            return $"{whole / 60}:{whole % 60:00}";
        }
    }
}
