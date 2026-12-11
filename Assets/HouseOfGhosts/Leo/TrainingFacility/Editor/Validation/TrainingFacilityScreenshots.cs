using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace HouseOfGhosts.Training.EditorTools
{
    /// <summary>
    /// Renders fixed viewpoints of the Training Facility to PNG files in Library/TrainingFacility/Shots (never into
    /// Assets). "screenshots" renders the scene as it is in the Editor; "play-screenshots" enters play mode first so
    /// the runtime-built terminals, raised targets and the training ghost are visible, then leaves play mode again.
    /// These are desktop renders from a normal camera, not headset captures.
    /// </summary>
    [InitializeOnLoad]
    public static class TrainingFacilityScreenshots
    {
        const string k_PlayFlag = "HoG.Training.PlayShots";
        const string k_ExitFlag = "HoG.Training.PlayShots.Exit";
        public static string OutputFolder => Path.GetFullPath("Library/TrainingFacility/Shots");

        struct View
        {
            public string name;
            public Vector3 position, target;
            public float fov;
            public View(string name, float px, float py, float pz, float tx, float ty, float tz, float fov = 80f)
            {
                this.name = name;
                position = new Vector3(px, py, pz);
                target = new Vector3(tx, ty, tz);
                this.fov = fov;
            }
        }

        static readonly View[] k_Views =
        {
            new View("01_reception_spawn", 0f, 1.6f, -2.6f, 0f, 1.5f, 3f),
            new View("02_reception_console", 1.6f, 1.6f, 0f, -3f, 1.5f, 0f),
            new View("03_reception_back", 0f, 1.6f, 1.6f, 0f, 1.4f, -3f),
            new View("04_reception_module", -0.6f, 1.6f, 0.6f, 3f, 1.45f, 0.6f, 60f),
            new View("05_corridor", 0f, 1.6f, 4f, 0f, 1.5f, 30f),
            new View("06_movement_door", -2.2f, 1.6f, 8f, -8f, 1f, 8f),
            new View("07_movement_terminal", -5.2f, 1.6f, 9.6f, -5.2f, 1.45f, 12f, 60f),
            new View("08_movement_back", -9f, 1.6f, 11.3f, -4f, 1f, 6f),
            new View("09_interaction_door", 2.2f, 1.6f, 8f, 12f, 1f, 8f),
            new View("10_interaction_north", 8.7f, 1.6f, 7.2f, 8.7f, 1f, 11.5f),
            new View("11_interaction_south", 8.7f, 1.6f, 9.4f, 8.7f, 1f, 5f),
            new View("12_interaction_panels", 4.6f, 1.6f, 8f, 1.7f, 1.45f, 8f),
            new View("13_equipment_door", -2.2f, 1.6f, 17f, -7f, 1.2f, 18f),
            new View("14_equipment_north", -4.9f, 1.6f, 17.4f, -4.9f, 1.3f, 21f),
            new View("15_equipment_plate", -4.7f, 1.6f, 17.5f, -4.7f, 1.5f, 13f),
            new View("16_lab_door", 2.2f, 1.6f, 17f, 8f, 1.2f, 17f),
            new View("17_lab_terminal", 3.5f, 1.6f, 18.7f, 3.5f, 1.5f, 21f, 60f),
            new View("18_range_door", 2.2f, 1.6f, 29f, 20f, 1.5f, 29f),
            new View("19_range_line", 6.4f, 1.6f, 29f, 20f, 1.7f, 29f),
            new View("20_range_terminal", 4.7f, 1.6f, 25.4f, 4.7f, 1.5f, 23f, 60f),
            new View("21_range_scoreboard", 6.4f, 1.6f, 29f, 12.2f, 3.3f, 29f, 50f),
            new View("22_range_side", 9f, 2.6f, 24f, 16f, 1f, 31f),
            new View("23_simulation_door", -2.2f, 1.6f, 29f, -10f, 1.2f, 29f),
            new View("24_simulation_briefing", -4f, 1.6f, 25.4f, -4f, 1.5f, 23f, 60f),
            new View("25_house_hall", -6.9f, 1.6f, 29f, -11f, 1.2f, 29.6f),
            new View("26_house_living", -7.8f, 1.6f, 31.3f, -7.4f, 1f, 34f),
            new View("27_house_study", -9.6f, 1.6f, 28f, -12.5f, 1f, 25f),
        };

        static int s_Frames;

        static TrainingFacilityScreenshots()
        {
            if (SessionState.GetBool(k_PlayFlag, false))
                EditorApplication.update += PlayUpdate;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        static void OnPlayModeChanged(PlayModeStateChange change)
        {
            if (change != PlayModeStateChange.EnteredEditMode || !SessionState.GetBool(k_ExitFlag, false))
                return;
            SessionState.SetBool(k_ExitFlag, false);
            PlayerPrefs.DeleteKey(TrainingPrefs.TestScopeKey);
            PlayerPrefs.Save();
            // A batch run has nothing left to do once the pictures are written.
            if (Application.isBatchMode)
                EditorApplication.delayCall += () => EditorApplication.Exit(0);
        }

        [TrainingBridgeCommand("screenshots")]
        public static void CaptureEdit()
        {
            EditorSceneManager.OpenScene(TrainingFacilityBuilder.ScenePath, OpenSceneMode.Single);
            Capture("edit");
        }

        /// <summary>Batch entry point: -executeMethod ...TrainingFacilityScreenshots.CapturePlay (without -quit).</summary>
        [TrainingBridgeCommand("play-screenshots")]
        public static void CapturePlay()
        {
            EditorSceneManager.OpenScene(TrainingFacilityBuilder.ScenePath, OpenSceneMode.Single);
            // Pictures must not change the player's training record or range settings.
            PlayerPrefs.SetString(TrainingPrefs.TestScopeKey, "Screenshots.");
            PlayerPrefs.Save();
            SessionState.SetBool(k_PlayFlag, true);
            EditorApplication.EnterPlaymode();
        }

        static void PlayUpdate()
        {
            if (!EditorApplication.isPlaying)
                return;
            s_Frames++;
            if (s_Frames == 60)
            {
                // Bring the scene to life for the pictures: targets up, a ghost in the lab.
                var range = Object.FindFirstObjectByType<RangeController>();
                if (range != null)
                    range.SetFreeConfig(RangeController.ConfigAll);
                var lab = Object.FindFirstObjectByType<GhostLabController>();
                if (lab != null)
                    lab.StartScenario(GhostLabScenario.Sandbox);
            }
            if (s_Frames < 200)
                return;
            EditorApplication.update -= PlayUpdate;
            try
            {
                Capture("play");
            }
            finally
            {
                TrainingPrefs.ClearScope();
                SessionState.SetBool(k_PlayFlag, false);
                SessionState.SetBool(k_ExitFlag, true);
                EditorApplication.ExitPlaymode();
            }
        }

        static void Capture(string prefix)
        {
            Directory.CreateDirectory(OutputFolder);
            var cameraObject = new GameObject("Training Screenshot Camera") { hideFlags = HideFlags.HideAndDontSave };
            var camera = cameraObject.AddComponent<Camera>();
            camera.enabled = false;
            camera.nearClipPlane = 0.05f;
            camera.farClipPlane = 80f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            cameraObject.AddComponent<UniversalAdditionalCameraData>();
            var texture = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            var readback = new Texture2D(texture.width, texture.height, TextureFormat.RGB24, false);

            void Shot(string name)
            {
                var request = new UniversalRenderPipeline.SingleCameraRequest { destination = texture };
                if (RenderPipeline.SupportsRenderRequest(camera, request))
                    RenderPipeline.SubmitRenderRequest(camera, request);
                else
                {
                    camera.targetTexture = texture;
                    camera.Render();
                    camera.targetTexture = null;
                }
                var previous = RenderTexture.active;
                RenderTexture.active = texture;
                readback.ReadPixels(new Rect(0, 0, texture.width, texture.height), 0, 0);
                readback.Apply();
                RenderTexture.active = previous;
                File.WriteAllBytes(Path.Combine(OutputFolder, $"{prefix}_{name}.png"), readback.EncodeToPNG());
            }

            foreach (var view in k_Views)
            {
                camera.orthographic = false;
                camera.fieldOfView = view.fov;
                camera.transform.position = view.position;
                camera.transform.LookAt(view.target);
                Shot(view.name);
            }

            // Floor plan: looking straight down from just under the ceilings.
            camera.orthographic = true;
            camera.orthographicSize = 20f;
            camera.aspect = 16f / 9f;
            camera.transform.position = new Vector3(3f, 2.75f, 16f);
            camera.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            camera.nearClipPlane = 0.01f;
            Shot("00_floorplan");

            Object.DestroyImmediate(readback);
            texture.Release();
            Object.DestroyImmediate(texture);
            Object.DestroyImmediate(cameraObject);
            Debug.Log($"[TrainingFacility] Screenshots ({prefix}) written to {OutputFolder}");
        }
    }
}
