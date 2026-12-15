using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace HouseOfGhosts.Training.EditorTools
{
    /// <summary>
    /// Creates the facility's data assets (modules, range challenges, audio library). An asset that already exists is
    /// never overwritten, so texts and balance can be edited in the Inspector and survive every rebuild.
    /// </summary>
    public static class TrainingFacilityData
    {
        public const string DataFolder = Kit.AssetRoot + "/Data";

        static T GetOrCreate<T>(string name, System.Action<T> fill) where T : ScriptableObject
        {
            Kit.EnsureFolder(DataFolder);
            var path = $"{DataFolder}/{name}.asset";
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null)
                return asset;
            asset = ScriptableObject.CreateInstance<T>();
            fill(asset);
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        static TrainingObjectiveDefinition Step(string id, string title, string instruction, string hint, string input)
        {
            return new TrainingObjectiveDefinition { id = id, title = title, instruction = instruction, hint = hint, inputHint = input };
        }

        public static TrainingModuleDefinition Module(string id)
        {
            switch (id)
            {
                case "orientation":
                    return GetOrCreate<TrainingModuleDefinition>("Module_1_Orientation", m =>
                    {
                        m.moduleId = id;
                        m.displayName = "VR Orientation";
                        m.description = "Get your bearings: look around, use a panel, find the pause menu and take your first steps.";
                        m.completionMessage = "You know your way around. The corridor ahead leads to every training room.";
                        m.objectives = new[]
                        {
                            Step("look", "Look around", "Turn your head and look around the whole reception.", "Look left and right, all the way round. Turning your body or using the turn stick both count.", "Move your head, or right thumbstick left / right to turn"),
                            Step("pause", "Open and close the pause menu", "Open the pause menu, then choose Resume.", "The pause menu has the settings, a recentre button and the way out. It is always available.", "Left controller: menu button"),
                            Step("walk", "Step onto the gold circle", "Move onto the gold circle in front of the corridor door.", "Teleport there or walk there, whichever you prefer.", "Thumbstick forward and release: teleport. Smooth movement can be switched on in the comfort settings."),
                        };
                    });
                case "movement":
                    return GetOrCreate<TrainingModuleDefinition>("Module_2_Movement", m =>
                    {
                        m.moduleId = id;
                        m.displayName = "Movement & Comfort";
                        m.description = "Move through a small course and set movement up the way that feels good to you.";
                        m.prerequisites = new[] { "orientation" };
                        m.completionMessage = "Movement set up. You can change these settings at any time from your wrist or the pause menu.";
                        m.objectives = new[]
                        {
                            Step("marker-a", "Reach marker A", "Move to floor marker A.", "Marker A is the gold circle straight ahead of the door.", "Thumbstick forward and release: teleport. Left thumbstick: walk, when smooth movement is on."),
                            Step("turn", "Turn around", "Use the right thumbstick to turn all the way around.", "Push the right thumbstick left or right until you have gone all the way round. Snap turning moves in steps, smooth turning glides. Turning your body does not count here.", "Right thumbstick left / right"),
                            Step("comfort", "Try a comfort setting", "Change any setting on the comfort terminal.", "The terminal is on the wall with the blue stripe. Try teleport against smooth movement, or switch the vignette.", "Point at the panel and pull the trigger"),
                            Step("marker-b", "Reach marker B", "Go around the pillars to marker B.", "Marker B is in the far corner, behind the pillars.", "Teleport or walk"),
                            Step("marker-c", "Reach marker C", "Finish at marker C.", "Marker C is on the raised platform. Teleport onto it or walk up the ramp.", "Teleport or walk"),
                        };
                    });
                case "interaction":
                    return GetOrCreate<TrainingModuleDefinition>("Module_3_Interaction", m =>
                    {
                        m.moduleId = id;
                        m.displayName = "Physical Interaction";
                        m.description = "Use your hands: pick things up, pass them over, open a cupboard and a drawer, flip a switch.";
                        m.prerequisites = new[] { "movement" };
                        m.completionMessage = "Your hands work. Everything in a haunted house is opened, pulled and switched the same way.";
                        m.objectives = new[]
                        {
                            Step("grab", "Pick something up", "Pick up any loose object from the tables.", "Reach into the object and squeeze the grip. Let go of the grip to drop it.", "Grip button"),
                            Step("swap", "Pass it to your other hand", "Take an object with one hand, then grab it with the other.", "Hold it in one hand and squeeze the grip of your other hand on it.", "Grip button on the other controller"),
                            Step("door", "Open the cupboard", "Open the cupboard door.", "Grab the door handle and swing it open.", "Grip button, then move your hand"),
                            Step("drawer", "Pull the drawer", "Pull the drawer out.", "Grab the drawer handle and pull it towards you.", "Grip button, then pull"),
                            Step("lamp", "Use the light switch", "Switch the lamp on or off.", "Touch the switch at the lamp station with your hand and press it.", "Grip or trigger on the switch"),
                        };
                    });
                case "equipment":
                    return GetOrCreate<TrainingModuleDefinition>("Module_4_Equipment", m =>
                    {
                        m.moduleId = id;
                        m.displayName = "Equipment";
                        m.description = "Your two tools: the flashlight and the Holy Pistol. Both live on your belt.";
                        m.prerequisites = new[] { "interaction" };
                        m.completionMessage = "Equipment check complete. Let go of a tool and it returns to your belt.";
                        m.objectives = new[]
                        {
                            Step("draw-light", "Take the flashlight", "Take the flashlight from your belt.", "Look down: it hangs on your left hip. Reach for it and squeeze the grip.", "Grip button"),
                            Step("light-on", "Switch it on", "Switch the flashlight on.", "While holding it, pull the trigger once.", "Trigger"),
                            Step("uv", "Switch to UV", "Switch the beam to ultraviolet.", "Hold the flashlight and press the primary button. Only the normal white beam weakens and captures a ghost.", "Primary button (A / X) while holding the flashlight"),
                            Step("holster-light", "Put it back", "Let go of the flashlight.", "Open your hand. The flashlight flies back to your belt by itself.", "Release the grip"),
                            Step("draw-pistol", "Draw the Holy Pistol", "Take the Holy Pistol from your right hip.", "Look down at your right hip and grab it.", "Grip button"),
                            Step("fire", "Fire at the steel plate", "Aim at the steel plate and fire.", "Pull the trigger. If nothing happens, the pistol needs a round in the chamber: rack the slide.", "Trigger"),
                            Step("rack", "Rack the slide", "Rack the slide to chamber the next round.", "With your free hand, hold the trigger on the slide at the top of the pistol and pull it back.", "Free hand: trigger on the slide, pull back"),
                            Step("reload", "Reload", "Empty the pistol, then insert a new magazine.", "Fire until it is empty. Take a magazine from the tray with your free hand and push it into the grip. Magazines can only be taken when the pistol is empty.", "Secondary button (B / Y): drop the magazine. Free hand grip: take a new one."),
                            Step("recall", "Recall your equipment", "Press a RECALL button at one of the stations.", "Lost a tool? Every station has a recall button, and so does the reception desk.", "Point at the button and pull the trigger"),
                        };
                    });
                case "range":
                    return GetOrCreate<TrainingModuleDefinition>("Module_5_Range", m =>
                    {
                        m.moduleId = id;
                        m.displayName = "Shooting Range";
                        m.description = "Learn the pistol's rhythm on real targets, then run a timed challenge.";
                        m.prerequisites = new[] { "equipment" };
                        m.completionMessage = "Range qualified. Come back any time: every challenge keeps your personal best.";
                        m.objectives = new[]
                        {
                            Step("line", "Step up to the firing line", "Walk to the firing line.", "The firing line is the counter with the gold stripe. Stay behind it.", "Teleport or walk"),
                            Step("hits", "Hit three targets", "Hit three targets in free practice.", "Line up the sights, squeeze the trigger, rack the slide, repeat. The centre of a target scores most.", "Trigger: fire. Free hand on the slide: rack."),
                            Step("challenge", "Finish a challenge", "Pick a challenge on the terminal and press START.", "PRECISION is a calm first choice. The scoreboard above the lane shows your result.", "Point at the terminal and pull the trigger"),
                        };
                    });
                case "laboratory":
                    return GetOrCreate<TrainingModuleDefinition>("Module_6_Laboratory", m =>
                    {
                        m.moduleId = id;
                        m.displayName = "Paranormal Laboratory";
                        m.description = "Meet a harmless training ghost and practise the real capture: weaken her with light, banish her with the pistol.";
                        m.prerequisites = new[] { "equipment" };
                        m.completionMessage = "You can find and capture a ghost. In the house she will not stand still for you.";
                        m.objectives = new[]
                        {
                            Step("detect", "Complete the DETECT scenario", "Choose DETECT on the terminal, press START SCENARIO, then find the ghost with your flashlight.", "The terminal is on the wall beside the containment area. Hold the white beam on the ghost for 2 seconds.", "Point at the terminal and pull the trigger. Flashlight trigger: on / off."),
                            Step("light", "Track a moving ghost", "Start OBSERVE and keep the normal beam on the moving ghost for 3 seconds.", "Use the white beam, not UV. A lit ghost changes colour and slows down, exactly like in the house.", "Flashlight trigger: on / off"),
                            Step("capture", "Capture the ghost", "Start PISTOL BANISH, find her with the flashlight and banish her with one Holy Pistol shot.", "A shot only hits a ghost you can see: when she fades out, wait or expose her with the beam. Light alone also captures, but takes about 15 seconds of beam time.", "Flashlight in one hand, pistol in the other"),
                        };
                    });
                default:
                    return GetOrCreate<TrainingModuleDefinition>("Module_7_Investigation", m =>
                    {
                        m.moduleId = "investigation";
                        m.displayName = "Final Investigation";
                        m.description = "Everything together in a mock house: equip, enter, find the ghost, capture her, get out.";
                        m.prerequisites = new[] { "range", "laboratory" };
                        m.completionMessage = "Investigation complete. You are ready for the real house.";
                        m.objectives = new[]
                        {
                            Step("finish", "Complete the investigation", "Press START INVESTIGATION on the briefing board and follow the steps.", "The board lists the steps. The ghost is in one of the rooms: listen for her and sweep with your flashlight.", "Everything you have learned"),
                        };
                    });
            }
        }

        static RangeChallengeDefinition Challenge(string file, string id, string name, RangeMode mode, string description, System.Action<RangeChallengeDefinition> tune)
        {
            return GetOrCreate<RangeChallengeDefinition>(file, c =>
            {
                c.challengeId = id;
                c.displayName = name;
                c.mode = mode;
                c.description = description;
                tune?.Invoke(c);
            });
        }

        /// <summary>Index 0 is free practice, as the range controller expects.</summary>
        public static List<RangeChallengeDefinition> Challenges()
        {
            // Scores assume the real pistol pace: roughly one aimed shot every 3 to 4 seconds (cooldown + slide rack).
            return new List<RangeChallengeDefinition>
            {
                Challenge("Range_0_FreePractice", "free", "FREE PRACTICE", RangeMode.FreePractice, "No timer, no pressure. Choose which targets are up and how far away they stand.", null),
                Challenge("Range_1_Precision", "precision", "PRECISION", RangeMode.Precision, "Stationary ring targets. Centre hits score triple. Take your time: accuracy beats speed.", c =>
                {
                    c.reraiseDelay = 1.2f;
                    c.grades = new RangeGradeThresholds(5200, 3800, 2400, 1200);
                }),
                Challenge("Range_2_Tracking", "tracking", "TRACKING", RangeMode.Tracking, "Moving targets on rails. Lead the target and fire as it passes your sights.", c =>
                {
                    c.reraiseDelay = 1.5f;
                    c.grades = new RangeGradeThresholds(4200, 3000, 1900, 900);
                }),
                Challenge("Range_3_Reaction", "reaction", "REACTION", RangeMode.Reaction, "Targets pop up at random and drop again. Find them and hit them before they fall.", c =>
                {
                    c.spawnInterval = 4f;
                    c.activeWindow = 6f;
                    c.maxSimultaneous = 2;
                    c.grades = new RangeGradeThresholds(3600, 2600, 1600, 800);
                }),
                Challenge("Range_4_Paranormal", "paranormal", "PARANORMAL", RangeMode.Paranormal, "Range rule: spectral targets are cloaked. Expose one with your flashlight's normal beam, then shoot it while the beam is on it. Two hands, like the real hunt.", c =>
                {
                    c.spawnInterval = 5f;
                    c.activeWindow = 9f;
                    c.maxSimultaneous = 2;
                    c.grades = new RangeGradeThresholds(3000, 2100, 1300, 600);
                }),
                Challenge("Range_5_Endurance", "endurance", "ENDURANCE", RangeMode.Endurance, "Waves of mixed targets. Each cleared wave raises the score multiplier. Keep your streak alive.", c =>
                {
                    c.durations = new[] { 90f, 120f, 180f };
                    c.waves = 6;
                    c.firstWaveTargets = 2;
                    c.grades = new RangeGradeThresholds(6500, 4600, 2900, 1400);
                }),
            };
        }

        static AudioClip Clip(string path) => AssetDatabase.LoadAssetAtPath<AudioClip>(path);

        public static AudioClip CourseClip(string name) => Clip($"Assets/_Course Library/Audio/FX/{name}.ogg");

        /// <summary>Prefers a CC0 clip in Art/Audio (see AssetLicenses.md), falls back to the project's course library.</summary>
        public static AudioClip Sound(string own, string fallback)
        {
            foreach (var extension in new[] { ".ogg", ".wav", ".mp3" })
            {
                var clip = Clip($"{Kit.AssetRoot}/Art/Audio/{own}{extension}");
                if (clip != null)
                    return clip;
            }
            return string.IsNullOrEmpty(fallback) ? null : CourseClip(fallback);
        }

        public static TrainingAudioLibrary AudioLibrary()
        {
            return GetOrCreate<TrainingAudioLibrary>("TrainingAudioLibrary", library =>
            {
                TrainingAudioLibrary.Entry Entry(TrainingSound sound, string own, string fallback, float volume, float pitch = 1f)
                {
                    return new TrainingAudioLibrary.Entry { sound = sound, clip = Sound(own, fallback), volume = volume, pitch = pitch };
                }
                library.entries = new[]
                {
                    Entry(TrainingSound.ObjectiveComplete, "objective_complete", "SFX_UI_Game_Positive", 0.55f),
                    Entry(TrainingSound.ModuleComplete, "module_complete", "SFX_Game_Success", 0.6f),
                    Entry(TrainingSound.TargetActivate, "target_activate", "SFX_UI_Quick_2", 0.45f),
                    Entry(TrainingSound.TargetHit, "target_hit", "SFX_Impact_Metal", 0.7f),
                    Entry(TrainingSound.TargetMove, "target_move", "SFX_Machine_Stamp", 0.3f),
                    Entry(TrainingSound.Countdown, "countdown", "SFX_UI_Click_3", 0.6f),
                    Entry(TrainingSound.ChallengeStart, "challenge_start", "SFX_Machine_Powerup", 0.55f),
                    Entry(TrainingSound.ChallengeComplete, "challenge_complete", "SFX_Game_Success", 0.65f),
                    Entry(TrainingSound.PersonalRecord, "personal_record", "SFX_UI_Game_Positive", 0.7f, 1.2f),
                    Entry(TrainingSound.Reset, "reset", "SFX_UI_SciFi_Back", 0.5f),
                    Entry(TrainingSound.Error, "error", "SFX_UI_Game_Negative", 0.5f),
                    Entry(TrainingSound.GhostEnergy, "ghost_energy", "SFX_Loop_Buzz_2", 0.35f, 0.8f),
                    Entry(TrainingSound.DoorOpen, "door_open", "SFX_UI_SciFi_Forward", 0.4f),
                    Entry(TrainingSound.DoorClose, "door_close", "SFX_UI_SciFi_Back", 0.4f),
                };
            });
        }
    }
}
