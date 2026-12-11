using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace HouseOfGhosts.Training.EditorTools
{
    public static partial class TrainingFacilityBuilder
    {
        // =====================================================================
        // Shooting range
        // =====================================================================
        static readonly List<TrainingTarget> s_Targets = new List<TrainingTarget>();

        static void BuildRange()
        {
            s_Targets.Clear();
            var spec = Spec("Shooting Range", 1.7f, 26.7f, 23f, 35f, 4.2f, mRangeFloor, mDarkWall).Borrow(Side.West);
            // Only the area behind the firing line can be teleported to.
            spec.teleportFilter = centre => centre.x < 8f;
            var room = Kit.Room(spec, s_Root).transform;
            Lamps(room, spec, 4, 2, k_Cool, 5.5f, 11f);
            var accent = mAccent[4];

            // Firing line: a counter across the lane with two dividers.
            var line = Kit.Group("Firing Line", room).transform;
            Kit.Box("Counter Top", line, new Vector3(7.35f, 0.98f, 29f), new Vector3(0.5f, 0.05f, 11.2f), mTrim);
            Kit.Box("Counter Body", line, new Vector3(7.4f, 0.48f, 29f), new Vector3(0.3f, 0.96f, 11.2f), mCrate);
            Kit.Box("Counter Inlay", line, new Vector3(7.09f, 0.98f, 29f), new Vector3(0.03f, 0.055f, 11.2f), mGold, false);
            Kit.Slab("Line Stripe", line, new Vector3(6.72f, 0f, 23.4f), new Vector3(6.8f, 0.004f, 34.6f), mGold);
            foreach (var z in new[] { 27f, 31f })
                Kit.Box("Divider", line, new Vector3(6.9f, 1.05f, z), new Vector3(1.3f, 2.1f, 0.05f), mDarkWall);
            Kit.Text("Line Label", line, new Vector3(6.3f, 0.012f, 29f), Vector3.up, "FIRING LINE  ·  STAY BEHIND THE COUNTER", 0.1f, k_Gold, true, 9f).transform.rotation = Quaternion.Euler(90f, 90f, 0f);

            // Range space: local +Z points down the lane (world +X), local +X is world -Z.
            var lane = Kit.Group("Lane", room, new Vector3(7.6f, 0f, 29f)).transform;
            lane.rotation = Quaternion.Euler(0f, 90f, 0f);

            // Distance marks on the floor.
            foreach (var metres in new[] { 5, 10, 15 })
            {
                var mark = Kit.Text($"Distance {metres}", lane, Vector3.zero, Vector3.up, $"{metres} m", 0.2f, k_Muted, true, 2f);
                mark.transform.localPosition = new Vector3(5.2f, 0.012f, metres);
                mark.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                var stripe = Kit.LocalBox($"Distance Stripe {metres}", lane, new Vector3(0f, 0.002f, metres), new Vector3(11f, 0.004f, 0.04f), mTrim, false);
                Kit.MakeStatic(stripe, false);
            }

            // --- Stationary ring targets on a rack that slides to three distances.
            var rack = Kit.Group("Stationary Rack", lane).transform;
            rack.localPosition = new Vector3(0f, 0f, 5f);
            rack.localRotation = Quaternion.identity;
            Kit.LocalBox("Rack Beam", rack, new Vector3(0f, 0.05f, 0.06f), new Vector3(9.2f, 0.1f, 0.12f), mTrim, false);
            float[] rackX = { -4f, -2f, 0f, 2f, 4f };
            for (var index = 0; index < rackX.Length; index++)
            {
                var small = index == 1 || index == 3;
                RingTarget(rack, $"ring-{index + 1}", new Vector3(rackX[index], 0f, 0f), small ? 1.65f : 1.45f, small ? 0.2f : 0.3f, TrainingTargetKind.Stationary, small ? 150 : 100, 0.12f);
            }

            // --- Moving targets on carriages.
            Mover(lane, "mover-1", new Vector3(0f, 0f, 9f), TargetMover.Path.Horizontal, new Vector2(3.6f, 0f), 1.2f, 0f, 1.45f, 0.3f, 120);
            Mover(lane, "mover-2", new Vector3(0f, 0f, 12.5f), TargetMover.Path.Horizontal, new Vector2(4.2f, 0f), 1.9f, 0.5f, 1.55f, 0.28f, 150);
            Mover(lane, "mover-3", new Vector3(-3.4f, 0f, 10.8f), TargetMover.Path.Vertical, new Vector2(0f, 0.55f), 0.9f, 0.2f, 1.6f, 0.26f, 150);
            Mover(lane, "mover-4", new Vector3(3.4f, 0f, 14f), TargetMover.Path.Circle, new Vector2(0.9f, 0.5f), 1.1f, 0.1f, 1.7f, 0.26f, 180);
            Kit.MakeStatic(Kit.LocalBox("Rail 1", lane, new Vector3(0f, 0.03f, 9f), new Vector3(8.4f, 0.06f, 0.1f), mSteel, false), false);
            Kit.MakeStatic(Kit.LocalBox("Rail 2", lane, new Vector3(0f, 0.03f, 12.5f), new Vector3(9.6f, 0.06f, 0.1f), mSteel, false), false);

            // --- Reactive pop-up targets behind low cover.
            var popups = new[]
            {
                new Vector3(-4.6f, 0f, 6.4f), new Vector3(-1.6f, 0f, 7.6f), new Vector3(2.2f, 0f, 6.8f),
                new Vector3(4.7f, 0f, 10.2f), new Vector3(-2.6f, 0f, 14.6f), new Vector3(1.2f, 0f, 16f),
            };
            for (var index = 0; index < popups.Length; index++)
            {
                var cover = Kit.LocalBox($"Cover {index + 1}", lane, popups[index] + new Vector3(0f, 0.3f, -0.22f), new Vector3(0.9f, 0.6f, 0.25f), mCrate);
                Kit.MakeStatic(cover, false);
                RingTarget(lane, $"popup-{index + 1}", popups[index], 1.15f + 0.12f * (index % 3), 0.27f, TrainingTargetKind.Reactive, 130, 0.35f);
            }

            // --- Spectral targets: cloaked until the flashlight's normal beam lights them.
            Hologram(lane, "spectre-1", new Vector3(-4.2f, 0f, 11.4f), false, 0f);
            Hologram(lane, "spectre-2", new Vector3(0.4f, 0f, 16.8f), true, 0.0f);
            Hologram(lane, "spectre-3", new Vector3(4.4f, 0f, 7.6f), false, 0.5f);
            Hologram(lane, "spectre-4", new Vector3(-3.6f, 0f, 16.4f), true, 0.5f);

            // --- Small breakable jars on a shelf: optional precision shots in free practice.
            var shelf = Kit.LocalBox("Jar Shelf", lane, new Vector3(-5.2f, 1.2f, 4.2f), new Vector3(0.9f, 0.04f, 0.22f), mTrim);
            Kit.MakeStatic(shelf, false);
            Kit.MakeStatic(Kit.LocalBox("Jar Shelf Post", lane, new Vector3(-5.2f, 0.6f, 4.26f), new Vector3(0.08f, 1.2f, 0.08f), mTrim), false);
            for (var index = 0; index < 3; index++)
                Jar(lane, $"jar-{index + 1}", new Vector3(-5.5f + index * 0.3f, 1.22f, 4.2f));

            // Backstop.
            Kit.Box("Backstop", room, new Vector3(26.55f, 2.1f, 29f), new Vector3(0.2f, 4.2f, 11.6f), mTrim);

            // --- Systems.
            var effectsObject = Kit.Group("Range Effects", room, lane.position);
            var effects = effectsObject.AddComponent<RangeEffects>();
            var sparks = Kit.Group("Sparks", effectsObject.transform, lane.position).AddComponent<ParticleSystem>();
            ConfigureSparks(sparks);
            var texts = new List<TextMeshPro>();
            for (var index = 0; index < 8; index++)
            {
                var text = Kit.Text($"Score Text {index}", effectsObject.transform, lane.position, Vector3.back, "+100", 0.11f, k_Ivory, true, 2f);
                text.fontStyle = FontStyles.Bold;
                texts.Add(text);
            }
            Kit.Set(effects, "sparks", sparks);
            Kit.SetArray(effects, "scoreTexts", texts);

            s_Relay.assistZone = spec.Zone;

            var controllerObject = Kit.Group("Range Controller", room, spec.Center);
            s_Range = controllerObject.AddComponent<RangeController>();
            s_Range.challenges = TrainingFacilityData.Challenges().ToArray();
            s_Range.targets = s_Targets.ToArray();
            s_Range.relay = s_Relay;
            s_Range.effects = effects;
            s_Range.soundOrigin = Kit.Group("Sound Origin", controllerObject.transform, new Vector3(9f, 2f, 29f)).transform;
            s_Range.stationaryRack = rack;
            s_Range.rackDistances = new[] { 0f, 4f, 8f };
            s_Range.rackDistanceNames = new[] { "5 M", "9 M", "13 M" };
            s_Range.rangeZone = spec.Zone;

            // Terminal (south wall, behind the line) and scoreboard (hung over the lane).
            var terminal = Kit.Screen("Range Terminal", room, new Vector3(4.7f, 1.5f, 23.03f), N, 1.35f, 1.35f * 1640f / 1700f, mHousing);
            var terminalUi = terminal.gameObject.AddComponent<RangeTerminalUI>();
            Kit.Set(terminalUi, "range", s_Range);
            Kit.Set(terminalUi, "worldWidth", 1.35f);

            var board = Kit.Screen("Range Scoreboard", room, new Vector3(12.2f, 3.3f, 29f), W, 2.6f, 2.6f * 1040f / 2000f, mHousing);
            var boardUi = board.gameObject.AddComponent<RangeScoreboardUI>();
            Kit.Set(boardUi, "range", s_Range);
            Kit.Set(boardUi, "worldWidth", 2.6f);
            foreach (var z in new[] { 28f, 30f })
                Kit.Box("Scoreboard Rod", room, new Vector3(12.25f, 4.1f, z), new Vector3(0.04f, 0.25f, 0.04f), mTrim, false);

            Kit.Plaque("Range Rules", room, new Vector3(1.73f, 1.6f, 25.4f), E, "RANGE RULES",
                "Stay behind the counter.\nThe Holy Pistol fires one round per slide rack: fire, rack, fire.\nUNLIMITED AMMO keeps the magazine full but the rhythm stays real.\nRAPID-FIRE ASSIST removes the rhythm for practice; its scores are kept apart.\nLeave the range and a running challenge stops by itself.",
                1.9f, 1.3f, mBoard, k_Gold, k_Ivory);

            var module = NewModule(room, "range", spec);
            Objective(module, "line", TrainingObjective.Kind.ReachZone, o => o.zone = new TrainingZone { center = new Vector3(5.9f, 1.2f, 29f), size = new Vector3(2.2f, 3f, 11f) });
            Objective(module, "hits", TrainingObjective.Kind.TargetHit, o => o.count = 3);
            Objective(module, "challenge", TrainingObjective.Kind.RangeChallengeFinished, o => { o.range = s_Range; o.highlightTargets = new[] { terminal }; });
            FinishModule(module, 5, new Vector3(4.7f, 1.45f, 34.97f), S);
            UnityEditor.Events.UnityEventTools.AddVoidPersistentListener(module.onReset, s_Range.ResetRange);
        }

        static void ConfigureSparks(ParticleSystem sparks)
        {
            var main = sparks.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 1f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.18f, 0.4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 3.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.012f, 0.03f);
            main.startColor = new Color(1f, 0.85f, 0.5f);
            main.gravityModifier = 0.9f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 64;
            var emission = sparks.emission;
            emission.enabled = false;
            var shape = sparks.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 38f;
            shape.radius = 0.01f;
            var renderer = sparks.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = mSparks;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        /// <summary>Ring target on a stem that folds backwards when it is down. Faces local -Z (the shooter).</summary>
        static TrainingTarget RingTarget(Transform parent, string id, Vector3 localBase, float faceHeight, float radius, TrainingTargetKind kind, int points, float pivotHeight)
        {
            var targetObject = Kit.Group("Target " + id, parent);
            targetObject.transform.localPosition = localBase;
            targetObject.transform.localRotation = Quaternion.identity;
            var pivot = Kit.Group("Pivot", targetObject.transform).transform;
            pivot.localPosition = new Vector3(0f, pivotHeight, 0f);
            pivot.localRotation = Quaternion.identity;
            var rise = faceHeight - pivotHeight;

            Kit.LocalBox("Stem", pivot, new Vector3(0f, rise * 0.5f, 0.03f), new Vector3(0.05f, rise, 0.03f), mTargetDark, false);
            var face = Kit.Cylinder("Face", pivot, new Vector3(0f, rise, 0f), radius, 0.03f, mTargetFace);
            face.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var collider = face.AddComponent<MeshCollider>();
            collider.sharedMesh = face.GetComponent<MeshFilter>().sharedMesh;
            collider.convex = true;
            var ring = Kit.Cylinder("Ring", pivot, new Vector3(0f, rise, -0.017f), radius * 0.6f, 0.004f, mTargetDark);
            ring.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var bull = Kit.Cylinder("Bull", pivot, new Vector3(0f, rise, -0.021f), radius * 0.25f, 0.004f, mTargetBull);
            bull.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var centre = Kit.Group("Face Centre", pivot).transform;
            centre.localPosition = new Vector3(0f, rise, -0.016f);

            var target = targetObject.AddComponent<TrainingTarget>();
            target.targetId = id;
            target.kind = kind;
            target.basePoints = points;
            target.ringRadius = radius;
            target.faceCenter = centre;
            target.hitCollider = collider;
            target.flipPivot = pivot;
            target.glowRenderers = new[] { face.GetComponent<Renderer>() };
            s_Targets.Add(target);
            return target;
        }

        static void Mover(Transform lane, string id, Vector3 localPosition, TargetMover.Path path, Vector2 extent, float speed, float phase, float faceHeight, float radius, int points)
        {
            var carriage = Kit.Group("Carriage " + id, lane);
            carriage.transform.localPosition = localPosition;
            carriage.transform.localRotation = Quaternion.identity;
            var mover = carriage.AddComponent<TargetMover>();
            mover.path = path;
            mover.extent = extent;
            mover.speed = speed;
            mover.phase = phase;
            Kit.LocalBox("Trolley", carriage.transform, new Vector3(0f, 0.09f, 0f), new Vector3(0.3f, 0.08f, 0.2f), mSteel, false);
            RingTarget(carriage.transform, id, Vector3.zero, faceHeight, radius, TrainingTargetKind.Moving, points, 0.14f);
        }

        static void Hologram(Transform lane, string id, Vector3 localPosition, bool drifting, float phase)
        {
            var parent = lane;
            if (drifting)
            {
                var carriage = Kit.Group("Carriage " + id, lane);
                carriage.transform.localPosition = localPosition;
                carriage.transform.localRotation = Quaternion.identity;
                var mover = carriage.AddComponent<TargetMover>();
                mover.path = TargetMover.Path.Drift;
                mover.extent = new Vector2(1.3f, 0.15f);
                mover.speed = 0.7f;
                mover.phase = phase;
                parent = carriage.transform;
                localPosition = Vector3.zero;
            }
            else
            {
                var projector = Kit.Cylinder("Projector " + id, lane, localPosition + new Vector3(0f, 0.03f, 0f), 0.38f, 0.06f, mTargetDark);
                Kit.MakeStatic(projector, false);
            }

            var targetObject = Kit.Group("Target " + id, parent);
            targetObject.transform.localPosition = localPosition;
            targetObject.transform.localRotation = Quaternion.identity;
            var visual = Kit.Group("Visual", targetObject.transform);
            visual.transform.localPosition = Vector3.zero;
            var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "Body";
            Object.DestroyImmediate(body.GetComponent<Collider>());
            body.transform.SetParent(visual.transform, false);
            body.transform.localPosition = new Vector3(0f, 1.0f, 0f);
            body.transform.localScale = new Vector3(0.46f, 0.62f, 0.3f);
            var head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            head.name = "Head";
            Object.DestroyImmediate(head.GetComponent<Collider>());
            head.transform.SetParent(visual.transform, false);
            head.transform.localPosition = new Vector3(0f, 1.74f, 0f);
            head.transform.localScale = new Vector3(0.3f, 0.34f, 0.3f);
            var renderers = visual.GetComponentsInChildren<Renderer>();
            foreach (var renderer in renderers)
            {
                renderer.sharedMaterial = mHologram;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
            }

            var hit = Kit.Group("Hit", targetObject.transform);
            hit.transform.localPosition = new Vector3(0f, 1.1f, 0f);
            var capsule = hit.AddComponent<CapsuleCollider>();
            capsule.height = 1.6f;
            capsule.radius = 0.24f;

            var target = targetObject.AddComponent<TrainingTarget>();
            target.targetId = id;
            target.kind = TrainingTargetKind.Paranormal;
            target.basePoints = 160;
            target.hitCollider = capsule;
            target.visualRoot = visual;
            target.hideWhenDown = true;
            target.requiresExposure = true;
            target.exposureLinger = 0.8f;
            target.flickerVisible = drifting ? 2.4f : 0f;
            target.flickerHidden = drifting ? 0.5f : 0f;
            target.idleGlow = new Color(0.1f, 0.5f, 0.48f);
            target.activeGlow = new Color(0.15f, 0.7f, 0.65f);
            target.glowRenderers = renderers;
            s_Targets.Add(target);
        }

        static void Jar(Transform lane, string id, Vector3 localPosition)
        {
            var targetObject = Kit.Group("Target " + id, lane);
            targetObject.transform.localPosition = localPosition;
            targetObject.transform.localRotation = Quaternion.identity;
            var visual = Kit.Group("Visual", targetObject.transform);
            visual.transform.localPosition = Vector3.zero;
            var jar = Kit.Cylinder("Jar", visual.transform, new Vector3(0f, 0.1f, 0f), 0.06f, 0.2f, mAccent[0]);
            Kit.Cylinder("Lid", visual.transform, new Vector3(0f, 0.21f, 0f), 0.045f, 0.03f, mTargetDark);
            var hit = Kit.Group("Hit", targetObject.transform);
            hit.transform.localPosition = new Vector3(0f, 0.11f, 0f);
            var box = hit.AddComponent<BoxCollider>();
            box.size = new Vector3(0.12f, 0.24f, 0.12f);

            var target = targetObject.AddComponent<TrainingTarget>();
            target.targetId = id;
            target.kind = TrainingTargetKind.Destructible;
            target.basePoints = 200;
            target.hitCollider = box;
            target.visualRoot = visual;
            target.hideWhenDown = true;
            target.glowRenderers = new[] { jar.GetComponent<Renderer>() };
            s_Targets.Add(target);
        }

        // =====================================================================
        // Simulated investigation
        // =====================================================================
        static void BuildSimulation()
        {
            var spec = Spec("Investigation Simulation", -13.7f, -1.7f, 23f, 35f, 3.8f, mFloor, mDarkWall).Borrow(Side.East);
            var room = Kit.Room(spec, s_Root).transform;
            // The sound stage is kept dim on purpose; the house has its own lamps.
            Lamps(room, spec, 2, 2, k_Cool, 1.5f, 9f);
            var accent = mAccent[6];

            var house = Kit.Group("Mock House", room).transform;
            const float h = 2.6f;
            float x0 = -13.2f, x1 = -6.4f, z0 = 23.8f, z1 = 34.2f, xm = -9.2f;
            // Outer walls. The front door is in the east wall, facing the briefing area.
            HouseWallZ(house, x1, z0, z1, h, mWall, 29f);
            HouseWallZ(house, x0, z0, z1, h, mWall);
            HouseWallX(house, z0, x0, x1, h, mWall);
            HouseWallX(house, z1, x0, x1, h, mWall);
            // Inner walls: hall in the middle, living room north, kitchen south, bedroom and study in the west.
            HouseWallX(house, 31f, xm, x1, h, mWall, -7.8f);
            HouseWallX(house, 27f, xm, x1, h, mWall, -7.8f);
            HouseWallZ(house, xm, z0, z1, h, mWall, 30f, 28f);
            HouseWallX(house, 29f, x0, xm, h, mWall);
            Kit.Slab("House Floor", house, new Vector3(x0, 0f, z0), new Vector3(x1, 0.012f, z1), mWood);
            Kit.Text("House Sign", house, new Vector3(x1 + 0.08f, 2.3f, 29f), E, "PRACTICE HOUSE", 0.11f, k_Gold, true, 2f);

            // Furniture: simple, static, enough to break lines of sight.
            Kit.Box("Sofa", house, new Vector3(-7.2f, 0.35f, 33.6f), new Vector3(1.8f, 0.7f, 0.8f), mFabric);
            Kit.Box("Coffee Table", house, new Vector3(-7.4f, 0.22f, 32.3f), new Vector3(0.9f, 0.44f, 0.5f), mCrate);
            Kit.Box("Kitchen Counter", house, new Vector3(-7.8f, 0.45f, 24.2f), new Vector3(2.4f, 0.9f, 0.6f), mCrate);
            Kit.Box("Kitchen Table", house, new Vector3(-8.3f, 0.38f, 25.9f), new Vector3(0.9f, 0.76f, 0.9f), mTrim);
            Kit.Box("Bed", house, new Vector3(-12.3f, 0.28f, 32.9f), new Vector3(1.5f, 0.56f, 2.1f), mFabric);
            Kit.Box("Wardrobe", house, new Vector3(-9.6f, 1f, 33.6f), new Vector3(0.6f, 2f, 1f), mCrate);
            Kit.Box("Desk", house, new Vector3(-12.7f, 0.38f, 25f), new Vector3(0.7f, 0.76f, 1.6f), mCrate);
            Kit.Box("Bookshelf", house, new Vector3(-11f, 1f, 24.1f), new Vector3(1.6f, 2f, 0.4f), mCrate);
            Kit.Box("Hall Cabinet", house, new Vector3(-8.9f, 0.45f, 30.6f), new Vector3(0.4f, 0.9f, 0.6f), mCrate);

            // House lamps are real-time so a run can switch them.
            var lamps = Kit.Group("House Lamps", house).transform;
            var warm = new Color(1f, 0.8f, 0.55f);
            var houseLights = new List<Light>
            {
                Kit.Lamp(lamps, new Vector3(-7.8f, 2.5f, 29f), warm, 1.5f, 4.5f, mFixture, true, 0.25f),
                Kit.Lamp(lamps, new Vector3(-7.8f, 2.5f, 32.6f), warm, 1.5f, 4.5f, mFixture, true, 0.25f),
                Kit.Lamp(lamps, new Vector3(-7.8f, 2.5f, 25.4f), warm, 1.5f, 4.5f, mFixture, true, 0.25f),
                Kit.Lamp(lamps, new Vector3(-11.2f, 2.5f, 31.6f), warm, 1.3f, 5f, mFixture, true, 0.25f),
                Kit.Lamp(lamps, new Vector3(-11.2f, 2.5f, 26.4f), warm, 1.3f, 5f, mFixture, true, 0.25f),
            };

            // Ghost: one spawn point per room.
            var spawnPoints = new List<Transform>();
            var spawnZones = new List<TrainingZone>();
            void Spawn(string name, float x, float z, float sx0, float sx1, float sz0, float sz1)
            {
                spawnPoints.Add(Kit.Group("Ghost Spawn " + name, house, new Vector3(x, 0.9f, z)).transform);
                spawnZones.Add(new TrainingZone { center = new Vector3((sx0 + sx1) * 0.5f, 1.3f, (sz0 + sz1) * 0.5f), size = new Vector3(sx1 - sx0, 2.6f, sz1 - sz0) });
            }
            Spawn("Living Room", -8.1f, 32.4f, xm + 0.3f, x1 - 0.3f, 31.3f, 33f);
            Spawn("Kitchen", -7.6f, 26f, xm + 0.3f, x1 - 0.3f, 24.9f, 26.7f);
            Spawn("Bedroom", -10.8f, 31.2f, x0 + 2f, xm - 0.4f, 29.4f, 33f);
            Spawn("Study", -11.2f, 26.6f, x0 + 1.4f, xm - 0.4f, 24.8f, 28.6f);

            var ghost = Ghost(house, "Training Ghost (Investigation)", spawnPoints[0].position, spawnZones[0], out var motor);
            var voice = ghost.gameObject.AddComponent<AudioSource>();
            voice.clip = TrainingFacilityData.Sound("ghost_presence", "SFX_Loop_RadioTuning");
            voice.loop = true;
            voice.playOnAwake = false;
            voice.volume = 0.4f;
            voice.spatialBlend = 1f;
            voice.rolloffMode = AudioRolloffMode.Linear;
            voice.minDistance = 0.8f;
            voice.maxDistance = 9f;
            voice.dopplerLevel = 0f;

            // Briefing area.
            var exitZone = Marker(room, new Vector3(-4.3f, 0f, 29f), "EXIT", accent, 0.7f, W);
            Kit.Slab("Path", room, new Vector3(-6.3f, 0f, 28.97f), new Vector3(-1.7f, 0.004f, 29.03f), accent);

            var controllerObject = Kit.Group("Investigation Controller", room, spec.Center);
            s_Simulation = controllerObject.AddComponent<InvestigationSimulationController>();
            s_Simulation.ghost = ghost;
            s_Simulation.motor = motor;
            s_Simulation.ghostSpawns = spawnPoints.ToArray();
            s_Simulation.spawnRooms = spawnZones.ToArray();
            s_Simulation.ghostVoice = voice;
            s_Simulation.flashlightSlot = s_FlashlightSlot;
            s_Simulation.pistolSlot = s_PistolSlot;
            s_Simulation.houseZone = new TrainingZone { center = new Vector3((x0 + x1) * 0.5f, 1.3f, (z0 + z1) * 0.5f), size = new Vector3(x1 - x0, 2.6f, z1 - z0) };
            s_Simulation.exitZone = exitZone;
            s_Simulation.houseLights = houseLights.ToArray();
            s_Simulation.eventLight = houseLights[0];
            s_Simulation.resetRoot = house.gameObject;
            s_ResetRoots.Add(house.gameObject);

            var board = Kit.Screen("Investigation Briefing", room, new Vector3(-4f, 1.5f, 23.03f), N, 1.2f, 1.2f, mHousing);
            var boardUi = board.gameObject.AddComponent<InvestigationPanelUI>();
            Kit.Set(boardUi, "simulation", s_Simulation);
            Kit.Set(boardUi, "worldWidth", 1.2f);

            var module = NewModule(room, "investigation", spec);
            Objective(module, "finish", TrainingObjective.Kind.InvestigationFinished, o => { o.investigation = s_Simulation; o.highlightTargets = new[] { board }; });
            FinishModule(module, 7, new Vector3(-4f, 1.45f, 34.97f), S);
            UnityEditor.Events.UnityEventTools.AddVoidPersistentListener(module.onReset, s_Simulation.ResetExercise);
        }

        const float k_HouseWall = 0.12f;
        const float k_HouseDoor = 1.1f;
        const float k_HouseDoorHeight = 2.1f;

        /// <summary>House wall running along X at a fixed Z, with optional doorways (world X of each centre).</summary>
        static void HouseWallX(Transform parent, float z, float x0, float x1, float height, Material material, params float[] doors)
        {
            var cursor = x0 - k_HouseWall * 0.5f;
            var end = x1 + k_HouseWall * 0.5f;
            System.Array.Sort(doors);
            foreach (var door in doors)
            {
                var a = door - k_HouseDoor * 0.5f;
                var b = door + k_HouseDoor * 0.5f;
                Kit.Slab("House Wall", parent, new Vector3(cursor, 0f, z - k_HouseWall * 0.5f), new Vector3(a, height, z + k_HouseWall * 0.5f), material);
                Kit.Slab("House Lintel", parent, new Vector3(a, k_HouseDoorHeight, z - k_HouseWall * 0.5f), new Vector3(b, height, z + k_HouseWall * 0.5f), material);
                cursor = b;
            }
            Kit.Slab("House Wall", parent, new Vector3(cursor, 0f, z - k_HouseWall * 0.5f), new Vector3(end, height, z + k_HouseWall * 0.5f), material);
        }

        /// <summary>House wall running along Z at a fixed X, with optional doorways (world Z of each centre).</summary>
        static void HouseWallZ(Transform parent, float x, float z0, float z1, float height, Material material, params float[] doors)
        {
            var cursor = z0;
            System.Array.Sort(doors);
            foreach (var door in doors)
            {
                var a = door - k_HouseDoor * 0.5f;
                var b = door + k_HouseDoor * 0.5f;
                Kit.Slab("House Wall", parent, new Vector3(x - k_HouseWall * 0.5f, 0f, cursor), new Vector3(x + k_HouseWall * 0.5f, height, a), material);
                Kit.Slab("House Lintel", parent, new Vector3(x - k_HouseWall * 0.5f, k_HouseDoorHeight, a), new Vector3(x + k_HouseWall * 0.5f, height, b), material);
                cursor = b;
            }
            Kit.Slab("House Wall", parent, new Vector3(x - k_HouseWall * 0.5f, 0f, cursor), new Vector3(x + k_HouseWall * 0.5f, height, z1), material);
        }
    }
}
