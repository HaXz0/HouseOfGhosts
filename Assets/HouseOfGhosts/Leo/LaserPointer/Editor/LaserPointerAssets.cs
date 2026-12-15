using System.IO;
using UnityEditor;
using UnityEngine;

namespace HouseOfGhosts.Pointer.EditorTools
{
    /// <summary>
    /// Creates the LaserPointerStyle asset in Resources when it is missing and makes sure it refers to both pointer
    /// shaders. That reference is what puts the shaders into a build; the pointer itself is added to the rig at runtime,
    /// so nothing in a scene refers to them.
    /// </summary>
    public static class LaserPointerAssets
    {
        public const string ResourcesFolder = "Assets/HouseOfGhosts/Leo/LaserPointer/Resources/HouseOfGhostsLaserPointer";
        public const string StylePath = ResourcesFolder + "/LaserPointerStyle.asset";

        [MenuItem("Tools/House of Ghosts/Laser Pointer/Select Style Asset", priority = 60)]
        public static void SelectStyle()
        {
            var style = EnsureStyle();
            Selection.activeObject = style;
            EditorGUIUtility.PingObject(style);
        }

        /// <summary>Batch entry point: -executeMethod HouseOfGhosts.Pointer.EditorTools.LaserPointerAssets.EnsureStyleCommand -quit</summary>
        public static void EnsureStyleCommand()
        {
            var style = EnsureStyle();
            Debug.Log($"[LaserPointer] Style asset ready at {StylePath}. Beam shader: {style.beamShader != null}. Cursor shader: {style.cursorShader != null}.");
        }

        public static LaserPointerStyle EnsureStyle()
        {
            var style = AssetDatabase.LoadAssetAtPath<LaserPointerStyle>(StylePath);
            if (style == null)
            {
                Directory.CreateDirectory(ResourcesFolder);
                AssetDatabase.Refresh();
                style = ScriptableObject.CreateInstance<LaserPointerStyle>();
                AssetDatabase.CreateAsset(style, StylePath);
            }

            var beam = Shader.Find(LaserPointerStyle.BeamShaderName);
            var cursor = Shader.Find(LaserPointerStyle.CursorShaderName);
            if (style.beamShader != beam && beam != null || style.cursorShader != cursor && cursor != null)
            {
                if (beam != null)
                    style.beamShader = beam;
                if (cursor != null)
                    style.cursorShader = cursor;
                EditorUtility.SetDirty(style);
            }

            AssetDatabase.SaveAssets();
            return style;
        }
    }
}
