using System.Collections.Generic;
using HouseOfGhosts.Menu;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace HouseOfGhosts.Training.EditorTools
{
    public static partial class TrainingFacilityBuilder
    {
        static readonly Color k_Warm = new Color(1f, 0.9f, 0.76f);
        static readonly Color k_Cool = new Color(0.82f, 0.9f, 1f);
        const float k_Door = 1.6f;

        static RoomSpec Spec(string name, float x0, float x1, float z0, float z1, float height, Material floor, Material wall)
        {
            return new RoomSpec { name = name, x0 = x0, x1 = x1, z0 = z0, z1 = z1, height = height, floor = floor, wall = wall, ceiling = mCeiling, trim = mTrim };
        }

        static readonly Vector3 N = Vector3.forward, S = Vector3.back, E = Vector3.right, W = Vector3.left;

        // =====================================================================
        // Reception
        // =====================================================================
        static void BuildReception()
        {
            var spec = Spec("Reception", -3f, 3f, -3f, 3f, 3.2f, mWood, mWall).Open(Side.North, 0f, k_Door);
            var room = Kit.Room(spec, s_Root).transform;
            Lamps(room, spec, 2, 2, k_Warm, 2.6f, 6.5f);

            // Welcome sign above the corridor door.
            Kit.Text("Title", room, new Vector3(0f, 2.78f, 2.985f), S, "THE TRAINING FACILITY", 0.2f, k_Gold, true, 5f);
            Kit.Text("Subtitle", room, new Vector3(0f, 2.52f, 2.985f), S, "PARANORMAL INVESTIGATION  ·  OPTIONAL TRAINING", 0.062f, k_Muted, false, 5f).characterSpacing = 8f;

            // Reception console (west wall).
            var console = Kit.Screen("Reception Console", room, new Vector3(-2.97f, 1.55f, 0f), E, 2.2f, 2.2f * 1300f / 2300f, mHousing);
            var consoleUi = console.gameObject.AddComponent<ReceptionConsoleUI>();
            Kit.Set(consoleUi, "manager", s_Manager);
            Kit.Set(consoleUi, "worldWidth", 2.2f);
            var desk = Kit.Group("Desk", room);
            Kit.Box("Desk Top", desk.transform, new Vector3(-2.62f, 0.78f, 0f), new Vector3(0.6f, 0.06f, 2.6f), mTrim);
            Kit.Box("Desk Body", desk.transform, new Vector3(-2.7f, 0.375f, 0f), new Vector3(0.4f, 0.75f, 2.5f), mCrate);
            Kit.Box("Desk Inlay", desk.transform, new Vector3(-2.335f, 0.78f, 0f), new Vector3(0.03f, 0.065f, 2.6f), mGold, false);

            // Exit and developer terminals (south wall, behind the spawn point).
            ActionPanel(room, "Exit Terminal", new Vector3(1.45f, 1.4f, -2.97f), N, "EXIT", "Leave the facility",
                "Return to the main menu. Your training record and range bests are saved. Running exercises are stopped first.", null, 0.95f, new Vector2(1100f, 760f),
                new PanelAction("RETURN TO MAIN MENU", MenuIcon.Exit, true, s_Manager.ReturnToMainMenu));
            var developer = ActionPanel(room, "Developer Terminal", new Vector3(-1.45f, 1.4f, -2.97f), N, "DEVELOPER TOOLS", "Test controls",
                "Shown in the Editor and in development builds only.", null, 0.95f, new Vector2(1100f, 1120f),
                new PanelAction("STOP ALL EXERCISES", MenuIcon.Pause, false, s_Manager.StopEverything),
                new PanelAction("RESET ALL EQUIPMENT", MenuIcon.Restart, false, s_Manager.ResetAllEquipment),
                new PanelAction("FREE PRACTICE MODE", MenuIcon.Play, false, s_Manager.SetFreePractice),
                new PanelAction("GUIDED MODE", MenuIcon.Question, false, s_Manager.SetGuided),
                new PanelAction("RESET TRAINING RECORD", MenuIcon.Warning, true, s_Manager.ResetTrainingRecord));
            developer.developerOnly = true;
            developer.showPerformance = true;

            // A rug and a bench make it a room rather than a box.
            Kit.Box("Rug", room, new Vector3(0f, 0.008f, -0.4f), new Vector3(2.6f, 0.016f, 3.4f), mFabric, false);
            Kit.Box("Bench Seat", room, new Vector3(2.6f, 0.45f, -1.7f), new Vector3(0.5f, 0.08f, 1.6f), mCrate);
            Kit.Box("Bench Base", room, new Vector3(2.6f, 0.2f, -1.7f), new Vector3(0.4f, 0.4f, 1.4f), mTrim);

            var module = NewModule(room, "orientation", spec);
            Objective(module, "look", TrainingObjective.Kind.Turn, o => o.threshold = 300f);
            Objective(module, "pause", TrainingObjective.Kind.PauseMenuUsed);
            var circle = Marker(room, new Vector3(0f, 0f, 2.05f), string.Empty, mGold);
            Objective(module, "walk", TrainingObjective.Kind.ReachZone, o => o.zone = circle);
            FinishModule(module, 1, new Vector3(2.97f, 1.45f, 0.6f), W);

            s_Ambience.Add(Loop(room, "Ventilation Loop", new Vector3(0f, 3f, 0f), TrainingFacilityData.Sound("ambience_room", "SFX_Loop_Wind"), 0.05f, 12f, true));
        }

        // =====================================================================
        // Corridor
        // =====================================================================
        static void BuildCorridor()
        {
            var spec = Spec("Corridor", -1.5f, 1.5f, 3.2f, 36f, 3f, mFloor, mWall).Borrow(Side.South);
            foreach (var z in new[] { 8f, 17f, 29f })
            {
                spec.Open(Side.West, z, k_Door);
                spec.Open(Side.East, z, k_Door);
            }
            var room = Kit.Room(spec, s_Root).transform;
            Lamps(room, spec, 1, 6, k_Warm, 2.4f, 6.5f);

            // Gold centre line with a coloured branch to every door, and a numbered sign above each door.
            var guides = Kit.Group("Floor Guides", room).transform;
            Kit.Slab("Centre Line", guides, new Vector3(-0.03f, 0f, 3.4f), new Vector3(0.03f, 0.004f, 35.2f), mGold);
            DoorSign(guides, false, 8f, 2, "MOVEMENT & COMFORT");
            DoorSign(guides, true, 8f, 3, "PHYSICAL INTERACTION");
            DoorSign(guides, false, 17f, 4, "EQUIPMENT");
            DoorSign(guides, true, 17f, 6, "PARANORMAL LABORATORY");
            DoorSign(guides, true, 29f, 5, "SHOOTING RANGE");
            DoorSign(guides, false, 29f, 7, "FINAL INVESTIGATION");

            Kit.Plaque("Directory", room, new Vector3(0f, 1.6f, 35.98f), S, "FACILITY DIRECTORY",
                "1  Reception  ·  orientation\n2  Movement & Comfort\n3  Physical Interaction\n4  Equipment\n5  Shooting Range\n6  Paranormal Laboratory\n7  Final Investigation\n\nEvery room is open. The order is only a suggestion.",
                2.2f, 1.7f, mBoard, k_Gold, k_Ivory);
            s_Ambience.Add(Loop(room, "Corridor Hum", new Vector3(0f, 2.8f, 20f), TrainingFacilityData.Sound("ambience_hum", "SFX_Loop_Machine"), 0.035f, 16f, true));
        }

        static void DoorSign(Transform parent, bool east, float z, int number, string title)
        {
            var side = east ? 1f : -1f;
            var accent = mAccent[number - 1];
            Kit.Slab($"Branch {number}", parent, new Vector3(east ? 0.03f : -1.5f, 0f, z - 0.03f), new Vector3(east ? 1.5f : -0.03f, 0.004f, z + 0.03f), accent);
            var position = new Vector3(side * 1.485f, 2.62f, z);
            var facing = east ? W : E;
            Kit.Box($"Sign Board {number}", parent, position + new Vector3(side * 0.005f, 0f, 0f), new Vector3(0.03f, 0.42f, 1.9f), mBoard, false);
            Kit.Box($"Sign Stripe {number}", parent, position + new Vector3(side * 0.003f, -0.19f, 0f), new Vector3(0.035f, 0.04f, 1.9f), accent, false);
            Kit.Text($"Sign Text {number}", parent, position - new Vector3(side * 0.02f, -0.02f, 0f), facing, $"{number}   {title}", 0.1f, k_Ivory, true, 1.8f);
        }

        // =====================================================================
        // Movement and comfort room
        // =====================================================================
        static void BuildMovementRoom()
        {
            var spec = Spec("Movement Room", -9.7f, -1.7f, 4f, 12f, 3.2f, mFloor, mWall).Borrow(Side.East);
            var room = Kit.Room(spec, s_Root).transform;
            Lamps(room, spec, 2, 2, k_Cool, 2.8f, 7.5f);
            var accent = mAccent[1];

            var course = Kit.Group("Course", room).transform;
            // Pillars to go around.
            foreach (var p in new[] { new Vector2(-5.6f, 7.2f), new Vector2(-6.6f, 9.1f), new Vector2(-5.2f, 10.2f), new Vector2(-7.6f, 7.9f) })
            {
                Kit.Box("Pillar", course, new Vector3(p.x, 1.1f, p.y), new Vector3(0.5f, 2.2f, 0.5f), mDarkWall);
                Kit.Box("Pillar Band", course, new Vector3(p.x, 1.2f, p.y), new Vector3(0.52f, 0.08f, 0.52f), accent, false);
            }
            // Raised platform with a ramp: reachable by teleport and by walking.
            Kit.Box("Platform", course, new Vector3(-8.5f, 0.15f, 5.2f), new Vector3(2.2f, 0.3f, 2.2f), mDarkWall);
            var platformTop = Kit.Box("Platform Top", course, new Vector3(-8.5f, 0.305f, 5.2f), new Vector3(2.2f, 0.01f, 2.2f), mRangeFloor);
            Kit.MakeTeleportArea(platformTop);
            var ramp = Kit.Box("Ramp", course, new Vector3(-6.4f, 0.128f, 5.2f), new Vector3(2.03f, 0.06f, 1.2f), mRangeFloor);
            ramp.transform.rotation = Quaternion.Euler(0f, 0f, 8.5f);
            Kit.MakeTeleportArea(ramp);

            var zoneA = Marker(course, new Vector3(-3.9f, 0f, 8f), "A", accent, 0.55f, W);
            var zoneB = Marker(course, new Vector3(-8.7f, 0f, 10.9f), "B", accent, 0.55f, W);
            var zoneC = Marker(course, new Vector3(-8.5f, 0.31f, 5.2f), "C", accent, 0.55f, W);

            // Comfort terminal (north wall) under a blue stripe.
            var comfort = Kit.Screen("Comfort Terminal", room, new Vector3(-5.2f, 1.45f, 11.97f), S, 1.15f, 1.15f * 1020f / 1300f, mHousing);
            Kit.Set(comfort.gameObject.AddComponent<ComfortTerminalUI>(), "worldWidth", 1.15f);
            Kit.Box("Comfort Stripe", room, new Vector3(-5.2f, 2.08f, 11.985f), new Vector3(1.5f, 0.07f, 0.03f), accent, false);

            Kit.Plaque("Play Style Note", room, new Vector3(-8.2f, 1.6f, 11.98f), S, "SEATED OR STANDING",
                "Every exercise works seated or standing, with teleport or with smooth movement.\n\nIf you ever feel unwell: stop, close your eyes for a moment and take the headset off. Short sessions are fine.",
                1.5f, 1.1f, mBoard, k_Gold, k_Ivory);

            var module = NewModule(room, "movement", spec);
            Objective(module, "marker-a", TrainingObjective.Kind.ReachZone, o => o.zone = zoneA);
            // Only stick turning counts here ("look" in the reception already covers looking round with head or body).
            Objective(module, "turn", TrainingObjective.Kind.Turn, o => { o.threshold = 330f; o.turnSource = TrainingObjective.TurnSource.Rig; });
            Objective(module, "comfort", TrainingObjective.Kind.ComfortChanged, o => o.highlightTargets = new[] { comfort });
            Objective(module, "marker-b", TrainingObjective.Kind.ReachZone, o => o.zone = zoneB);
            Objective(module, "marker-c", TrainingObjective.Kind.ReachZone, o => o.zone = zoneC);
            FinishModule(module, 2, new Vector3(-1.73f, 1.45f, 10.4f), W);
        }

        // =====================================================================
        // Physical interaction room (Leo's existing test stations live here)
        // =====================================================================
        static void BuildInteractionRoom(Scene scene)
        {
            var spec = Spec("Interaction Room", 1.7f, 15.7f, 3.4f, 12f, 3.2f, mWood, mWall).Borrow(Side.West);
            var room = Kit.Room(spec, s_Root).transform;
            Lamps(room, spec, 3, 2, k_Warm, 2.8f, 7.5f);

            var physics = FindRoot(scene, "Physics Test Stations");
            var interaction = FindRoot(scene, "Interaction Test Stations");
            var loose = FindRoot(scene, "Grabbable Test Object");

            var grabbables = new List<XRGrabInteractable>();
            if (loose != null)
                grabbables.AddRange(loose.GetComponentsInChildren<XRGrabInteractable>(true));
            if (physics != null)
                grabbables.AddRange(physics.GetComponentsInChildren<XRGrabInteractable>(true));

            Transform doorPart = null, drawerPart = null;
            Light lamp = null;
            if (interaction != null)
            {
                var cupboard = Kit.FindDeep(interaction.transform, "Cupboard Station");
                var hinge = cupboard != null ? cupboard.GetComponentInChildren<XRHingedHandle>(true) : null;
                if (hinge != null)
                    doorPart = new SerializedObject(hinge).FindProperty("hinge").objectReferenceValue as Transform;
                var drawer = Kit.FindDeep(interaction.transform, "Drawer Station");
                var slider = drawer != null ? drawer.GetComponentInChildren<XRSlider>(true) : null;
                if (slider != null)
                    drawerPart = slider.handle;
                var lampStation = Kit.FindDeep(interaction.transform, "Lamp Station");
                var toggle = lampStation != null ? lampStation.GetComponentInChildren<ToggleLight>(true) : null;
                if (toggle != null)
                    lamp = toggle.GetComponent<Light>();
            }

            var resetCalls = new List<UnityEngine.Events.UnityAction>();
            if (s_PhysicsReset != null)
                resetCalls.Add(s_PhysicsReset.ResetAll);
            var looseReset = loose != null ? loose.GetComponent<TrainingObjectReset>() : null;
            if (looseReset != null)
                resetCalls.Add(looseReset.ResetToStart);
            ActionPanel(room, "Room Reset Terminal", new Vector3(1.73f, 1.4f, 5.4f), E, "INTERACTION ROOM", "Reset the room",
                "Puts every block, ball and prop back where it started. Nothing is ever duplicated.", "<b>Grip</b>  pick up and hold\n<b>Release grip</b>  drop or throw", 0.95f, new Vector2(1100f, 860f),
                new PanelAction("RESET ALL OBJECTS", MenuIcon.Restart, false, resetCalls.ToArray()));

            Kit.Plaque("Stations Note", room, new Vector3(8.7f, 2.45f, 11.98f), S, "HANDS-ON STATIONS", null, 3.2f, 0.34f, mBoard, k_Gold, k_Ivory);
            Kit.Plaque("Physics Note", room, new Vector3(8.7f, 2.45f, 3.42f), N, "PHYSICS PLAYGROUND", null, 3.2f, 0.34f, mBoard, k_Gold, k_Ivory);

            var module = NewModule(room, "interaction", spec);
            Objective(module, "grab", TrainingObjective.Kind.Grab, o => { o.grabbables = grabbables.ToArray(); if (loose != null) o.highlightTargets = new[] { loose.transform }; });
            Objective(module, "swap", TrainingObjective.Kind.HandSwap, o => { o.grabbables = grabbables.ToArray(); if (loose != null) o.highlightTargets = new[] { loose.transform }; });
            Objective(module, "door", TrainingObjective.Kind.RotatePart, o => { o.movingPart = doorPart; o.threshold = 35f; if (doorPart != null) o.highlightTargets = new[] { doorPart }; });
            Objective(module, "drawer", TrainingObjective.Kind.SlidePart, o => { o.movingPart = drawerPart; o.threshold = 0.1f; if (drawerPart != null) o.highlightTargets = new[] { drawerPart }; });
            Objective(module, "lamp", TrainingObjective.Kind.LightToggled, o => { o.lamp = lamp; if (lamp != null) o.highlightTargets = new[] { lamp.transform }; });
            FinishModule(module, 3, new Vector3(1.73f, 1.45f, 10.3f), E);
            if (resetCalls.Count > 0)
            {
                foreach (var call in resetCalls)
                    UnityEditor.Events.UnityEventTools.AddVoidPersistentListener(module.onReset, call);
            }
        }

        // =====================================================================
        // Equipment room
        // =====================================================================
        static void BuildEquipmentRoom()
        {
            var spec = Spec("Equipment Room", -7.7f, -1.7f, 13f, 21f, 3.2f, mFloor, mDarkWall).Borrow(Side.East);
            var room = Kit.Room(spec, s_Root).transform;
            Lamps(room, spec, 2, 2, k_Warm, 2.8f, 7f);
            var accent = mAccent[3];

            // Flashlight station (north wall).
            var flashlightStation = Kit.Group("Flashlight Station", room, new Vector3(-3.5f, 0f, 20.6f));
            s_FlashlightStation = flashlightStation.AddComponent<TrainingEquipmentStation>();
            s_FlashlightStation.equipmentName = "Flashlight";
            s_FlashlightStation.item = s_FlashlightGrab;
            s_FlashlightStation.homeSlot = s_FlashlightSlot;
            Kit.Box("Shelf", flashlightStation.transform, new Vector3(-3.5f, 0.85f, 20.72f), new Vector3(1.3f, 0.05f, 0.5f), mTrim);
            Kit.Box("Shelf Edge", flashlightStation.transform, new Vector3(-3.5f, 0.85f, 20.46f), new Vector3(1.3f, 0.055f, 0.02f), accent, false);
            ActionPanel(flashlightStation.transform, "Flashlight Terminal", new Vector3(-3.5f, 1.55f, 20.97f), S, "STATION A", "Flashlight",
                "Lives on your left hip. The white beam exposes, weakens and slows a ghost. Ultraviolet does not capture.",
                "<b>Grip</b>  take from the belt\n<b>Trigger</b>  beam on / off\n<b>A / X</b>  ultraviolet, while held\n<b>Release</b>  returns to the belt", 0.95f, new Vector2(1100f, 1020f),
                new PanelAction("RECALL FLASHLIGHT", MenuIcon.Flashlight, false, s_FlashlightStation.Recall));

            // Holy Pistol station (west wall) with a steel plate to fire at (south wall).
            var pistolStation = Kit.Group("Holy Pistol Station", room, new Vector3(-7.3f, 0f, 18.6f));
            s_PistolStation = pistolStation.AddComponent<TrainingEquipmentStation>();
            s_PistolStation.equipmentName = "Holy Pistol";
            s_PistolStation.item = s_PistolGrab;
            s_PistolStation.homeSlot = s_PistolSlot;
            ActionPanel(pistolStation.transform, "Holy Pistol Terminal", new Vector3(-7.67f, 1.55f, 18.6f), E, "STATION B", "Holy Pistol",
                "Lives on your right hip. One shot banishes a ghost you can see. A cloaked ghost lets the shot pass through: expose her with the flashlight first. Two rounds per magazine, and the slide must be racked before every shot.",
                "<b>Grip</b>  draw\n<b>Trigger</b>  fire\n<b>Free hand trigger on the slide</b>  rack\n<b>B / Y</b>  drop the magazine", 0.95f, new Vector2(1100f, 1080f),
                new PanelAction("RECALL HOLY PISTOL", MenuIcon.Belt, false, s_PistolStation.Recall));
            var plate = Kit.Group("Steel Plate", room, new Vector3(-4.7f, 1.5f, 13.06f));
            Kit.Box("Plate", plate.transform, new Vector3(-4.7f, 1.5f, 13.06f), new Vector3(0.7f, 0.7f, 0.05f), mSteel);
            Kit.Box("Plate Mark", plate.transform, new Vector3(-4.7f, 1.5f, 13.09f), new Vector3(0.18f, 0.18f, 0.012f), accent, false);
            Kit.Box("Backstop", plate.transform, new Vector3(-4.7f, 1.5f, 13.02f), new Vector3(2.4f, 2.2f, 0.03f), mTrim);
            Kit.Text("Plate Label", plate.transform, new Vector3(-4.7f, 2.72f, 13.04f), N, "FIRE AT THE PLATE", 0.09f, k_Gold, true, 2.4f);
            var fireLine = Kit.Group("Fire Line", room);
            Kit.Slab("Line", fireLine.transform, new Vector3(-6.2f, 0f, 17.47f), new Vector3(-3.2f, 0.004f, 17.53f), accent);

            // Magazine tray (north-west corner).
            var magazineStation = Kit.Group("Magazine Station", room, new Vector3(-6.4f, 0f, 20.3f));
            s_MagazineStation = magazineStation.AddComponent<TrainingEquipmentStation>();
            s_MagazineStation.equipmentName = "Magazines";
            s_MagazineStation.pickupPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/HouseOfGhosts/Khamid/Prefabs/HolyBulletPickup.prefab");
            s_MagazineStation.capacity = 2;
            Kit.Box("Table Top", magazineStation.transform, new Vector3(-6.4f, 0.88f, 20.35f), new Vector3(1.4f, 0.06f, 0.9f), mTrim);
            Kit.Box("Table Body", magazineStation.transform, new Vector3(-6.4f, 0.425f, 20.35f), new Vector3(1.2f, 0.85f, 0.7f), mCrate);
            Kit.Box("Tray", magazineStation.transform, new Vector3(-6.4f, 0.915f, 20.3f), new Vector3(0.7f, 0.012f, 0.35f), accent, false);
            var points = new List<Transform>();
            foreach (var x in new[] { -6.58f, -6.22f })
                points.Add(Kit.Group("Magazine Spawn", magazineStation.transform, new Vector3(x, 0.97f, 20.3f)).transform);
            s_MagazineStation.spawnPoints = points.ToArray();
            if (s_MagazineStation.pickupPrefab == null)
                Debug.LogWarning("[TrainingFacility] HolyBulletPickup prefab not found: the magazine tray stays empty.");
            ActionPanel(magazineStation.transform, "Magazine Terminal", new Vector3(-6.4f, 1.62f, 20.97f), S, "STATION C", "Magazines",
                "A magazine holds two rounds. You can only take one when the pistol is empty, exactly like in the house.",
                "<b>B / Y</b>  drop the empty magazine\n<b>Free hand grip</b>  take a magazine\n<b>Push into the grip</b>  insert\n<b>Rack the slide</b>  ready", 0.95f, new Vector2(1100f, 1020f),
                new PanelAction("REFILL THE TRAY", MenuIcon.Restart, false, s_MagazineStation.Recall));

            Kit.Plaque("Safety Note", room, new Vector3(-7.68f, 1.6f, 15.2f), E, "TRAINING EQUIPMENT",
                "These are the real tools, in a safe room. Nothing you use here is taken out of your inventory, and nothing from here follows you into a house.",
                1.6f, 0.9f, mBoard, k_Gold, k_Ivory);

            var module = NewModule(room, "equipment", spec);
            Objective(module, "draw-light", TrainingObjective.Kind.Unholster, o => o.beltSlot = s_FlashlightSlot);
            Objective(module, "light-on", TrainingObjective.Kind.FlashlightOn, o => o.flashlight = s_Flashlight);
            Objective(module, "uv", TrainingObjective.Kind.FlashlightUv, o => o.flashlight = s_Flashlight);
            Objective(module, "holster-light", TrainingObjective.Kind.Holster, o => o.beltSlot = s_FlashlightSlot);
            Objective(module, "draw-pistol", TrainingObjective.Kind.Unholster, o => o.beltSlot = s_PistolSlot);
            Objective(module, "fire", TrainingObjective.Kind.PistolShot, o => o.highlightTargets = new[] { plate.transform });
            Objective(module, "rack", TrainingObjective.Kind.PistolSlideRacked);
            Objective(module, "reload", TrainingObjective.Kind.PistolMagazineInserted, o => o.highlightTargets = new[] { points[0] });
            Objective(module, "recall", TrainingObjective.Kind.EquipmentRecalled);
            FinishModule(module, 4, new Vector3(-1.73f, 1.45f, 19.3f), W);
        }

        // =====================================================================
        // Paranormal laboratory
        // =====================================================================
        static void BuildLaboratory()
        {
            var spec = Spec("Paranormal Laboratory", 1.7f, 9.7f, 13f, 21f, 3.4f, mRangeFloor, mDarkWall).Borrow(Side.West);
            var room = Kit.Room(spec, s_Root).transform;
            var accent = mAccent[5];
            // A dim baked base so the room is never black, and two real-time lamps the terminal can dim.
            Lamps(room, spec, 1, 1, k_Cool, 1.1f, 9f);
            var live = Kit.Group("Adjustable Lamps", room).transform;
            var lights = new List<Light>
            {
                Kit.Lamp(live, new Vector3(3.6f, 3.32f, 17f), k_Cool, 2.4f, 8f, mFixture, true),
                Kit.Lamp(live, new Vector3(7.5f, 3.32f, 17f), new Color(0.8f, 0.78f, 1f), 2.4f, 8f, mFixture, true),
            };

            // Containment area: floor outline and four field emitters.
            var containment = new TrainingZone { center = new Vector3(7.5f, 1.2f, 17f), size = new Vector3(3.6f, 2.4f, 6.6f) };
            var field = Kit.Group("Containment Area", room).transform;
            float cx0 = 5.7f, cx1 = 9.3f, cz0 = 13.7f, cz1 = 20.3f;
            Kit.Slab("Outline W", field, new Vector3(cx0 - 0.04f, 0f, cz0), new Vector3(cx0 + 0.04f, 0.005f, cz1), accent);
            Kit.Slab("Outline E", field, new Vector3(cx1 - 0.04f, 0f, cz0), new Vector3(cx1 + 0.04f, 0.005f, cz1), accent);
            Kit.Slab("Outline S", field, new Vector3(cx0, 0f, cz0 - 0.04f), new Vector3(cx1, 0.005f, cz0 + 0.04f), accent);
            Kit.Slab("Outline N", field, new Vector3(cx0, 0f, cz1 - 0.04f), new Vector3(cx1, 0.005f, cz1 + 0.04f), accent);
            foreach (var corner in new[] { new Vector2(cx0, cz0), new Vector2(cx0, cz1), new Vector2(cx1, cz0), new Vector2(cx1, cz1) })
            {
                Kit.Box("Emitter", field, new Vector3(corner.x, 1.1f, corner.y), new Vector3(0.16f, 2.2f, 0.16f), mTrim);
                Kit.Box("Emitter Cap", field, new Vector3(corner.x, 2.25f, corner.y), new Vector3(0.2f, 0.1f, 0.2f), accent, false);
            }
            Kit.Text("Containment Label", field, new Vector3(5.75f, 0.012f, 17f), Vector3.up, "CONTAINMENT AREA", 0.12f, k_AccentColors[5], true, 5f).transform.rotation = Quaternion.Euler(90f, 90f, 0f);

            var home = Kit.Group("Ghost Home", room, new Vector3(7.5f, 0.9f, 17f)).transform;
            var ghost = Ghost(room, "Training Ghost (Laboratory)", home.position, containment, out var motor);
            var hum = Loop(room, "Containment Hum", home.position, TrainingFacilityData.Sound("containment_hum", "SFX_Loop_Buzz_1"), 0.12f, 9f, false);

            var labObject = Kit.Group("Ghost Lab Controller", room, spec.Center);
            s_Lab = labObject.AddComponent<GhostLabController>();
            s_Lab.ghost = ghost;
            s_Lab.motor = motor;
            s_Lab.ghostHome = home;
            s_Lab.containment = containment;
            s_Lab.roomZone = spec.Zone;
            s_Lab.roomLights = lights.ToArray();
            s_Lab.containmentHum = hum;
            var stations = new List<TrainingEquipmentStation>();
            if (s_FlashlightStation != null) stations.Add(s_FlashlightStation);
            if (s_PistolStation != null) stations.Add(s_PistolStation);
            s_Lab.stations = stations.ToArray();

            var terminal = Kit.Screen("Ghost Lab Terminal", room, new Vector3(3.5f, 1.5f, 20.97f), S, 1.3f, 1.3f * 1560f / 1700f, mHousing);
            var terminalUi = terminal.gameObject.AddComponent<GhostLabTerminalUI>();
            Kit.Set(terminalUi, "lab", s_Lab);
            Kit.Set(terminalUi, "worldWidth", 1.3f);

            Kit.Plaque("Capture Note", room, new Vector3(1.73f, 1.6f, 14.9f), E, "HOW A CAPTURE WORKS",
                "1  Find her. She can fade out of sight, and a hidden ghost cannot be hit.\n2  Hold the white beam on her: she changes colour and slows down.\n3  One Holy Pistol shot banishes a ghost you can see. A cloaked ghost must be exposed by the beam first.\n\nLight alone also captures, but needs about 15 seconds of beam. Ultraviolet does not capture.\n\nThis ghost is a training target. She cannot hurt you.",
                1.7f, 1.5f, mBoard, k_Gold, k_Ivory);

            var module = NewModule(room, "laboratory", spec);
            Objective(module, "detect", TrainingObjective.Kind.LabScenarioCompleted, o => { o.lab = s_Lab; o.highlightTargets = new[] { terminal }; });
            Objective(module, "light", TrainingObjective.Kind.GhostIlluminated, o => { o.ghosts = new[] { ghost }; o.threshold = 3f; });
            Objective(module, "capture", TrainingObjective.Kind.GhostCaptured, o => o.ghosts = new[] { ghost });
            FinishModule(module, 6, new Vector3(3.5f, 1.45f, 13.03f), N);
            UnityEditor.Events.UnityEventTools.AddVoidPersistentListener(module.onReset, s_Lab.EmergencyReset);
        }
    }
}
