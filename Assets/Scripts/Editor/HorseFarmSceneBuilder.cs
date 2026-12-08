using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using HorseFarm.Core;
using HorseFarm.Player;
using HorseFarm.World;
using HorseFarm.Events;
using HorseFarm.UI;
using HorseFarm.Audio;

namespace HorseFarm.EditorTools
{
    [InitializeOnLoad]
    public static class HorseFarmSceneBuilder
    {
        static HorseFarmSceneBuilder()
        {
            EditorApplication.delayCall += () =>
            {
                if (!EditorApplication.isPlayingOrWillChangePlaymode &&
                    (GameObject.Find("_HorseFarmSystems") == null
                     || GameObject.Find("FarmLanterns") == null
                     || GameObject.Find("WalkableFarmhouse") == null))
                {
                    BuildCompleteScene();
                }
            };
        }

        [MenuItem("HorseFarm/Build Complete Game Scene")]
        public static void BuildCompleteScene()
        {
            UpgradeAllMaterialsToURP();

            AnimationClip slowRunClip = ConfigureHumanoidFbxClip("Assets/Slow Run.fbx");
            AnimationClip breathingIdleClip = ConfigureHumanoidFbxClip("Assets/Breathing Idle.fbx");
            AnimatorController cowboyAc = CreateCowboyAnimatorController(slowRunClip, breathingIdleClip);
            AnimatorController horseAc = CreateHorseAnimatorController();
            List<RegionThreatEntry> regionThreats = CreateConfiguredRegionThreats();
            GameObject wolfConfiguredPrefab = regionThreats.Count > 0 ? regionThreats[0].wolfPrefab : null;
            GameObject thiefConfiguredPrefab = CreateConfiguredThiefPrefab(slowRunClip, breathingIdleClip);

            Scene scene = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Single);

            GameObject[] roots = scene.GetRootGameObjects();
            Camera mainCam = null;
            Light dirLight = null;

            foreach (GameObject r in roots)
            {
                if (r.GetComponent<Camera>() != null && mainCam == null)
                {
                    mainCam = r.GetComponent<Camera>();
                    continue;
                }
                if (r.GetComponent<Light>() != null && r.GetComponent<Light>().type == LightType.Directional && dirLight == null)
                {
                    dirLight = r.GetComponent<Light>();
                    continue;
                }
                Object.DestroyImmediate(r);
            }

            if (mainCam == null)
            {
                GameObject camObj = new GameObject("Main Camera");
                camObj.tag = "MainCamera";
                mainCam = camObj.AddComponent<Camera>();
                camObj.AddComponent<AudioListener>();
            }
            mainCam.clearFlags = CameraClearFlags.SolidColor;
            mainCam.backgroundColor = new Color(0.53f, 0.81f, 0.92f);
            mainCam.farClipPlane = 320f;

            if (dirLight == null)
            {
                GameObject lightObj = new GameObject("Directional Light");
                dirLight = lightObj.AddComponent<Light>();
                dirLight.type = LightType.Directional;
            }
            dirLight.transform.rotation = Quaternion.Euler(48f, -38f, 0f);
            dirLight.color = new Color(1f, 0.96f, 0.88f);
            dirLight.intensity = 1.25f;
            dirLight.shadows = LightShadows.Soft;

            // 1. Build Lush, Rich Farm Environment + 5 Distinct Region Biomes/Fences + Walkable Multi-Room Farmhouse
            List<Light> nightLanterns = new List<Light>();
            List<RegionBiomeRootEntry> regionBiomes = new List<RegionBiomeRootEntry>();
            Renderer groundRenderer = BuildFarmWorld(nightLanterns, regionBiomes);

            // 2. Build Interactive Stations (Barn, Merchant, Market, Region Gate)
            BuildInteractiveStations();

            // 3. Build Player Character using Malbers Animations/Cowboy + Breathing Idle & Slow Run Humanoid Animator
            PlayerController playerCtrl = BuildPlayerCharacter(mainCam.transform, cowboyAc);

            // 4. Build Core Systems Manager Object
            GameObject sysRoot = new GameObject("_HorseFarmSystems");
            sysRoot.AddComponent<DataManager>();
            sysRoot.AddComponent<AudioManager>();

            DayNightCycleManager dayNight = sysRoot.AddComponent<DayNightCycleManager>();
            dayNight.directionalLight = dirLight;
            dayNight.dayLengthSeconds = 300f;
            dayNight.normalizedTime = 0.375f; // 09:00 AM
            dayNight.nightLanternLights = nightLanterns;

            RegionEnvironmentController regEnv = sysRoot.AddComponent<RegionEnvironmentController>();
            regEnv.groundRenderer = groundRenderer;
            regEnv.directionalLight = dirLight;
            regEnv.biomeRoots = regionBiomes;

            GameManager gm = sysRoot.AddComponent<GameManager>();
            gm.horseAnimatorController = horseAc;
            gm.manurePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Synty/PolygonDog/Prefabs/Props/SM_Prop_Poop_01.prefab");
            gm.pastureCenter = new Vector3(0f, 0f, 2f);
            gm.pastureExtents = new Vector2(11.5f, 7.2f);
            PopulateHorseCoatPrefabs(gm);

            DangerEventManager dangerMgr = sysRoot.AddComponent<DangerEventManager>();
            dangerMgr.wolfPrefab = wolfConfiguredPrefab;
            dangerMgr.thiefPrefab = thiefConfiguredPrefab;
            dangerMgr.regionThreats = regionThreats;
            dangerMgr.barnTargetPosition = new Vector3(0f, 0f, 17f);

            sysRoot.AddComponent<GameHUDAndMenus>();

            if (playerCtrl != null)
            {
                mainCam.transform.position = playerCtrl.transform.position + new Vector3(0f, 3.0f, -5.4f);
                mainCam.transform.LookAt(playerCtrl.transform.position + Vector3.up * 1.8f);
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("[HorseFarmSceneBuilder] Complete enriched Horse Farm scene built and saved successfully!");
        }

        [MenuItem("HorseFarm/Upgrade Materials to URP")]
        public static void UpgradeAllMaterialsToURP()
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit == null) return;

            string[] searchFolders =
            {
                "Assets/PolygonFarm",
                "Assets/LPHorse_Version_2_9",
                "Assets/Malbers Animations",
                "Assets/Synty"
            };

            string[] guids = AssetDatabase.FindAssets("t:Material", searchFolders);
            int converted = 0;

            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null) continue;

                bool needsUpgrade = mat.shader == null
                    || mat.shader.name == "Standard"
                    || mat.shader.name == "Standard (Specular setup)"
                    || mat.shader.name.Contains("InternalErrorShader")
                    || mat.shader.name.StartsWith("Legacy Shaders/")
                    || mat.shader.name.StartsWith("Unlit/")
                    || mat.shader.name.Contains("SyntyStudios");

                if (needsUpgrade)
                {
                    Texture mainTex = null;
                    if (mat.HasProperty("_MainTex")) mainTex = mat.GetTexture("_MainTex");
                    if (mainTex == null && mat.HasProperty("_BaseMap")) mainTex = mat.GetTexture("_BaseMap");
                    if (mainTex == null && mat.HasProperty("_Texture")) mainTex = mat.GetTexture("_Texture");
                    if (mainTex == null && mat.HasProperty("_Albedo")) mainTex = mat.GetTexture("_Albedo");

                    Color col = Color.white;
                    if (mat.HasProperty("_Color")) col = mat.GetColor("_Color");
                    else if (mat.HasProperty("_BaseColor")) col = mat.GetColor("_BaseColor");

                    Texture bump = mat.HasProperty("_BumpMap") ? mat.GetTexture("_BumpMap") : null;

                    mat.shader = urpLit;
                    if (mainTex != null)
                    {
                        mat.SetTexture("_BaseMap", mainTex);
                        mat.mainTexture = mainTex;
                    }
                    mat.SetColor("_BaseColor", col);
                    mat.color = col;
                    mat.SetFloat("_Smoothness", 0.15f);
                    if (bump != null)
                        mat.SetTexture("_BumpMap", bump);

                    EditorUtility.SetDirty(mat);
                    converted++;
                }
            }

            FixSyntyMaterialsIfMissingTexture("Assets/PolygonFarm", "Assets/PolygonFarm/Textures/PolygonFarm_Texture_01_A.png");
            FixSyntyMaterialsIfMissingTexture("Assets/Synty/PolygonDog", "Assets/Synty/PolygonDog/Textures/POLYGON_Dog_Texture_01.png");

            AssetDatabase.SaveAssets();
            Debug.Log($"[HorseFarmSceneBuilder] Upgraded {converted} materials to URP Lit.");
        }

        private static void FixSyntyMaterialsIfMissingTexture(string folder, string defaultTexPath)
        {
            if (!AssetDatabase.IsValidFolder(folder)) return;
            Texture2D defaultTex = AssetDatabase.LoadAssetAtPath<Texture2D>(defaultTexPath);
            if (defaultTex == null)
            {
                string[] texGuids = AssetDatabase.FindAssets("t:Texture2D", new[] { folder });
                if (texGuids.Length > 0)
                    defaultTex = AssetDatabase.LoadAssetAtPath<Texture2D>(AssetDatabase.GUIDToAssetPath(texGuids[0]));
            }
            if (defaultTex == null) return;

            string[] matGuids = AssetDatabase.FindAssets("t:Material", new[] { folder });
            foreach (string g in matGuids)
            {
                string p = AssetDatabase.GUIDToAssetPath(g);
                if (p.ToLower().Contains("glass") || p.ToLower().Contains("water")) continue;
                Material m = AssetDatabase.LoadAssetAtPath<Material>(p);
                if (m != null && m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap") == null)
                {
                    m.SetTexture("_BaseMap", defaultTex);
                    m.mainTexture = defaultTex;
                    m.SetColor("_BaseColor", Color.white);
                    EditorUtility.SetDirty(m);
                }
            }
        }

        // --- Configure Humanoid Looping In-Place Clip (Slow Run.fbx, Breathing Idle.fbx, etc.) ---
        private static AnimationClip ConfigureHumanoidFbxClip(string fbxPath)
        {
            ModelImporter importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (importer != null)
            {
                bool needsReimport = false;
                if (importer.animationType != ModelImporterAnimationType.Human)
                {
                    importer.animationType = ModelImporterAnimationType.Human;
                    importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                    needsReimport = true;
                }

                ModelImporterClipAnimation[] clips = importer.clipAnimations;
                if (clips == null || clips.Length == 0)
                    clips = importer.defaultClipAnimations;

                if (clips != null && clips.Length > 0)
                {
                    for (int i = 0; i < clips.Length; i++)
                    {
                        if (!clips[i].loopTime || !clips[i].lockRootPositionXZ || !clips[i].lockRootHeightY || !clips[i].lockRootRotation)
                        {
                            clips[i].loopTime = true;
                            clips[i].loopPose = true;
                            clips[i].lockRootRotation = true;
                            clips[i].lockRootHeightY = true;
                            clips[i].lockRootPositionXZ = true;
                            clips[i].keepOriginalOrientation = true;
                            clips[i].keepOriginalPositionY = true;
                            clips[i].keepOriginalPositionXZ = true;
                            needsReimport = true;
                        }
                    }
                    importer.clipAnimations = clips;
                }

                if (needsReimport)
                {
                    importer.SaveAndReimport();
                }
            }

            return LoadClipFromFbx(fbxPath);
        }

        // --- Create Humanoid Cowboy Animator using "Breathing Idle" & "Slow Run" + Riding & Scream ---
        private static AnimatorController CreateCowboyAnimatorController(AnimationClip slowRunClip, AnimationClip breathingIdleClip)
        {
            if (!AssetDatabase.IsValidFolder("Assets/Animations"))
                AssetDatabase.CreateFolder("Assets", "Animations");

            AnimationClip fallbackIdleClip = CreateHumanoidPoseClip("Assets/Animations/CowboyIdle.anim", true, false, false);
            AnimationClip idleClip = breathingIdleClip != null ? breathingIdleClip : fallbackIdleClip;
            AnimationClip rideClip = CreateHumanoidPoseClip("Assets/Animations/CowboyRide.anim", true, true, false);
            AnimationClip screamClip = CreateHumanoidPoseClip("Assets/Animations/CowboyScream.anim", false, false, true);

            string controllerPath = "Assets/Animations/CowboyAnimator.controller";
            AnimatorController ac = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);

            ac.AddParameter("Speed", AnimatorControllerParameterType.Float);
            ac.AddParameter("IsRiding", AnimatorControllerParameterType.Bool);
            ac.AddParameter("Scream", AnimatorControllerParameterType.Trigger);

            AnimatorStateMachine sm = ac.layers[0].stateMachine;

            AnimatorState stIdle = sm.AddState("Idle");
            stIdle.motion = idleClip;
            sm.defaultState = stIdle;

            // Walk uses user's "Slow Run" clip cleanly
            AnimatorState stWalk = sm.AddState("Walk");
            stWalk.motion = slowRunClip != null ? slowRunClip : idleClip;
            stWalk.speed = 0.92f;

            // Run uses user's "Slow Run" clip faster and energetically
            AnimatorState stRun = sm.AddState("Run");
            stRun.motion = slowRunClip != null ? slowRunClip : idleClip;
            stRun.speed = 1.42f;

            AnimatorState stRide = sm.AddState("Ride");
            stRide.motion = rideClip;

            AnimatorState stScream = sm.AddState("Scream");
            stScream.motion = screamClip;

            // Idle <-> Walk <-> Run
            AddFloatTransition(stIdle, stWalk, "Speed", AnimatorConditionMode.Greater, 0.2f, 0.14f);
            AddFloatTransition(stWalk, stIdle, "Speed", AnimatorConditionMode.Less, 0.15f, 0.16f);
            AddFloatTransition(stWalk, stRun, "Speed", AnimatorConditionMode.Greater, 1.55f, 0.15f);
            AddFloatTransition(stRun, stWalk, "Speed", AnimatorConditionMode.Less, 1.45f, 0.15f);
            AddFloatTransition(stRun, stIdle, "Speed", AnimatorConditionMode.Less, 0.15f, 0.18f);

            // Riding transitions
            var toRide = sm.AddAnyStateTransition(stRide);
            toRide.hasExitTime = false;
            toRide.canTransitionToSelf = false;
            toRide.duration = 0.15f;
            toRide.AddCondition(AnimatorConditionMode.If, 0f, "IsRiding");

            var exitRide = stRide.AddTransition(stIdle);
            exitRide.hasExitTime = false;
            exitRide.duration = 0.15f;
            exitRide.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsRiding");

            // Scream transitions
            var toScream = sm.AddAnyStateTransition(stScream);
            toScream.hasExitTime = false;
            toScream.canTransitionToSelf = false;
            toScream.duration = 0.10f;
            toScream.AddCondition(AnimatorConditionMode.If, 0f, "Scream");
            toScream.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsRiding");

            var exitScream = stScream.AddTransition(stIdle);
            exitScream.hasExitTime = true;
            exitScream.exitTime = 0.90f;
            exitScream.duration = 0.18f;

            EditorUtility.SetDirty(ac);
            return ac;
        }

        private static AnimationClip CreateHumanoidPoseClip(string assetPath, bool loop, bool isRiding, bool isScream)
        {
            AnimationClip clip = new AnimationClip();
            float dur = isScream ? 0.75f : (isRiding ? 2.0f : 4.0f);

            // CRITICAL for Unity Humanoid clips: always set RootT and RootQ!
            // Without RootT.y, Mecanim defaults RootT.y to 0.0 which sinks the character's pelvis into the ground!
            float rootHeightY = isRiding ? 0.08f : 0.96f;
            SetMuscleCurve(clip, "RootT.x", 0f, 0f, dur);
            SetMuscleCurve(clip, "RootT.y", rootHeightY, isRiding ? rootHeightY + 0.015f : rootHeightY + 0.007f, dur);
            SetMuscleCurve(clip, "RootT.z", 0f, 0f, dur);
            SetMuscleCurve(clip, "RootQ.x", 0f, 0f, dur);
            SetMuscleCurve(clip, "RootQ.y", 0f, 0f, dur);
            SetMuscleCurve(clip, "RootQ.z", 0f, 0f, dur);
            SetMuscleCurve(clip, "RootQ.w", 1f, 1f, dur);

            if (isRiding)
            {
                // Natural horseback riding pose: thighs forward & spread OUTWARD (+In-Out), knees gently bent (+0.32), hands forward holding reins
                SetMuscleCurve(clip, "Left Upper Leg Front-Back", 0.52f, 0.52f, dur);
                SetMuscleCurve(clip, "Right Upper Leg Front-Back", 0.52f, 0.52f, dur);
                SetMuscleCurve(clip, "Left Upper Leg In-Out", 0.56f, 0.56f, dur);
                SetMuscleCurve(clip, "Right Upper Leg In-Out", 0.56f, 0.56f, dur);
                SetMuscleCurve(clip, "Left Lower Leg Stretch", 0.32f, 0.32f, dur);
                SetMuscleCurve(clip, "Right Lower Leg Stretch", 0.32f, 0.32f, dur);
                SetMuscleCurve(clip, "Left Foot Up-Down", 0.10f, 0.10f, dur);
                SetMuscleCurve(clip, "Right Foot Up-Down", 0.10f, 0.10f, dur);
                SetMuscleCurve(clip, "Left Arm Down-Up", -0.42f, -0.42f, dur);
                SetMuscleCurve(clip, "Right Arm Down-Up", -0.42f, -0.42f, dur);
                SetMuscleCurve(clip, "Left Arm Front-Back", 0.36f, 0.36f, dur);
                SetMuscleCurve(clip, "Right Arm Front-Back", 0.36f, 0.36f, dur);
                SetMuscleCurve(clip, "Left Forearm Stretch", 0.45f, 0.45f, dur);
                SetMuscleCurve(clip, "Right Forearm Stretch", 0.45f, 0.45f, dur);
                SetMuscleCurve(clip, "Spine Front-Back", 0.08f, 0.05f, dur);
                SetMuscleCurve(clip, "Chest Front-Back", 0.05f, 0.02f, dur);
            }
            else if (isScream)
            {
                // Expressive scream pose standing upright on ground (RootT.y = 0.96)
                SetMuscleCurve(clip, "Left Upper Leg Front-Back", 0.02f, 0.02f, dur);
                SetMuscleCurve(clip, "Right Upper Leg Front-Back", 0.02f, 0.02f, dur);
                SetMuscleCurve(clip, "Left Upper Leg In-Out", 0.10f, 0.10f, dur);
                SetMuscleCurve(clip, "Right Upper Leg In-Out", 0.10f, 0.10f, dur);
                SetMuscleCurve(clip, "Left Lower Leg Stretch", 0.94f, 0.94f, dur);
                SetMuscleCurve(clip, "Right Lower Leg Stretch", 0.94f, 0.94f, dur);
                SetMuscleCurve(clip, "Spine Front-Back", -0.14f, -0.08f, dur);
                SetMuscleCurve(clip, "Chest Front-Back", -0.14f, -0.08f, dur);
                SetMuscleCurve(clip, "Head Nod Down-Up", 0.28f, 0.20f, dur);
                SetMuscleCurve(clip, "Left Arm Down-Up", 0.35f, 0.28f, dur);
                SetMuscleCurve(clip, "Right Arm Down-Up", 0.35f, 0.28f, dur);
                SetMuscleCurve(clip, "Left Forearm Stretch", 0.55f, 0.60f, dur);
                SetMuscleCurve(clip, "Right Forearm Stretch", 0.55f, 0.60f, dur);
            }
            else
            {
                // Alive, relaxed, natural standing idle animation (4.0s cycle):
                // Subtle contrapposto stance, clear relaxed arms with natural palm orientation & soft curled fingers, gentle breathing & head glance
                SetMuscleCurve(clip, "Left Upper Leg Front-Back", 0.05f, 0.04f, dur);
                SetMuscleCurve(clip, "Right Upper Leg Front-Back", -0.04f, -0.05f, dur);
                SetMuscleCurve(clip, "Left Upper Leg In-Out", 0.09f, 0.09f, dur);
                SetMuscleCurve(clip, "Right Upper Leg In-Out", 0.11f, 0.11f, dur);
                SetMuscleCurve(clip, "Left Upper Leg Twist In-Out", 0.12f, 0.12f, dur);
                SetMuscleCurve(clip, "Right Upper Leg Twist In-Out", 0.12f, 0.12f, dur);
                SetMuscleCurve(clip, "Left Lower Leg Stretch", 0.91f, 0.92f, dur);
                SetMuscleCurve(clip, "Right Lower Leg Stretch", 0.94f, 0.93f, dur);
                SetMuscleCurve(clip, "Left Foot Up-Down", 0.02f, 0.02f, dur);
                SetMuscleCurve(clip, "Right Foot Up-Down", 0.02f, 0.02f, dur);

                // Relaxed arms hanging comfortably outside holsters with soft elbow bend and inward-facing palms
                SetMuscleCurve(clip, "Left Shoulder Down-Up", -0.08f, -0.02f, dur);
                SetMuscleCurve(clip, "Right Shoulder Down-Up", -0.08f, -0.02f, dur);
                SetMuscleCurve(clip, "Left Arm Down-Up", -0.50f, -0.46f, dur);
                SetMuscleCurve(clip, "Right Arm Down-Up", -0.50f, -0.46f, dur);
                SetMuscleCurve(clip, "Left Arm Front-Back", -0.05f, -0.02f, dur);
                SetMuscleCurve(clip, "Right Arm Front-Back", -0.05f, -0.02f, dur);
                SetMuscleCurve(clip, "Left Arm Twist In-Out", -0.10f, -0.08f, dur);
                SetMuscleCurve(clip, "Right Arm Twist In-Out", -0.10f, -0.08f, dur);
                SetMuscleCurve(clip, "Left Forearm Stretch", 0.78f, 0.75f, dur);
                SetMuscleCurve(clip, "Right Forearm Stretch", 0.78f, 0.75f, dur);
                SetMuscleCurve(clip, "Left Forearm Twist In-Out", 0.14f, 0.14f, dur);
                SetMuscleCurve(clip, "Right Forearm Twist In-Out", 0.14f, 0.14f, dur);
                SetMuscleCurve(clip, "Left Hand Down-Up", -0.05f, -0.03f, dur);
                SetMuscleCurve(clip, "Right Hand Down-Up", -0.05f, -0.03f, dur);

                // Softly relaxed fingers (avoid flat paddle hands)
                string[] sides = { "Left", "Right" };
                string[] fingers = { "Index", "Middle", "Ring", "Little" };
                foreach (string side in sides)
                {
                    SetMuscleCurve(clip, $"{side} Thumb 1 Stretched", 0.45f, 0.45f, dur);
                    SetMuscleCurve(clip, $"{side} Thumb 2 Stretched", 0.35f, 0.35f, dur);
                    foreach (string finger in fingers)
                    {
                        SetMuscleCurve(clip, $"{side} {finger} 1 Stretched", 0.40f, 0.38f, dur);
                        SetMuscleCurve(clip, $"{side} {finger} 2 Stretched", 0.34f, 0.32f, dur);
                        SetMuscleCurve(clip, $"{side} {finger} 3 Stretched", 0.30f, 0.28f, dur);
                    }
                }

                // Calm breathing & gentle natural head glance around the farm
                SetMuscleCurve(clip, "Spine Front-Back", 0.01f, -0.025f, dur);
                SetMuscleCurve(clip, "Chest Front-Back", 0.03f, -0.035f, dur);
                SetMuscleCurveWave(clip, "Spine Left-Right", 0.00f, 0.025f, 0.00f, -0.025f, dur);
                SetMuscleCurveWave(clip, "Head Turn Left-Right", 0.00f, 0.11f, 0.00f, -0.09f, dur);
                SetMuscleCurve(clip, "Head Nod Down-Up", 0.02f, -0.025f, dur);
            }

            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = loop;
            settings.loopBlend = loop;
            settings.keepOriginalPositionY = true;
            settings.keepOriginalPositionXZ = true;
            settings.keepOriginalOrientation = true;
            AnimationUtility.SetAnimationClipSettings(clip, settings);

            AssetDatabase.DeleteAsset(assetPath);
            AssetDatabase.CreateAsset(clip, assetPath);
            return AssetDatabase.LoadAssetAtPath<AnimationClip>(assetPath);
        }

        private static void SetMuscleCurve(AnimationClip clip, string muscleName, float vStart, float vMid, float dur)
        {
            AnimationCurve curve = new AnimationCurve(
                new Keyframe(0f, vStart),
                new Keyframe(dur * 0.5f, vMid),
                new Keyframe(dur, vStart)
            );
            EditorCurveBinding binding = EditorCurveBinding.FloatCurve("", typeof(Animator), muscleName);
            AnimationUtility.SetEditorCurve(clip, binding, curve);
        }

        private static void SetMuscleCurveWave(AnimationClip clip, string muscleName, float v0, float v1, float v2, float v3, float dur)
        {
            AnimationCurve curve = new AnimationCurve(
                new Keyframe(0f, v0),
                new Keyframe(dur * 0.25f, v1),
                new Keyframe(dur * 0.50f, v2),
                new Keyframe(dur * 0.75f, v3),
                new Keyframe(dur, v0)
            );
            EditorCurveBinding binding = EditorCurveBinding.FloatCurve("", typeof(Animator), muscleName);
            AnimationUtility.SetEditorCurve(clip, binding, curve);
        }

        private static AnimatorController CreateHorseAnimatorController()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Animations"))
                AssetDatabase.CreateFolder("Assets", "Animations");

            string controllerPath = "Assets/Animations/HorseAnimator.controller";
            AnimatorController ac = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);

            ac.AddParameter("Speed", AnimatorControllerParameterType.Float);
            ac.AddParameter("IsGrazing", AnimatorControllerParameterType.Bool);
            ac.AddParameter("RearUp", AnimatorControllerParameterType.Trigger);

            AnimationClip clipIdle = ConfigureHorseClip("Assets/LPHorse_Version_2_9/Version_2_9/Animations/Primary_Cycles/Rig_Idle_Center.anim", true, true);
            AnimationClip clipWalk = ConfigureHorseClip("Assets/LPHorse_Version_2_9/Version_2_9/Animations/Primary_Cycles/Rig_Collected_Walk_RM.anim", true, true);
            AnimationClip clipTrot = ConfigureHorseClip("Assets/LPHorse_Version_2_9/Version_2_9/Animations/Primary_Cycles/Rig_Extended_Trot_RM.anim", true, true);
            AnimationClip clipGallop = ConfigureHorseClip("Assets/LPHorse_Version_2_9/Version_2_9/Animations/Primary_Cycles/Rig_Gallop_Steady_RootMotion.anim", true, true);
            AnimationClip clipGrazeEnter = ConfigureHorseClip("Assets/LPHorse_Version_2_9/Version_2_9/Animations/Transitions/Rig_Graze_Transition.anim", false, true);
            AnimationClip clipGrazeMotion = ConfigureHorseClip("Assets/LPHorse_Version_2_9/Version_2_9/Animations/Additive_Animations/Full Body/Rig_Graze_Motion.anim", false, true);
            AnimationClip clipRear = ConfigureHorseClip("Assets/LPHorse_Version_2_9/Version_2_9/Animations/Primary_Actions/Rig_Rear_Up_Light_Left.anim", false, true);

            AnimatorStateMachine sm = ac.layers[0].stateMachine;

            AnimatorState stIdle = sm.AddState("Idle");
            stIdle.motion = clipIdle;
            sm.defaultState = stIdle;

            AnimatorState stWalk = sm.AddState("Walk");
            stWalk.motion = clipWalk;

            AnimatorState stTrot = sm.AddState("Trot");
            stTrot.motion = clipTrot;

            AnimatorState stGallop = sm.AddState("Gallop");
            stGallop.motion = clipGallop;

            AnimatorState stGrazeEnter = sm.AddState("GrazeEnter");
            stGrazeEnter.motion = clipGrazeEnter;
            stGrazeEnter.speed = 0.9f;

            AnimatorState stGraze = sm.AddState("Graze");
            stGraze.motion = clipGrazeMotion != null ? clipGrazeMotion : clipGrazeEnter;
            stGraze.speed = 0.9f;

            AnimatorState stRear = sm.AddState("RearUp");
            stRear.motion = clipRear;

            AddFloatTransition(stIdle, stWalk, "Speed", AnimatorConditionMode.Greater, 0.3f, 0.2f);
            AddFloatTransition(stWalk, stIdle, "Speed", AnimatorConditionMode.Less, 0.25f, 0.2f);
            AddFloatTransition(stWalk, stTrot, "Speed", AnimatorConditionMode.Greater, 1.5f, 0.2f);
            AddFloatTransition(stTrot, stWalk, "Speed", AnimatorConditionMode.Less, 1.4f, 0.2f);
            AddFloatTransition(stTrot, stGallop, "Speed", AnimatorConditionMode.Greater, 2.4f, 0.2f);
            AddFloatTransition(stGallop, stTrot, "Speed", AnimatorConditionMode.Less, 2.3f, 0.2f);

            var tToGrazeEnter = stIdle.AddTransition(stGrazeEnter);
            tToGrazeEnter.hasExitTime = false;
            tToGrazeEnter.duration = 0.25f;
            tToGrazeEnter.AddCondition(AnimatorConditionMode.If, 0f, "IsGrazing");

            var tEnterToGraze = stGrazeEnter.AddTransition(stGraze);
            tEnterToGraze.hasExitTime = true;
            tEnterToGraze.exitTime = 0.95f;
            tEnterToGraze.duration = 0.15f;

            var tGrazeFinish = stGraze.AddTransition(stIdle);
            tGrazeFinish.hasExitTime = true;
            tGrazeFinish.exitTime = 0.98f;
            tGrazeFinish.duration = 0.45f;

            var tGrazeCancel = stGraze.AddTransition(stIdle);
            tGrazeCancel.hasExitTime = false;
            tGrazeCancel.duration = 0.35f;
            tGrazeCancel.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsGrazing");

            var tGrazeEnterCancel = stGrazeEnter.AddTransition(stIdle);
            tGrazeEnterCancel.hasExitTime = false;
            tGrazeEnterCancel.duration = 0.3f;
            tGrazeEnterCancel.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsGrazing");

            var tGrazeToWalk = stGraze.AddTransition(stWalk);
            tGrazeToWalk.hasExitTime = false;
            tGrazeToWalk.duration = 0.3f;
            tGrazeToWalk.AddCondition(AnimatorConditionMode.Greater, 0.3f, "Speed");

            var tGrazeEnterToWalk = stGrazeEnter.AddTransition(stWalk);
            tGrazeEnterToWalk.hasExitTime = false;
            tGrazeEnterToWalk.duration = 0.25f;
            tGrazeEnterToWalk.AddCondition(AnimatorConditionMode.Greater, 0.3f, "Speed");

            var tAnyRear = sm.AddAnyStateTransition(stRear);
            tAnyRear.hasExitTime = false;
            tAnyRear.canTransitionToSelf = false;
            tAnyRear.duration = 0.15f;
            tAnyRear.AddCondition(AnimatorConditionMode.If, 0f, "RearUp");

            var tRearExit = stRear.AddTransition(stIdle);
            tRearExit.hasExitTime = true;
            tRearExit.exitTime = 0.9f;
            tRearExit.duration = 0.2f;

            EditorUtility.SetDirty(ac);
            return ac;
        }

        private static void AddFloatTransition(AnimatorState from, AnimatorState to, string param, AnimatorConditionMode mode, float threshold, float duration)
        {
            var tr = from.AddTransition(to);
            tr.hasExitTime = false;
            tr.duration = duration;
            tr.AddCondition(mode, threshold, param);
        }

        private static AnimationClip ConfigureHorseClip(string path, bool loop, bool zeroOutRootMotionDisplacement)
        {
            AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (clip == null) return null;

            bool dirty = false;
            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
            if (settings.loopTime != loop)
            {
                settings.loopTime = loop;
                AnimationUtility.SetAnimationClipSettings(clip, settings);
                dirty = true;
            }

            if (zeroOutRootMotionDisplacement)
            {
                string[] props = { "m_LocalPosition.x", "m_LocalPosition.y", "m_LocalPosition.z" };
                foreach (string prop in props)
                {
                    EditorCurveBinding binding = EditorCurveBinding.FloatCurve("Rig/Root_Motion", typeof(Transform), prop);
                    AnimationCurve existing = AnimationUtility.GetEditorCurve(clip, binding);
                    if (existing != null && existing.length > 0)
                    {
                        float endTime = clip.length > 0f ? clip.length : 1f;
                        AnimationCurve flat = AnimationCurve.Linear(0f, 0f, endTime, 0f);
                        AnimationUtility.SetEditorCurve(clip, binding, flat);
                        dirty = true;
                    }
                }
            }

            if (dirty) EditorUtility.SetDirty(clip);
            return clip;
        }

        private static List<RegionThreatEntry> CreateConfiguredRegionThreats()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Animations"))
                AssetDatabase.CreateFolder("Assets", "Animations");

            // Ensure Dog Running FBX clip loops seamlessly with loopPose = true
            string runFbxPath = "Assets/Synty/PolygonDog/Animations/Locomotion/_POLYGON_Dog_Locomotion_Running.fbx";
            ModelImporter wolfRunImp = AssetImporter.GetAtPath(runFbxPath) as ModelImporter;
            if (wolfRunImp != null)
            {
                var clips = wolfRunImp.clipAnimations;
                if (clips == null || clips.Length == 0) clips = wolfRunImp.defaultClipAnimations;
                if (clips != null && clips.Length > 0 && (!clips[0].loopTime || !clips[0].loopPose))
                {
                    clips[0].loopTime = true;
                    clips[0].loopPose = true;
                    wolfRunImp.clipAnimations = clips;
                    wolfRunImp.SaveAndReimport();
                }
            }

            string wolfControllerPath = "Assets/Animations/WolfAnimator.controller";
            AnimatorController wolfAc = AnimatorController.CreateAnimatorControllerAtPath(wolfControllerPath);
            wolfAc.AddParameter("Speed", AnimatorControllerParameterType.Float);
            wolfAc.AddParameter("Flinch", AnimatorControllerParameterType.Trigger);
            wolfAc.AddParameter("Attack", AnimatorControllerParameterType.Trigger);

            AnimationClip runClip = LoadClipFromFbx(runFbxPath);
            AnimationClip cowerClip = LoadClipFromFbx("Assets/Synty/PolygonDog/Animations/Actions_Standing/_POLYGON_Dog_Action_Standing_Cower.fbx");
            AnimationClip biteClip = LoadClipFromFbx("Assets/Synty/PolygonDog/Animations/Attack/_POLYGON_Dog_Attack_Bite.fbx");

            AnimatorStateMachine sm = wolfAc.layers[0].stateMachine;
            AnimatorState stRun = sm.AddState("Run");
            stRun.motion = runClip;
            sm.defaultState = stRun;

            if (cowerClip != null)
            {
                AnimatorState stFlinch = sm.AddState("Flinch");
                stFlinch.motion = cowerClip;

                var tFlinch = sm.AddAnyStateTransition(stFlinch);
                tFlinch.hasExitTime = false;
                tFlinch.canTransitionToSelf = false;
                tFlinch.duration = 0.08f;
                tFlinch.AddCondition(AnimatorConditionMode.If, 0f, "Flinch");

                var tBack = stFlinch.AddTransition(stRun);
                tBack.hasExitTime = true;
                tBack.exitTime = 0.85f;
                tBack.duration = 0.12f;
            }

            if (biteClip != null)
            {
                AnimatorState stAttack = sm.AddState("Attack");
                stAttack.motion = biteClip;

                var tAtk = sm.AddAnyStateTransition(stAttack);
                tAtk.hasExitTime = false;
                tAtk.canTransitionToSelf = false;
                tAtk.duration = 0.06f;
                tAtk.AddCondition(AnimatorConditionMode.If, 0f, "Attack");

                var tAtkBack = stAttack.AddTransition(stRun);
                tAtkBack.hasExitTime = true;
                tAtkBack.exitTime = 0.88f;
                tAtkBack.duration = 0.10f;
            }

            EditorUtility.SetDirty(wolfAc);

            // Build 5 distinct configured predator prefabs for the 5 regions!
            GameObject starterWolf = BuildConfiguredDogVariant("Assets/Synty/PolygonDog/Prefabs/Dogs/SK_Dog_Wolf_01.prefab", "Assets/Animations/ConfiguredWolf.prefab", wolfAc);
            GameObject highlandWolf = BuildConfiguredDogVariant("Assets/Synty/PolygonDog/Prefabs/Dogs/SK_Dog_Fox_01.prefab", "Assets/Animations/ConfiguredWolf_Highlands.prefab", wolfAc) ?? starterWolf;
            GameObject forestWolf = BuildConfiguredDogVariant("Assets/Synty/PolygonDog/Prefabs/Dogs/SK_Dog_Hellhound_01.prefab", "Assets/Animations/ConfiguredWolf_Forest.prefab", wolfAc) ?? starterWolf;
            GameObject oasisWolf = BuildConfiguredDogVariant("Assets/Synty/PolygonDog/Prefabs/Dogs/SK_Dog_Coyote_01.prefab", "Assets/Animations/ConfiguredWolf_Oasis.prefab", wolfAc) ?? starterWolf;
            GameObject summitWolf = BuildConfiguredDogVariant("Assets/Synty/PolygonDog/Prefabs/Dogs/SK_Dog_Husky_01.prefab", "Assets/Animations/ConfiguredWolf_Summit.prefab", wolfAc) ?? starterWolf;

            return new List<RegionThreatEntry>
            {
                new RegionThreatEntry
                {
                    regionId = "region_starter_farm",
                    wolfPrefab = starterWolf,
                    wolfDisplayName = "Çiftlik Kurdu",
                    wolfScale = 1.0f,
                    wolfSpeedMult = 1.0f,
                    wolfTint = Color.white,
                    thiefDisplayName = "At Hırsızı",
                    thiefTint = Color.white,
                    thiefScale = 1.0f,
                    thiefSpeedMult = 1.0f,
                    extraScreams = 0
                },
                new RegionThreatEntry
                {
                    regionId = "region_highlands",
                    wolfPrefab = highlandWolf,
                    wolfDisplayName = "Yayla Kızıl Tilkisi",
                    wolfScale = 1.32f,
                    wolfSpeedMult = 1.14f,
                    wolfTint = Color.white,
                    thiefDisplayName = "Yayla Haydudu",
                    thiefTint = new Color(0.58f, 0.88f, 0.56f),
                    thiefScale = 1.05f,
                    thiefSpeedMult = 1.08f,
                    extraScreams = 0
                },
                new RegionThreatEntry
                {
                    regionId = "region_deep_forest",
                    wolfPrefab = forestWolf,
                    wolfDisplayName = "Kara Orman Kurdu",
                    wolfScale = 1.22f,
                    wolfSpeedMult = 1.16f,
                    wolfTint = Color.white,
                    thiefDisplayName = "Orman Eşkıyası",
                    thiefTint = new Color(0.35f, 0.48f, 0.36f),
                    thiefScale = 1.08f,
                    thiefSpeedMult = 1.10f,
                    extraScreams = 1
                },
                new RegionThreatEntry
                {
                    regionId = "region_hidden_oasis",
                    wolfPrefab = oasisWolf,
                    wolfDisplayName = "Çöl Çakalı",
                    wolfScale = 1.08f,
                    wolfSpeedMult = 1.22f,
                    wolfTint = Color.white,
                    thiefDisplayName = "Çöl Yağmacısı",
                    thiefTint = new Color(0.96f, 0.72f, 0.38f),
                    thiefScale = 1.02f,
                    thiefSpeedMult = 1.16f,
                    extraScreams = 0
                },
                new RegionThreatEntry
                {
                    regionId = "region_legend_summit",
                    wolfPrefab = summitWolf,
                    wolfDisplayName = "Buzul Alfa Kurdu",
                    wolfScale = 1.32f,
                    wolfSpeedMult = 1.22f,
                    wolfTint = new Color(0.90f, 0.96f, 1.0f),
                    thiefDisplayName = "Zirve Kaçakçısı",
                    thiefTint = new Color(0.62f, 0.85f, 1.0f),
                    thiefScale = 1.10f,
                    thiefSpeedMult = 1.18f,
                    extraScreams = 1
                }
            };
        }

        private static GameObject BuildConfiguredDogVariant(string sourcePrefabPath, string outputPrefabPath, AnimatorController wolfAc)
        {
            GameObject sourceWolf = AssetDatabase.LoadAssetAtPath<GameObject>(sourcePrefabPath);
            if (sourceWolf == null) return null;

            GameObject tempInstance = (GameObject)PrefabUtility.InstantiatePrefab(sourceWolf);
            Animator anim = tempInstance.GetComponentInChildren<Animator>();
            if (anim == null) anim = tempInstance.AddComponent<Animator>();
            anim.runtimeAnimatorController = wolfAc;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            if (tempInstance.GetComponent<WolfController>() == null)
                tempInstance.AddComponent<WolfController>();

            GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(tempInstance, outputPrefabPath);
            Object.DestroyImmediate(tempInstance);
            return savedPrefab;
        }

        private static GameObject CreateConfiguredThiefPrefab(AnimationClip slowRunClip, AnimationClip breathingIdleClip)
        {
            if (!AssetDatabase.IsValidFolder("Assets/Animations"))
                AssetDatabase.CreateFolder("Assets", "Animations");

            // Configure Meshy_AI_Urban_Rogue_biped FBX as Humanoid so it plays Humanoid animations cleanly
            string rogueFbxPath = "Assets/Meshy_AI_Urban_Rogue_biped/Meshy_AI_Urban_Rogue_biped_Character_output.fbx";
            ModelImporter rogueImp = AssetImporter.GetAtPath(rogueFbxPath) as ModelImporter;
            if (rogueImp != null && rogueImp.animationType != ModelImporterAnimationType.Human)
            {
                rogueImp.animationType = ModelImporterAnimationType.Human;
                rogueImp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                rogueImp.SaveAndReimport();
            }

            // Ensure Normal Map texture import type is set properly
            string normalPath = "Assets/Meshy_AI_Urban_Rogue_biped/Meshy_AI_Urban_Rogue_biped_texture_0_normal.png";
            TextureImporter normImp = AssetImporter.GetAtPath(normalPath) as TextureImporter;
            if (normImp != null && normImp.textureType != TextureImporterType.NormalMap)
            {
                normImp.textureType = TextureImporterType.NormalMap;
                normImp.SaveAndReimport();
            }

            string thiefAcPath = "Assets/Animations/ThiefAnimator.controller";
            AnimatorController thiefAc = AnimatorController.CreateAnimatorControllerAtPath(thiefAcPath);
            thiefAc.AddParameter("Speed", AnimatorControllerParameterType.Float);

            AnimationClip idleClip = breathingIdleClip != null
                ? breathingIdleClip
                : AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/Animations/CowboyIdle.anim");
            AnimatorStateMachine sm = thiefAc.layers[0].stateMachine;
            AnimatorState stRun = sm.AddState("Run");
            stRun.motion = slowRunClip != null ? slowRunClip : idleClip;
            stRun.speed = 1.25f;
            sm.defaultState = stRun;

            AnimatorState stIdle = sm.AddState("Idle");
            stIdle.motion = idleClip;
            AddFloatTransition(stRun, stIdle, "Speed", AnimatorConditionMode.Less, 0.2f, 0.15f);
            AddFloatTransition(stIdle, stRun, "Speed", AnimatorConditionMode.Greater, 0.25f, 0.12f);
            EditorUtility.SetDirty(thiefAc);

            GameObject sourceChar = AssetDatabase.LoadAssetAtPath<GameObject>(rogueFbxPath);
            if (sourceChar == null)
                sourceChar = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/PolygonFarm/Prefabs/Characters/SM_Chr_Farmer_Male_01.prefab");
            if (sourceChar == null) return null;

            GameObject temp = (GameObject)PrefabUtility.InstantiatePrefab(sourceChar);
            temp.name = "ConfiguredThief";

            // Auto-normalize height to ~1.82m human scale if Meshy exported differently
            Bounds combined = new Bounds(Vector3.zero, Vector3.zero);
            bool hasBounds = false;
            foreach (var r in temp.GetComponentsInChildren<Renderer>())
            {
                if (!hasBounds) { combined = r.bounds; hasBounds = true; }
                else combined.Encapsulate(r.bounds);
            }
            if (hasBounds && combined.size.y > 0.05f && (combined.size.y < 1.3f || combined.size.y > 2.3f))
            {
                float scaleFactor = 1.82f / combined.size.y;
                temp.transform.localScale = Vector3.one * scaleFactor;
            }

            Animator anim = temp.GetComponentInChildren<Animator>();
            if (anim == null) anim = temp.AddComponent<Animator>();
            anim.runtimeAnimatorController = thiefAc;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            // Create URP PBR material for Meshy Urban Rogue using its diffuse, normal & metallic textures
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material rogueMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Animations/UrbanRogueMat.mat");
            if (rogueMat == null)
            {
                rogueMat = new Material(urpLit);
                AssetDatabase.CreateAsset(rogueMat, "Assets/Animations/UrbanRogueMat.mat");
            }

            Texture2D albedo = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Meshy_AI_Urban_Rogue_biped/Meshy_AI_Urban_Rogue_biped_texture_0.png");
            Texture2D normal = AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath);
            Texture2D metallic = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Meshy_AI_Urban_Rogue_biped/Meshy_AI_Urban_Rogue_biped_texture_0_metallic.png");

            rogueMat.shader = urpLit;
            if (albedo != null)
            {
                rogueMat.SetTexture("_BaseMap", albedo);
                rogueMat.mainTexture = albedo;
            }
            rogueMat.SetColor("_BaseColor", Color.white);
            rogueMat.color = Color.white;
            if (normal != null)
                rogueMat.SetTexture("_BumpMap", normal);
            if (metallic != null)
                rogueMat.SetTexture("_MetallicGlossMap", metallic);
            rogueMat.SetFloat("_Smoothness", 0.35f);
            EditorUtility.SetDirty(rogueMat);

            foreach (var rend in temp.GetComponentsInChildren<Renderer>())
            {
                rend.sharedMaterial = rogueMat;
            }

            if (temp.GetComponent<ThiefController>() == null)
                temp.AddComponent<ThiefController>();

            string thiefPath = "Assets/Animations/ConfiguredThief.prefab";
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(temp, thiefPath);
            Object.DestroyImmediate(temp);
            return saved;
        }

        private static AnimationClip LoadClipFromFbx(string fbxPath)
        {
            Object[] assets = AssetDatabase.LoadAllAssetsAtPath(fbxPath);
            foreach (Object o in assets)
            {
                if (o is AnimationClip clip && !clip.name.StartsWith("__preview__"))
                    return clip;
            }
            return null;
        }

        // --- Build Lush, Detailed, Multi-Biome Farm Environment + Walk-In Multi-Room Farmhouse ---
        private static Renderer BuildFarmWorld(List<Light> nightLanterns, List<RegionBiomeRootEntry> regionBiomes)
        {
            GameObject worldRoot = new GameObject("FarmWorld");

            // Main Ground Plane
            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "FarmGround";
            ground.transform.SetParent(worldRoot.transform);
            ground.transform.position = Vector3.zero;
            ground.transform.localScale = new Vector3(28f, 1f, 28f);

            Renderer groundRend = ground.GetComponent<Renderer>();
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material groundMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Animations/FarmGroundMat.mat");
            if (groundMat == null)
            {
                groundMat = new Material(urpLit);
                Color grassCol = new Color(0.37f, 0.55f, 0.26f);
                groundMat.color = grassCol;
                if (groundMat.HasProperty("_BaseColor")) groundMat.SetColor("_BaseColor", grassCol);
                if (groundMat.HasProperty("_Smoothness")) groundMat.SetFloat("_Smoothness", 0.08f);
                AssetDatabase.CreateAsset(groundMat, "Assets/Animations/FarmGroundMat.mat");
            }
            groundRend.sharedMaterial = groundMat;

            // Sky Clouds (shared across regions)
            PlacePrefab("Assets/PolygonFarm/Prefabs/Generic/SM_Generic_Cloud_01.prefab", worldRoot.transform, new Vector3(-38f, 34f, 45f), Vector3.zero, Vector3.one * 1.4f, false);
            PlacePrefab("Assets/PolygonFarm/Prefabs/Generic/SM_Generic_Cloud_02.prefab", worldRoot.transform, new Vector3(42f, 38f, 55f), Vector3.zero, Vector3.one * 1.5f, false);
            PlacePrefab("Assets/PolygonFarm/Prefabs/Generic/SM_Generic_Cloud_03.prefab", worldRoot.transform, new Vector3(10f, 32f, -50f), Vector3.zero, Vector3.one * 1.3f, false);
            PlacePrefab("Assets/PolygonFarm/Prefabs/Generic/SM_Generic_Cloud_04.prefab", worldRoot.transform, new Vector3(-55f, 35f, -30f), Vector3.zero, Vector3.one * 1.3f, false);

            // Flush Dirt Roads connecting Region Gate -> Merchant/Market Plaza -> Paddock Entrance
            GameObject roadsRoot = new GameObject("FarmRoads");
            roadsRoot.transform.SetParent(worldRoot.transform);
            for (float z = -22f; z <= -14f; z += 4f)
            {
                PlacePrefab("Assets/PolygonFarm/Prefabs/Environments/SM_Env_Road_Dirt_Straight_01.prefab", roadsRoot.transform, new Vector3(0f, -0.06f, z), Vector3.zero, new Vector3(0.85f, 0.35f, 1f), false);
            }
            for (float x = -14f; x <= 14f; x += 4f)
            {
                if (Mathf.Abs(x) < 1f) continue;
                PlacePrefab("Assets/PolygonFarm/Prefabs/Environments/SM_Env_Road_Dirt_Straight_01.prefab", roadsRoot.transform, new Vector3(x, -0.06f, -13.5f), new Vector3(0f, 90f, 0f), new Vector3(0.85f, 0.35f, 1f), false);
            }

            // 1. REAL WALK-IN MULTI-ROOM FARMHOUSE right next to the Barn (with swinging Front Door, Living Room, Kitchen, swinging Bedroom Door & Bed!)
            BuildWalkableFarmhouse(worldRoot.transform);

            // 2. Core Farm Buildings & Courtyard Life (shared hub structures)
            PlacePrefab("Assets/PolygonFarm/Prefabs/Buildings/SM_Bld_Garage_01.prefab", worldRoot.transform, new Vector3(-29f, 0f, -2f), new Vector3(0f, 90f, 0f), Vector3.one, true);
            PlacePrefab("Assets/PolygonFarm/Prefabs/Buildings/SM_Bld_Greenhouse_01.prefab", worldRoot.transform, new Vector3(26f, 0f, -4f), new Vector3(0f, -90f, 0f), Vector3.one, true);
            PlacePrefab("Assets/PolygonFarm/Prefabs/Buildings/SM_Bld_Silo_Small_01.prefab", worldRoot.transform, new Vector3(11.5f, 0f, 21f), Vector3.zero, Vector3.one * 1.15f, true);
            PlacePrefab("Assets/PolygonFarm/Prefabs/Buildings/SM_Bld_Silo_Small_01.prefab", worldRoot.transform, new Vector3(16.5f, 0f, 20.5f), Vector3.zero, Vector3.one * 0.92f, true);
            PlacePrefab("Assets/PolygonFarm/Prefabs/Buildings/SM_Bld_WaterTower_01.prefab", worldRoot.transform, new Vector3(-14f, 0f, 23f), Vector3.zero, Vector3.one, true);
            PlacePrefab("Assets/PolygonFarm/Prefabs/Props/SM_Prop_Windmill_01.prefab", worldRoot.transform, new Vector3(25f, 0f, 15f), new Vector3(0f, -35f, 0f), Vector3.one, true);
            PlacePrefab("Assets/PolygonFarm/Prefabs/Buildings/SM_Bld_Shelter_01.prefab", worldRoot.transform, new Vector3(-25f, 0f, 2f), new Vector3(0f, 90f, 0f), Vector3.one, true);

            // Interactive Water Well right beside our Farmhouse front porch (+ secondary yard well also drinkable!)
            GameObject houseWell = PlacePrefab("Assets/PolygonFarm/Prefabs/Props/SM_Prop_Well_01.prefab", worldRoot.transform, new Vector3(-17.8f, 0f, 9.4f), new Vector3(0f, 25f, 0f), Vector3.one, true);
            if (houseWell != null)
            {
                houseWell.name = "Station_HouseWaterWell";
                var wSt = houseWell.AddComponent<InteractableStation>();
                wSt.stationType = StationType.WaterWell;
                wSt.promptKey = "prompt_water_well";
            }
            GameObject yardWell = PlacePrefab("Assets/PolygonFarm/Prefabs/Props/SM_Prop_Well_01.prefab", worldRoot.transform, new Vector3(-19.5f, 0f, -6f), Vector3.zero, Vector3.one, true);
            if (yardWell != null)
            {
                yardWell.name = "Station_YardWaterWell";
                var wSt2 = yardWell.AddComponent<InteractableStation>();
                wSt2.stationType = StationType.WaterWell;
                wSt2.promptKey = "prompt_water_well";
            }
            PlacePrefab("Assets/PolygonFarm/Prefabs/Props/SM_Prop_Chicken_Coop_01.prefab", worldRoot.transform, new Vector3(-22f, 0f, 21f), new Vector3(0f, 40f, 0f), Vector3.one, true);

            // Vehicles & Yard Props
            PlacePrefab("Assets/PolygonFarm/Prefabs/Vehicles/SM_Veh_Tractor_01.prefab", worldRoot.transform, new Vector3(-22f, 0f, -15f), new Vector3(0f, 45f, 0f), Vector3.one, true);
            PlacePrefab("Assets/PolygonFarm/Prefabs/Vehicles/SM_Veh_Pickup_01.prefab", worldRoot.transform, new Vector3(19f, 0f, -16f), new Vector3(0f, -35f, 0f), Vector3.one, true);
            PlacePrefab("Assets/PolygonFarm/Prefabs/Props/SM_Prop_Wheelbarrow_01.prefab", worldRoot.transform, new Vector3(-17.5f, 0f, -11.5f), new Vector3(0f, 30f, 0f), Vector3.one, true);
            PlacePrefab("Assets/PolygonFarm/Prefabs/Props/SM_Prop_Wood_Stack_01.prefab", worldRoot.transform, new Vector3(-18.2f, 0f, 16.5f), new Vector3(0f, 90f, 0f), Vector3.one, true);
            PlacePrefab("Assets/PolygonFarm/Prefabs/Props/SM_Prop_Barrel_01.prefab", worldRoot.transform, new Vector3(17.5f, 0f, 10f), Vector3.zero, Vector3.one, true);
            PlacePrefab("Assets/PolygonFarm/Prefabs/Props/SM_Prop_Barrel_02.prefab", worldRoot.transform, new Vector3(18.5f, 0f, 11.2f), new Vector3(0f, 40f, 0f), Vector3.one, true);
            PlacePrefab("Assets/PolygonFarm/Prefabs/Props/SM_Prop_Crate_01.prefab", worldRoot.transform, new Vector3(17.5f, 0f, 12.2f), new Vector3(0f, 15f, 0f), Vector3.one, true);
            PlacePrefab("Assets/PolygonFarm/Prefabs/Props/SM_Prop_Bench_01.prefab", worldRoot.transform, new Vector3(-14.5f, 0f, -12f), new Vector3(0f, 20f, 0f), Vector3.one, true);
            PlacePrefab("Assets/PolygonFarm/Prefabs/Props/SM_Prop_Bench_01.prefab", worldRoot.transform, new Vector3(14.5f, 0f, -12f), new Vector3(0f, -20f, 0f), Vector3.one, true);
            PlacePrefab("Assets/PolygonFarm/Prefabs/Props/SM_Prop_Horse_Jump_02.prefab", worldRoot.transform, new Vector3(22f, 0f, -11f), new Vector3(0f, 15f, 0f), Vector3.one, true);

            // Pasture Props tucked cleanly along back fence
            PlacePrefab("Assets/PolygonFarm/Prefabs/Props/SM_Prop_Trough_01.prefab", worldRoot.transform, new Vector3(-10f, 0f, 12.2f), Vector3.zero, Vector3.one, true);
            PlacePrefab("Assets/PolygonFarm/Prefabs/Props/SM_Prop_Trough_01.prefab", worldRoot.transform, new Vector3(10f, 0f, 12.2f), Vector3.zero, Vector3.one, true);
            PlacePrefab("Assets/PolygonFarm/Prefabs/Props/SM_Prop_Hay_Bale_Round_01.prefab", worldRoot.transform, new Vector3(-13.5f, 0f, 11.8f), new Vector3(0f, 25f, 0f), Vector3.one, true);
            PlacePrefab("Assets/PolygonFarm/Prefabs/Props/SM_Prop_Hay_Bale_Square_01.prefab", worldRoot.transform, new Vector3(13.5f, 0f, 11.8f), new Vector3(0f, -15f, 0f), Vector3.one, true);

            // 3. Interactive Apple Orchard (Harvestable Trees with visible red apples!)
            BuildInteractiveAppleOrchard(worldRoot.transform);

            // 4. 5 COMPLETELY DISTINCT REGION BIOMES & FENCE ARCHITECTURES (swapped dynamically on region travel!)
            BuildAllRegionEnvironments(worldRoot.transform, regionBiomes);

            // 5. Warm Farm Lanterns for Nighttime visibility
            BuildNightLanterns(worldRoot.transform, nightLanterns);

            return groundRend;
        }

        /// <summary>
        /// Builds a real, walkable, Z-fighting-free Multi-Room Farmhouse right beside the Barn & Paddock:
        /// - Exterior Porch + Steps + Hinged Front Door ([E] to swing open/close!)
        /// - Fully Furnished Living Room (Fireplace, Rug, Table, Chairs, Rocking Chair, Bench, Wall Art)
        /// - Fully Stocked Kitchen & Pantry (Counter, Pots, Crates, Grain Bags, Water Bucket, Barrels)
        /// - Private Bedroom behind a Hinged Interior Door ([E] to swing open/close!) with Bed, Lamp, Rug & Chair
        /// </summary>
        private static void BuildWalkableFarmhouse(Transform parent)
        {
            GameObject house = new GameObject("WalkableFarmhouse");
            house.transform.SetParent(parent);

            Material woodFloorMat = CreateOrLoadInteriorMaterial("Assets/Animations/InteriorWoodFloorMat.mat", new Color(0.45f, 0.29f, 0.17f), 0.16f);
            Material extWallMat = CreateOrLoadInteriorMaterial("Assets/Animations/FarmhouseExtWallMat.mat", new Color(0.86f, 0.80f, 0.69f), 0.08f);
            Material innerWallMat = CreateOrLoadInteriorMaterial("Assets/Animations/InteriorWallMat.mat", new Color(0.89f, 0.84f, 0.74f), 0.06f);
            Material beamMat = CreateOrLoadInteriorMaterial("Assets/Animations/InteriorBeamMat.mat", new Color(0.30f, 0.18f, 0.10f), 0.15f);
            Material roofMat = CreateOrLoadInteriorMaterial("Assets/Animations/FarmhouseRoofMat.mat", new Color(0.28f, 0.21f, 0.18f), 0.10f);
            Material rugMat = CreateOrLoadInteriorMaterial("Assets/Animations/InteriorRugMat.mat", new Color(0.64f, 0.18f, 0.16f), 0.04f);
            Material bedRugMat = CreateOrLoadInteriorMaterial("Assets/Animations/InteriorBedRugMat.mat", new Color(0.22f, 0.36f, 0.56f), 0.04f);
            Material doorMat = CreateOrLoadInteriorMaterial("Assets/Animations/InteriorDoorMat.mat", new Color(0.38f, 0.22f, 0.12f), 0.22f);
            Material stoneMat = CreateOrLoadInteriorMaterial("Assets/Animations/InteriorStoneMat.mat", new Color(0.46f, 0.45f, 0.43f), 0.08f);
            Material emberMat = CreateOrLoadInteriorMaterial("Assets/Animations/InteriorEmberMat.mat", new Color(1.0f, 0.42f, 0.10f), 0.2f, new Color(1.0f, 0.38f, 0.08f) * 2.2f);
            Material windowMat = CreateOrLoadInteriorMaterial("Assets/Animations/InteriorWindowMat.mat", new Color(0.82f, 0.92f, 1.0f), 0.6f, new Color(0.50f, 0.58f, 0.66f));
            Material artMat1 = CreateOrLoadInteriorMaterial("Assets/Animations/InteriorArt1Mat.mat", new Color(0.30f, 0.52f, 0.36f), 0.10f);
            Material artMat2 = CreateOrLoadInteriorMaterial("Assets/Animations/InteriorArt2Mat.mat", new Color(0.74f, 0.48f, 0.26f), 0.10f);

            // Floor slab: strictly raised above FarmGround (top surface y = 0.18m => ZERO Z-fighting!)
            float floorY = 0.18f;
            float wallH = 3.90f;
            float wallMidY = floorY + wallH * 0.5f; // 2.13

            CreateInteriorBox("HouseFloor", house.transform, new Vector3(-24.5f, floorY * 0.5f, 13.0f), new Vector3(9.0f, floorY, 11.0f), woodFloorMat, true);

            // Front Porch & Smooth Entry Steps (East side, facing the Paddock & Barn)
            CreateInteriorBox("FrontPorch", house.transform, new Vector3(-19.1f, floorY * 0.5f, 13.0f), new Vector3(1.8f, floorY, 4.6f), beamMat, true);
            CreateInteriorBox("PorchStep1", house.transform, new Vector3(-18.0f, 0.06f, 13.0f), new Vector3(0.4f, 0.12f, 2.4f), beamMat, true);
            CreateInteriorBox("PorchStep2", house.transform, new Vector3(-17.6f, 0.03f, 13.0f), new Vector3(0.4f, 0.06f, 2.4f), beamMat, true);
            CreateInteriorBox("PorchPillarSouth", house.transform, new Vector3(-18.35f, floorY + 1.85f, 10.9f), new Vector3(0.22f, 3.7f, 0.22f), beamMat, true);
            CreateInteriorBox("PorchPillarNorth", house.transform, new Vector3(-18.35f, floorY + 1.85f, 15.1f), new Vector3(0.22f, 3.7f, 0.22f), beamMat, true);
            CreateInteriorBox("PorchCanopy", house.transform, new Vector3(-19.0f, floorY + 3.80f, 13.0f), new Vector3(2.1f, 0.20f, 4.8f), roofMat, false);

            // 4 Exterior Walls (strictly non-overlapping at corners!)
            // West Wall: x = -28.88, z in [7.5, 18.5]
            CreateInteriorBox("WallWest", house.transform, new Vector3(-28.88f, wallMidY, 13.0f), new Vector3(0.24f, wallH, 11.0f), extWallMat, true);
            // North Wall: x in [-28.76, -20.24], z = 18.38
            CreateInteriorBox("WallNorth", house.transform, new Vector3(-24.5f, wallMidY, 18.38f), new Vector3(8.52f, wallH, 0.24f), extWallMat, true);
            // South Wall: x in [-28.76, -20.24], z = 7.62
            CreateInteriorBox("WallSouth", house.transform, new Vector3(-24.5f, wallMidY, 7.62f), new Vector3(8.52f, wallH, 0.24f), extWallMat, true);

            // East Front Wall with clean 1.80m Doorway (z in [12.10, 13.90], height 2.55m up to y = 2.73)
            CreateInteriorBox("WallEast_South", house.transform, new Vector3(-20.12f, wallMidY, 9.80f), new Vector3(0.24f, wallH, 4.60f), extWallMat, true);
            CreateInteriorBox("WallEast_North", house.transform, new Vector3(-20.12f, wallMidY, 16.20f), new Vector3(0.24f, wallH, 4.60f), extWallMat, true);
            CreateInteriorBox("WallEast_Header", house.transform, new Vector3(-20.12f, 3.405f, 13.0f), new Vector3(0.24f, 1.35f, 1.80f), extWallMat, true);

            // Front Swinging Hinged Door ([E] Kapıyı Aç / Kapat)
            CreateHingedDoor("HouseFrontDoor", house.transform,
                new Vector3(-20.12f, floorY, 12.14f),
                new Vector3(0f, 1.25f, 0.86f),
                new Vector3(0.10f, 2.50f, 1.72f),
                -100f, "prompt_door_open", "prompt_door_close", doorMat, beamMat);

            // Ceiling & Rustic Pitched Gable Roof + Chimney (cleanly above walls, zero overlap!)
            CreateInteriorBox("HouseCeiling", house.transform, new Vector3(-24.5f, floorY + wallH + 0.10f, 13.0f), new Vector3(9.1f, 0.20f, 11.1f), beamMat, true);

            GameObject roofSlopeW = CreateInteriorBox("RoofSlopeWest", house.transform, new Vector3(-27.0f, 5.10f, 13.0f), new Vector3(5.6f, 0.22f, 11.8f), roofMat, false);
            roofSlopeW.transform.rotation = Quaternion.Euler(0f, 0f, 24f);
            GameObject roofSlopeE = CreateInteriorBox("RoofSlopeEast", house.transform, new Vector3(-22.0f, 5.10f, 13.0f), new Vector3(5.6f, 0.22f, 11.8f), roofMat, false);
            roofSlopeE.transform.rotation = Quaternion.Euler(0f, 0f, -24f);
            CreateInteriorBox("RoofRidgeCap", house.transform, new Vector3(-24.5f, 6.22f, 13.0f), new Vector3(0.55f, 0.24f, 11.8f), beamMat, false);
            CreateInteriorBox("StoneChimney", house.transform, new Vector3(-22.4f, 5.45f, 8.25f), new Vector3(1.25f, 2.8f, 1.15f), stoneMat, false);

            // Interior Partition Walls separating YATAK ODASI (NW room: x in [-28.76, -24.76], z in [13.0, 18.26])
            CreateInteriorBox("BedroomWall_South", house.transform, new Vector3(-26.76f, wallMidY, 13.0f), new Vector3(4.0f, wallH, 0.20f), innerWallMat, true);
            // Bedroom East Wall with clean 1.60m Doorway (z in [14.20, 15.80], height 2.50m up to y = 2.68)
            CreateInteriorBox("BedroomWall_EastSouth", house.transform, new Vector3(-24.66f, wallMidY, 13.60f), new Vector3(0.20f, wallH, 1.20f), innerWallMat, true);
            CreateInteriorBox("BedroomWall_EastNorth", house.transform, new Vector3(-24.66f, wallMidY, 17.03f), new Vector3(0.20f, wallH, 2.46f), innerWallMat, true);
            CreateInteriorBox("BedroomWall_EastHeader", house.transform, new Vector3(-24.66f, 3.38f, 15.0f), new Vector3(0.20f, 1.40f, 1.60f), innerWallMat, true);

            // Bedroom Swinging Hinged Door ([E] Yatak Odası Kapısını Aç / Kapat)
            CreateHingedDoor("BedroomDoor", house.transform,
                new Vector3(-24.66f, floorY, 14.24f),
                new Vector3(0f, 1.23f, 0.76f),
                new Vector3(0.09f, 2.46f, 1.52f),
                100f, "prompt_bedroom_door_open", "prompt_bedroom_door_close", doorMat, beamMat);

            // Glowing Rustic Windows (offset cleanly off wall faces => zero Z-fighting!)
            CreateWallWindow("WindowLivingNorth", house.transform, new Vector3(-22.4f, 2.25f, 18.20f), new Vector3(1.9f, 1.25f, 0.08f), beamMat, windowMat);
            CreateWallWindow("WindowBedroomNorth", house.transform, new Vector3(-26.8f, 2.25f, 18.20f), new Vector3(1.7f, 1.20f, 0.08f), beamMat, windowMat);
            CreateWallWindow("WindowFrontSouth", house.transform, new Vector3(-19.94f, 2.25f, 9.8f), new Vector3(0.08f, 1.25f, 1.8f), beamMat, windowMat);
            CreateWallWindow("WindowFrontNorth", house.transform, new Vector3(-19.94f, 2.25f, 16.2f), new Vector3(0.08f, 1.25f, 1.8f), beamMat, windowMat);

            // ================= ROOM 1: OTURMA ODASI (LIVING ROOM) =================
            // Crimson Rug (bottom at y = 0.19 => 1cm cleanly above floor y = 0.18!)
            CreateInteriorBox("LivingRoomRug", house.transform, new Vector3(-22.4f, floorY + 0.025f, 13.0f), new Vector3(3.2f, 0.03f, 4.4f), rugMat, false);

            // Cozy Stone Fireplace against South Wall
            CreateInteriorBox("FireplaceBase", house.transform, new Vector3(-22.4f, floorY + 0.85f, 8.20f), new Vector3(2.1f, 1.7f, 0.85f), stoneMat, true);
            CreateInteriorBox("FireplaceMantel", house.transform, new Vector3(-22.4f, floorY + 1.78f, 8.26f), new Vector3(2.35f, 0.16f, 0.96f), beamMat, false);
            CreateInteriorBox("FireplaceEmbers", house.transform, new Vector3(-22.4f, floorY + 0.28f, 8.64f), new Vector3(1.1f, 0.32f, 0.18f), emberMat, false);

            // Dining Table, Chairs, Rocking Chair, Bench & Wall Art
            PlacePrefab("Assets/PolygonFarm/Prefabs/Props/SM_Prop_Table_01.prefab", house.transform, new Vector3(-22.2f, floorY, 15.8f), Vector3.zero, Vector3.one, true);
            PlacePrefab("Assets/PolygonFarm/Prefabs/Props/SM_Prop_Chair_01.prefab", house.transform, new Vector3(-23.3f, floorY, 15.8f), new Vector3(0f, 90f, 0f), Vector3.one, true);
            PlacePrefab("Assets/PolygonFarm/Prefabs/Props/SM_Prop_Chair_01.prefab", house.transform, new Vector3(-21.1f, floorY, 15.8f), new Vector3(0f, -90f, 0f), Vector3.one, true);
            PlacePrefab("Assets/PolygonFarm/Prefabs/Props/SM_Prop_Pot_01.prefab", house.transform, new Vector3(-22.2f, floorY + 0.86f, 15.8f), Vector3.zero, Vector3.one * 1.15f, false);
            PlacePrefab("Assets/PolygonFarm/Prefabs/Props/SM_Prop_Chair_Rocking_01.prefab", house.transform, new Vector3(-23.6f, floorY, 10.2f), new Vector3(0f, 150f, 0f), Vector3.one, true);
            PlacePrefab("Assets/PolygonFarm/Prefabs/Props/SM_Prop_Bench_01.prefab", house.transform, new Vector3(-21.2f, floorY, 10.3f), new Vector3(0f, -155f, 0f), Vector3.one, true);
            PlacePrefab("Assets/PolygonFarm/Prefabs/Props/SM_Prop_Crate_01.prefab", house.transform, new Vector3(-20.8f, floorY, 17.5f), new Vector3(0f, -15f, 0f), Vector3.one, true);
            PlacePrefab("Assets/PolygonFarm/Prefabs/Props/SM_Prop_Barrel_01.prefab", house.transform, new Vector3(-20.8f, floorY, 8.5f), Vector3.zero, Vector3.one, true);

            // Framed Wall Painting (protruding cleanly from Bedroom partition wall into Living Room)
            CreateInteriorBox("LivingArtFrame", house.transform, new Vector3(-24.51f, 2.35f, 17.0f), new Vector3(0.06f, 0.95f, 1.35f), beamMat, false);
            CreateInteriorBox("LivingArtCanvas", house.transform, new Vector3(-24.47f, 2.35f, 17.0f), new Vector3(0.03f, 0.78f, 1.18f), artMat1, false);

            // ================= ROOM 2: MUTFAK & KİLER (KITCHEN & PANTRY) =================
            PlacePrefab("Assets/PolygonFarm/Prefabs/Props/SM_Prop_Table_02.prefab", house.transform, new Vector3(-27.6f, floorY, 9.6f), new Vector3(0f, 90f, 0f), Vector3.one, true);
            PlacePrefab("Assets/PolygonFarm/Prefabs/Props/SM_Prop_Pot_02.prefab", house.transform, new Vector3(-27.6f, floorY + 0.86f, 9.2f), Vector3.zero, Vector3.one * 1.15f, false);
            PlacePrefab("Assets/PolygonFarm/Prefabs/Props/SM_Prop_Pot_01.prefab", house.transform, new Vector3(-27.6f, floorY + 0.86f, 10.1f), new Vector3(0f, 40f, 0f), Vector3.one, false);
            PlacePrefab("Assets/PolygonFarm/Prefabs/Plants/SM_Prop_Box_Apple_01.prefab", house.transform, new Vector3(-27.9f, floorY, 11.7f), new Vector3(0f, 80f, 0f), Vector3.one, true);
            PlacePrefab("Assets/PolygonFarm/Prefabs/Plants/SM_Prop_Box_Carrot_01.prefab", house.transform, new Vector3(-26.3f, floorY, 8.4f), new Vector3(0f, 15f, 0f), Vector3.one, true);
            PlacePrefab("Assets/PolygonFarm/Prefabs/Props/SM_Prop_GrainBag_Open_01.prefab", house.transform, new Vector3(-25.4f, floorY, 8.5f), new Vector3(0f, -20f, 0f), Vector3.one, true);
            PlacePrefab("Assets/PolygonFarm/Prefabs/Props/SM_Prop_Barrel_02.prefab", house.transform, new Vector3(-28.0f, floorY, 8.3f), Vector3.zero, Vector3.one, true);
            PlacePrefab("Assets/PolygonFarm/Prefabs/Props/SM_Prop_Tool_Bucket_01.prefab", house.transform, new Vector3(-26.1f, floorY, 12.1f), Vector3.zero, Vector3.one * 1.35f, false);
            CreateInteriorBox("KitchenShelf", house.transform, new Vector3(-28.58f, 2.15f, 10.0f), new Vector3(0.32f, 0.08f, 2.4f), beamMat, false);

            // ================= ROOM 3: YATAK ODASI (PRIVATE BEDROOM BEHIND BEDROOM DOOR) =================
            CreateInteriorBox("BedroomRug", house.transform, new Vector3(-26.6f, floorY + 0.025f, 15.6f), new Vector3(2.8f, 0.03f, 3.2f), bedRugMat, false);

            // Real Interactive Bed inside Bedroom ([E] Yatağa Yat ve Uyu)
            GameObject bed = PlacePrefab("Assets/PolygonFarm/Prefabs/Props/SM_Prop_Bed_01.prefab",
                house.transform, new Vector3(-27.35f, floorY, 16.55f), new Vector3(0f, 90f, 0f), Vector3.one * 1.15f, true);
            if (bed != null)
            {
                bed.name = "Station_FarmhouseBed";
                var bedSt = bed.AddComponent<InteractableStation>();
                bedSt.stationType = StationType.Bed;
                bedSt.promptKey = "prompt_bed_sleep";
            }

            PlacePrefab("Assets/PolygonFarm/Prefabs/Props/SM_Prop_Barrel_01.prefab", house.transform, new Vector3(-28.1f, floorY, 14.3f), Vector3.zero, Vector3.one * 0.85f, true);
            PlacePrefab("Assets/PolygonFarm/Prefabs/Props/SM_Prop_Chair_01.prefab", house.transform, new Vector3(-25.6f, floorY, 17.3f), new Vector3(0f, -140f, 0f), Vector3.one, true);
            PlacePrefab("Assets/PolygonFarm/Prefabs/Props/SM_Prop_Crate_01.prefab", house.transform, new Vector3(-27.9f, floorY, 13.7f), new Vector3(0f, 12f, 0f), Vector3.one * 0.85f, true);
            CreateInteriorBox("BedroomArtFrame", house.transform, new Vector3(-28.70f, 2.30f, 15.3f), new Vector3(0.06f, 0.85f, 1.20f), beamMat, false);
            CreateInteriorBox("BedroomArtCanvas", house.transform, new Vector3(-28.66f, 2.30f, 15.3f), new Vector3(0.03f, 0.70f, 1.04f), artMat2, false);

            // Warm Always-On Interior Lights (Living Room, Fireplace, Kitchen, Bedroom, Porch)
            AddIndoorLight("LivingRoomLight", house.transform, new Vector3(-22.4f, 3.65f, 13.5f), new Color(1.0f, 0.86f, 0.62f), 11f, 2.6f);
            AddIndoorLight("FireplaceGlow", house.transform, new Vector3(-22.4f, 0.95f, 9.1f), new Color(1.0f, 0.52f, 0.18f), 7.5f, 2.2f);
            AddIndoorLight("KitchenLight", house.transform, new Vector3(-26.8f, 3.55f, 10.2f), new Color(1.0f, 0.88f, 0.68f), 8.5f, 2.0f);
            AddIndoorLight("BedroomLampLight", house.transform, new Vector3(-26.8f, 3.45f, 15.6f), new Color(1.0f, 0.80f, 0.50f), 8.5f, 2.2f);
            AddIndoorLight("PorchLight", house.transform, new Vector3(-18.8f, 3.45f, 13.0f), new Color(1.0f, 0.84f, 0.52f), 8.0f, 1.6f);
        }

        private static void CreateHingedDoor(string name, Transform parent, Vector3 hingeWorldPos, Vector3 leafLocalCenter, Vector3 leafSize,
            float openAngleY, string openPromptKey, string closePromptKey, Material doorMat, Material handleMat)
        {
            GameObject pivot = new GameObject(name + "_Pivot");
            pivot.transform.SetParent(parent);
            pivot.transform.position = hingeWorldPos;
            pivot.transform.rotation = Quaternion.identity;

            GameObject leaf = GameObject.CreatePrimitive(PrimitiveType.Cube);
            leaf.name = name + "_Leaf";
            leaf.transform.SetParent(pivot.transform, false);
            leaf.transform.localPosition = leafLocalCenter;
            leaf.transform.localScale = leafSize;
            var rend = leaf.GetComponent<Renderer>();
            if (rend != null && doorMat != null) rend.sharedMaterial = doorMat;

            // Small brass/wood doorknob on both sides (cleanly offset from leaf faces!)
            GameObject knob = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            knob.name = "DoorKnob";
            Object.DestroyImmediate(knob.GetComponent<Collider>());
            knob.transform.SetParent(pivot.transform, false);
            knob.transform.localPosition = new Vector3(0f, leafLocalCenter.y - 0.12f, leafLocalCenter.z * 1.65f);
            knob.transform.localScale = new Vector3(0.22f, 0.12f, 0.12f);
            var kRend = knob.GetComponent<Renderer>();
            if (kRend != null && handleMat != null) kRend.sharedMaterial = handleMat;

            DoorInteractable doorComp = leaf.AddComponent<DoorInteractable>();
            doorComp.doorPivot = pivot.transform;
            doorComp.openAngleY = openAngleY;
            doorComp.openPromptKey = openPromptKey;
            doorComp.closePromptKey = closePromptKey;
        }

        private static void CreateWallWindow(string name, Transform parent, Vector3 centerPos, Vector3 glassSize, Material frameMat, Material glassMat)
        {
            Vector3 frameSize = new Vector3(
                glassSize.x > 0.2f ? glassSize.x + 0.18f : glassSize.x,
                glassSize.y + 0.18f,
                glassSize.z > 0.2f ? glassSize.z + 0.18f : glassSize.z
            );
            CreateInteriorBox(name + "_Frame", parent, centerPos, frameSize, frameMat, false);
            Vector3 glassOffset = glassSize.x <= 0.2f ? new Vector3(0.03f, 0f, 0f) : new Vector3(0f, 0f, -0.03f);
            CreateInteriorBox(name + "_Glass", parent, centerPos + glassOffset, glassSize, glassMat, false);
        }

        private static void AddIndoorLight(string name, Transform parent, Vector3 pos, Color col, float range, float intensity)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent);
            go.transform.position = pos;
            Light l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = col;
            l.range = range;
            l.intensity = intensity;
        }

        // --- 5 COMPLETELY DISTINCT REGION BIOMES, FENCE ARCHITECTURES & LANDSCAPES ---
        private static void BuildAllRegionEnvironments(Transform worldRoot, List<RegionBiomeRootEntry> outEntries)
        {
            outEntries.Add(BuildRegionEnv_StarterFarm(worldRoot));
            outEntries.Add(BuildRegionEnv_Highlands(worldRoot));
            outEntries.Add(BuildRegionEnv_DeepForest(worldRoot));
            outEntries.Add(BuildRegionEnv_HiddenOasis(worldRoot));
            outEntries.Add(BuildRegionEnv_LegendSummit(worldRoot));
        }

        private static RegionBiomeRootEntry BuildRegionEnv_StarterFarm(Transform worldRoot)
        {
            GameObject root = new GameObject("RegionEnv_region_starter_farm");
            root.transform.SetParent(worldRoot);

            // Classic Wooden Ranch Fences
            BuildPastureFencesWithPrefabs(root.transform,
                "Assets/PolygonFarm/Prefabs/Props/SM_Prop_Fence_Wood_01.prefab",
                "Assets/PolygonFarm/Prefabs/Props/SM_Prop_Fence_Wood_Pole_01.prefab");

            // Lush Green Mountains & Rolling Hills
            PlacePrefab("Assets/PolygonFarm/Prefabs/Generic/SM_Generic_Mountains_Grass_01.prefab", root.transform, new Vector3(0f, -1f, 75f), Vector3.zero, new Vector3(1.8f, 1.5f, 1.8f), false);
            PlacePrefab("Assets/PolygonFarm/Prefabs/Generic/SM_Generic_Mountains_Grass_02.prefab", root.transform, new Vector3(-68f, -1f, 52f), new Vector3(0f, -45f, 0f), new Vector3(1.6f, 1.4f, 1.6f), false);
            PlacePrefab("Assets/PolygonFarm/Prefabs/Generic/SM_Generic_Mountains_Grass_02.prefab", root.transform, new Vector3(68f, -1f, 52f), new Vector3(0f, 45f, 0f), new Vector3(1.6f, 1.4f, 1.6f), false);
            PlacePrefab("Assets/PolygonFarm/Prefabs/Generic/SM_Generic_Ground_Hill_01.prefab", root.transform, new Vector3(-52f, -0.5f, 36f), new Vector3(0f, 20f, 0f), new Vector3(2.2f, 1.6f, 2.2f), false);
            PlacePrefab("Assets/PolygonFarm/Prefabs/Generic/SM_Generic_Ground_Hill_02.prefab", root.transform, new Vector3(52f, -0.5f, 36f), new Vector3(0f, -25f, 0f), new Vector3(2.2f, 1.6f, 2.2f), false);

            // Scenic Pond & Gardens
            PlacePrefab("Assets/PolygonFarm/Prefabs/Environments/SM_Env_Pond_01.prefab", root.transform, new Vector3(29f, 0.02f, -18f), Vector3.zero, new Vector3(1.4f, 1f, 1.4f), false);
            PlacePrefab("Assets/PolygonFarm/Prefabs/Environments/SM_Env_Reeds_01.prefab", root.transform, new Vector3(25.5f, 0f, -16f), Vector3.zero, Vector3.one * 1.2f, false);
            PlacePrefab("Assets/PolygonFarm/Prefabs/Environments/SM_Env_Lillypads_01.prefab", root.transform, new Vector3(28.5f, 0.05f, -18f), Vector3.zero, Vector3.one * 1.2f, false);
            for (int r = 0; r < 3; r++)
            {
                PlacePrefab("Assets/PolygonFarm/Prefabs/Environments/SM_Env_Vege_Rows_01.prefab", root.transform, new Vector3(24f + r * 3.5f, 0f, 2f), Vector3.zero, Vector3.one, false);
                PlacePrefab("Assets/PolygonFarm/Prefabs/Plants/SM_Prop_Plant_Wheat_Optimised_01.prefab", root.transform, new Vector3(-28f - r * 3.2f, 0f, -13f), Vector3.zero, Vector3.one, false);
            }
            PlacePrefab("Assets/PolygonFarm/Prefabs/Props/SM_Prop_Scarecrow_01.prefab", root.transform, new Vector3(-31f, 0f, -15f), new Vector3(0f, 55f, 0f), Vector3.one, true);
            PlacePrefab("Assets/PolygonFarm/Prefabs/Plants/SM_Prop_Sunflower_01.prefab", root.transform, new Vector3(21f, 0f, 0f), Vector3.zero, Vector3.one * 1.2f, false);

            BuildLushForestAndFoliage(root.transform);
            root.SetActive(true);
            return new RegionBiomeRootEntry { regionId = "region_starter_farm", rootObject = root };
        }

        private static RegionBiomeRootEntry BuildRegionEnv_Highlands(Transform worldRoot)
        {
            GameObject root = new GameObject("RegionEnv_region_highlands");
            root.transform.SetParent(worldRoot);

            // Distinct Highland Wire & Post Pasture Fences!
            BuildPastureFencesWithPrefabs(root.transform,
                "Assets/PolygonFarm/Prefabs/Props/SM_Prop_Fence_Wire_01.prefab",
                "Assets/PolygonFarm/Prefabs/Props/SM_Prop_Fence_Wire_Pole_01.prefab");

            // Sweeping Highland Ridges & Craggy Hills surrounding the valley
            for (int i = 0; i < 10; i++)
            {
                float ang = (i / 10f) * Mathf.PI * 2f;
                float r = 52f + (i % 2) * 10f;
                string hillPath = (i % 3 == 0) ? "Assets/PolygonFarm/Prefabs/Generic/SM_Generic_Ground_Hill_01.prefab"
                    : (i % 3 == 1 ? "Assets/PolygonFarm/Prefabs/Generic/SM_Generic_Ground_Hill_02.prefab"
                                  : "Assets/PolygonFarm/Prefabs/Generic/SM_Generic_Ground_Hill_03.prefab");
                PlacePrefab(hillPath, root.transform, new Vector3(Mathf.Cos(ang) * r, -0.6f, Mathf.Sin(ang) * r), new Vector3(0f, i * 36f, 0f), new Vector3(2.4f, 2.0f, 2.4f), false);
            }

            // Rocky Highland Outcrops & Sparse Hardy Trees
            string[] rocks =
            {
                "Assets/PolygonFarm/Prefabs/Generic/SM_Generic_Small_Rocks_01.prefab",
                "Assets/PolygonFarm/Prefabs/Generic/SM_Generic_Small_Rocks_02.prefab",
                "Assets/PolygonFarm/Prefabs/Generic/SM_Generic_Small_Rocks_03.prefab",
                "Assets/PolygonFarm/Prefabs/Generic/SM_Generic_Small_Rocks_04.prefab",
                "Assets/PolygonFarm/Prefabs/Generic/SM_Generic_Small_Rocks_05.prefab"
            };
            for (int i = 0; i < 32; i++)
            {
                float ang = (i / 32f) * Mathf.PI * 2f;
                float rad = 24f + (i % 4) * 5.5f;
                float x = Mathf.Cos(ang) * rad;
                float z = Mathf.Sin(ang) * rad;
                if (z < -11f && Mathf.Abs(x) < 8f) continue;
                if (x < -17f && z > 6f && z < 21f) continue;
                PlacePrefab(rocks[i % rocks.Length], root.transform, new Vector3(x, 0f, z), new Vector3(0f, i * 47f, 0f), Vector3.one * (1.8f + (i % 3) * 0.7f), true);
                if (i % 3 == 0)
                {
                    PlacePrefab("Assets/PolygonFarm/Prefabs/Generic/SM_Generic_Tree_03.prefab", root.transform, new Vector3(x * 1.2f, 0f, z * 1.2f), new Vector3(0f, i * 31f, 0f), Vector3.one * 1.1f, false);
                }
            }

            root.SetActive(false);
            return new RegionBiomeRootEntry { regionId = "region_highlands", rootObject = root };
        }

        private static RegionBiomeRootEntry BuildRegionEnv_DeepForest(Transform worldRoot)
        {
            GameObject root = new GameObject("RegionEnv_region_deep_forest");
            root.transform.SetParent(worldRoot);

            // Rustic Round-Log Bark Forest Fences!
            BuildPastureFencesWithPrefabs(root.transform,
                "Assets/PolygonFarm/Prefabs/Props/SM_Prop_Fence_Wood_Round_01.prefab",
                "Assets/PolygonFarm/Prefabs/Props/SM_Prop_Fence_Wood_Round_Pole_01.prefab");

            // Dense Towering Ancient Forest closing right around the clearing!
            string[] forestTrees =
            {
                "Assets/PolygonFarm/Prefabs/Environments/SM_Env_Tree_Large_01.prefab",
                "Assets/PolygonFarm/Prefabs/Generic/SM_Generic_Tree_Patch_01.prefab",
                "Assets/PolygonFarm/Prefabs/Generic/SM_Generic_Tree_Patch_02.prefab",
                "Assets/PolygonFarm/Prefabs/Generic/SM_Generic_Tree_01.prefab",
                "Assets/PolygonFarm/Prefabs/Generic/SM_Generic_Tree_04.prefab"
            };
            string[] stumps =
            {
                "Assets/PolygonFarm/Prefabs/Environments/SM_Env_Tree_Stump_01.prefab",
                "Assets/PolygonFarm/Prefabs/Environments/SM_Env_Tree_Stump_02.prefab",
                "Assets/PolygonFarm/Prefabs/Environments/SM_Env_Tree_Stump_03.prefab"
            };

            for (int i = 0; i < 48; i++)
            {
                float ang = (i / 48f) * Mathf.PI * 2f;
                float rad = 24f + (i % 4) * 5.2f;
                float x = Mathf.Cos(ang) * rad;
                float z = Mathf.Sin(ang) * rad;
                if (z < -12f && Mathf.Abs(x) < 8.5f) continue;
                if (x < -17f && z > 6f && z < 21f) continue;
                PlacePrefab(forestTrees[i % forestTrees.Length], root.transform, new Vector3(x, 0f, z), new Vector3(0f, i * 43f, 0f), Vector3.one * (1.25f + (i % 3) * 0.25f), false);
                if (i % 4 == 0)
                {
                    PlacePrefab(stumps[i % stumps.Length], root.transform, new Vector3(x * 0.85f, 0f, z * 0.85f), new Vector3(0f, i * 60f, 0f), Vector3.one * 1.3f, true);
                }
            }

            root.SetActive(false);
            return new RegionBiomeRootEntry { regionId = "region_deep_forest", rootObject = root };
        }

        private static RegionBiomeRootEntry BuildRegionEnv_HiddenOasis(Transform worldRoot)
        {
            GameObject root = new GameObject("RegionEnv_region_hidden_oasis");
            root.transform.SetParent(worldRoot);

            // Sun-Bleached Painted Desert Fences!
            BuildPastureFencesWithPrefabs(root.transform,
                "Assets/PolygonFarm/Prefabs/Props/SM_Prop_Fence_Painted_01.prefab",
                "Assets/PolygonFarm/Prefabs/Props/SM_Prop_Fence_Painted_Pole_01.prefab");

            // Lush Emerald Desert Oasis Water Pool right beside the East paddock!
            PlacePrefab("Assets/PolygonFarm/Prefabs/Environments/SM_Env_Pond_01.prefab", root.transform, new Vector3(24f, 0.04f, 4f), Vector3.zero, new Vector3(2.2f, 1.0f, 2.2f), false);
            PlacePrefab("Assets/PolygonFarm/Prefabs/Environments/SM_Env_Reeds_01.prefab", root.transform, new Vector3(20.5f, 0f, 2.5f), Vector3.zero, Vector3.one * 1.5f, false);
            PlacePrefab("Assets/PolygonFarm/Prefabs/Environments/SM_Env_Reeds_02.prefab", root.transform, new Vector3(27.5f, 0f, 6.0f), new Vector3(0f, 70f, 0f), Vector3.one * 1.5f, false);
            PlacePrefab("Assets/PolygonFarm/Prefabs/Environments/SM_Env_Lillypads_01.prefab", root.transform, new Vector3(24f, 0.07f, 4f), Vector3.zero, Vector3.one * 1.6f, false);
            PlacePrefab("Assets/PolygonFarm/Prefabs/Environments/SM_Env_Tree_Lemon_Grown_01.prefab", root.transform, new Vector3(20f, 0f, 8f), Vector3.zero, Vector3.one * 1.25f, true);
            PlacePrefab("Assets/PolygonFarm/Prefabs/Environments/SM_Env_Tree_Orange_Grown_01.prefab", root.transform, new Vector3(28f, 0f, 0f), new Vector3(0f, 60f, 0f), Vector3.one * 1.25f, true);

            // Desert Mesa Cliffs, Sandstone Boulders & Deadwood Trees
            Material sandMat = CreateOrLoadInteriorMaterial("Assets/Animations/DesertSandDuneMat.mat", new Color(0.86f, 0.71f, 0.41f), 0.05f);
            for (int i = 0; i < 10; i++)
            {
                float ang = (i / 10f) * Mathf.PI * 2f;
                float rad = 56f + (i % 2) * 8f;
                GameObject dune = PlacePrefab("Assets/PolygonFarm/Prefabs/Generic/SM_Generic_Mountains_Soft_01.prefab", root.transform,
                    new Vector3(Mathf.Cos(ang) * rad, -1.2f, Mathf.Sin(ang) * rad), new Vector3(0f, i * 36f, 0f), new Vector3(1.8f, 1.3f, 1.8f), false);
                if (dune != null)
                {
                    foreach (var r in dune.GetComponentsInChildren<Renderer>()) r.sharedMaterial = sandMat;
                }
            }
            for (int i = 0; i < 24; i++)
            {
                float ang = (i / 24f) * Mathf.PI * 2f;
                float rad = 28f + (i % 3) * 6f;
                float x = Mathf.Cos(ang) * rad;
                float z = Mathf.Sin(ang) * rad;
                if (z < -11f && Mathf.Abs(x) < 8f) continue;
                if (x < -17f && z > 6f && z < 21f) continue;
                if (i % 3 == 0)
                    PlacePrefab("Assets/PolygonFarm/Prefabs/Generic/SM_Generic_TreeDead_01.prefab", root.transform, new Vector3(x, 0f, z), new Vector3(0f, i * 52f, 0f), Vector3.one * 1.2f, true);
                else
                    PlacePrefab("Assets/PolygonFarm/Prefabs/Generic/SM_Generic_Small_Rocks_04.prefab", root.transform, new Vector3(x, 0f, z), new Vector3(0f, i * 41f, 0f), Vector3.one * 2.2f, true);
            }

            root.SetActive(false);
            return new RegionBiomeRootEntry { regionId = "region_hidden_oasis", rootObject = root };
        }

        private static RegionBiomeRootEntry BuildRegionEnv_LegendSummit(Transform worldRoot)
        {
            GameObject root = new GameObject("RegionEnv_region_legend_summit");
            root.transform.SetParent(worldRoot);

            // Grand Royal Spiked Alpine Fences!
            BuildPastureFencesWithPrefabs(root.transform,
                "Assets/PolygonFarm/Prefabs/Props/SM_Prop_Fence_Fancy_01.prefab",
                "Assets/PolygonFarm/Prefabs/Props/SM_Prop_Fence_Fancy_Pole_Spike_01.prefab");

            // Towering Snow-Capped Alpine Peaks encircling the Legend Summit!
            for (int i = 0; i < 8; i++)
            {
                float ang = (i / 8f) * Mathf.PI * 2f;
                float rad = 64f;
                PlacePrefab("Assets/PolygonFarm/Prefabs/Generic/SM_Generic_Mountains_Snow_01.prefab", root.transform,
                    new Vector3(Mathf.Cos(ang) * rad, -2f, Mathf.Sin(ang) * rad), new Vector3(0f, ang * Mathf.Rad2Deg + 90f, 0f), new Vector3(1.8f, 1.9f, 1.8f), false);
            }

            // Frosted Icy Boulders & Snow-Dusted Pines
            Material iceMat = CreateOrLoadInteriorMaterial("Assets/Animations/SummitIceRockMat.mat", new Color(0.76f, 0.88f, 0.98f), 0.55f);
            for (int i = 0; i < 28; i++)
            {
                float ang = (i / 28f) * Mathf.PI * 2f;
                float rad = 26f + (i % 4) * 5f;
                float x = Mathf.Cos(ang) * rad;
                float z = Mathf.Sin(ang) * rad;
                if (z < -11f && Mathf.Abs(x) < 8f) continue;
                if (x < -17f && z > 6f && z < 21f) continue;
                GameObject rock = PlacePrefab("Assets/PolygonFarm/Prefabs/Generic/SM_Generic_Small_Rocks_05.prefab", root.transform,
                    new Vector3(x, 0f, z), new Vector3(0f, i * 37f, 0f), Vector3.one * (2.0f + (i % 3) * 0.7f), true);
                if (rock != null && i % 2 == 0)
                {
                    foreach (var r in rock.GetComponentsInChildren<Renderer>()) r.sharedMaterial = iceMat;
                }
                if (i % 3 == 0)
                {
                    PlacePrefab("Assets/PolygonFarm/Prefabs/Generic/SM_Generic_Tree_02.prefab", root.transform, new Vector3(x * 1.15f, 0f, z * 1.15f), new Vector3(0f, i * 29f, 0f), Vector3.one * 1.15f, false);
                }
            }

            root.SetActive(false);
            return new RegionBiomeRootEntry { regionId = "region_legend_summit", rootObject = root };
        }

        private static void BuildPastureFencesWithPrefabs(Transform parent, string fencePath, string polePath)
        {
            GameObject fenceRoot = new GameObject("PastureFences");
            fenceRoot.transform.SetParent(parent);

            GameObject fencePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(fencePath)
                ?? AssetDatabase.LoadAssetAtPath<GameObject>("Assets/PolygonFarm/Prefabs/Props/SM_Prop_Fence_Wood_01.prefab");
            GameObject polePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(polePath)
                ?? AssetDatabase.LoadAssetAtPath<GameObject>("Assets/PolygonFarm/Prefabs/Props/SM_Prop_Fence_Wood_Pole_01.prefab");
            if (fencePrefab == null) return;

            BuildConnectedFenceLine(fenceRoot.transform, new Vector3(-16f, 0f, -10f), new Vector3(-16f, 0f, 14f), fencePrefab, polePrefab);
            BuildConnectedFenceLine(fenceRoot.transform, new Vector3(16f, 0f, -10f), new Vector3(16f, 0f, 14f), fencePrefab, polePrefab);
            BuildConnectedFenceLine(fenceRoot.transform, new Vector3(-16f, 0f, 14f), new Vector3(-5.2f, 0f, 14f), fencePrefab, polePrefab);
            BuildConnectedFenceLine(fenceRoot.transform, new Vector3(5.2f, 0f, 14f), new Vector3(16f, 0f, 14f), fencePrefab, polePrefab);
            BuildConnectedFenceLine(fenceRoot.transform, new Vector3(-16f, 0f, -10f), new Vector3(-3.2f, 0f, -10f), fencePrefab, polePrefab);
            BuildConnectedFenceLine(fenceRoot.transform, new Vector3(3.2f, 0f, -10f), new Vector3(16f, 0f, -10f), fencePrefab, polePrefab);
        }

        private static GameObject CreateInteriorBox(string name, Transform parent, Vector3 worldPos, Vector3 scale, Material mat, bool keepCollider)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent);
            go.transform.position = worldPos;
            go.transform.localScale = scale;
            if (!keepCollider)
            {
                var col = go.GetComponent<Collider>();
                if (col != null) Object.DestroyImmediate(col);
            }
            var rend = go.GetComponent<Renderer>();
            if (rend != null && mat != null) rend.sharedMaterial = mat;
            return go;
        }

        private static Material CreateOrLoadInteriorMaterial(string path, Color col, float smoothness, Color? emission = null)
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            bool created = false;
            if (mat == null)
            {
                mat = new Material(urpLit);
                AssetDatabase.CreateAsset(mat, path);
                created = true;
            }
            bool changed = created;
            if (mat.shader != urpLit) { mat.shader = urpLit; changed = true; }
            if (mat.color != col) { mat.color = col; changed = true; }
            if (mat.HasProperty("_BaseColor") && mat.GetColor("_BaseColor") != col) { mat.SetColor("_BaseColor", col); changed = true; }
            if (mat.HasProperty("_Smoothness") && !Mathf.Approximately(mat.GetFloat("_Smoothness"), smoothness)) { mat.SetFloat("_Smoothness", smoothness); changed = true; }
            if (emission.HasValue && mat.HasProperty("_EmissionColor"))
            {
                if (!mat.IsKeywordEnabled("_EMISSION") || mat.GetColor("_EmissionColor") != emission.Value)
                {
                    mat.EnableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor", emission.Value);
                    changed = true;
                }
            }
            if (changed) EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void BuildInteractiveAppleOrchard(Transform parent)
        {
            GameObject orchardRoot = new GameObject("InteractiveAppleOrchard");
            orchardRoot.transform.SetParent(parent);

            GameObject appleTreePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/PolygonFarm/Prefabs/Environments/SM_Env_Tree_Apple_Grown_01.prefab");
            GameObject applePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/PolygonFarm/Prefabs/Plants/SM_Prop_Apple_01.prefab");
            if (appleTreePrefab == null) return;

            // Signpost announcing the Apple Orchard
            PlacePrefab("Assets/PolygonFarm/Prefabs/Props/SM_Prop_Sign_Apples_01.prefab", orchardRoot.transform, new Vector3(18f, 0f, -8f), new Vector3(0f, -45f, 0f), Vector3.one, false);

            Vector3[] appleTreePositions =
            {
                new Vector3(19.5f, 0f, -5.5f),
                new Vector3(20.0f, 0f, 1.5f),
                new Vector3(19.5f, 0f, 7.5f),
                new Vector3(-19.5f, 0f, -8.5f),
                new Vector3(-20.5f, 0f, -2.5f),
                new Vector3(-13.5f, 0f, -21f),
                new Vector3(13.5f, 0f, -21f),
                new Vector3(-7.5f, 0f, -22f)
            };

            Vector3[] appleOffsets =
            {
                new Vector3(0.75f, 2.35f, 0.45f),
                new Vector3(-0.70f, 2.55f, 0.55f),
                new Vector3(0.35f, 2.70f, -0.75f),
                new Vector3(-0.65f, 2.25f, -0.50f),
                new Vector3(0.10f, 2.95f, 0.80f)
            };

            for (int i = 0; i < appleTreePositions.Length; i++)
            {
                GameObject tree = (GameObject)PrefabUtility.InstantiatePrefab(appleTreePrefab, orchardRoot.transform);
                tree.name = $"AppleTree_Harvestable_{i + 1}";
                tree.transform.position = appleTreePositions[i];
                tree.transform.rotation = Quaternion.Euler(0f, i * 48f, 0f);
                tree.transform.localScale = Vector3.one * 1.05f;

                if (tree.GetComponentInChildren<Collider>() == null)
                {
                    CapsuleCollider cap = tree.AddComponent<CapsuleCollider>();
                    cap.center = new Vector3(0f, 1.5f, 0f);
                    cap.radius = 0.45f;
                    cap.height = 3.2f;
                }

                FruitTreeInteractable fruitComp = tree.AddComponent<FruitTreeInteractable>();
                fruitComp.yieldMin = 2;
                fruitComp.yieldMax = 3;
                fruitComp.regrowDurationSec = 45f;

                if (applePrefab != null)
                {
                    for (int a = 0; a < appleOffsets.Length; a++)
                    {
                        GameObject apple = (GameObject)PrefabUtility.InstantiatePrefab(applePrefab, tree.transform);
                        apple.transform.localPosition = appleOffsets[a];
                        apple.transform.localScale = Vector3.one * 2.2f;
                        foreach (var col in apple.GetComponentsInChildren<Collider>())
                            Object.DestroyImmediate(col);
                        fruitComp.fruitVisuals.Add(apple);
                    }
                }
            }
        }

        private static void BuildLushForestAndFoliage(Transform parent)
        {
            GameObject foliageRoot = new GameObject("SurroundingForestAndFoliage");
            foliageRoot.transform.SetParent(parent);

            string[] variedTrees =
            {
                "Assets/PolygonFarm/Prefabs/Generic/SM_Generic_Tree_01.prefab",
                "Assets/PolygonFarm/Prefabs/Generic/SM_Generic_Tree_02.prefab",
                "Assets/PolygonFarm/Prefabs/Generic/SM_Generic_Tree_03.prefab",
                "Assets/PolygonFarm/Prefabs/Generic/SM_Generic_Tree_04.prefab",
                "Assets/PolygonFarm/Prefabs/Environments/SM_Env_Tree_Large_01.prefab",
                "Assets/PolygonFarm/Prefabs/Environments/SM_Env_Tree_Cherry_Grown_01.prefab",
                "Assets/PolygonFarm/Prefabs/Environments/SM_Env_Tree_Peach_Grown_01.prefab",
                "Assets/PolygonFarm/Prefabs/Environments/SM_Env_Tree_Pear_Grown_01.prefab"
            };

            // Inner scenic trees (radius ~26–36m, avoiding south road corridor x in -6..6, z < -10)
            int innerCount = 26;
            for (int i = 0; i < innerCount; i++)
            {
                float ang = (i / (float)innerCount) * Mathf.PI * 2f;
                float radius = 29f + (i % 3) * 4.5f;
                float x = Mathf.Cos(ang) * radius;
                float z = Mathf.Sin(ang) * radius;

                // Keep front south entrance road, pond center, and WalkableFarmhouse footprint completely clear
                if (z < -12f && Mathf.Abs(x) < 7.5f) continue;
                if (Vector2.Distance(new Vector2(x, z), new Vector2(29f, -18f)) < 5.5f) continue;
                if (x >= -32f && x <= -17f && z >= 5.5f && z <= 21f) continue;

                string tp = variedTrees[i % variedTrees.Length];
                float scale = 0.95f + (i % 4) * 0.14f;
                PlacePrefab(tp, foliageRoot.transform, new Vector3(x, 0f, z), new Vector3(0f, i * 53f, 0f), Vector3.one * scale, true);
            }

            // Outer dense forest ring (radius ~42–58m)
            int outerCount = 34;
            for (int i = 0; i < outerCount; i++)
            {
                float ang = (i / (float)outerCount) * Mathf.PI * 2f + 0.12f;
                float radius = 44f + (i % 4) * 4.5f;
                float x = Mathf.Cos(ang) * radius;
                float z = Mathf.Sin(ang) * radius;

                string tp = (i % 5 == 0)
                    ? "Assets/PolygonFarm/Prefabs/Generic/SM_Generic_Tree_Patch_01.prefab"
                    : variedTrees[(i * 3) % variedTrees.Length];
                float scale = 1.15f + (i % 3) * 0.22f;
                PlacePrefab(tp, foliageRoot.transform, new Vector3(x, 0f, z), new Vector3(0f, i * 37f, 0f), Vector3.one * scale, false);
            }

            // Lush Grass Patches, Wildflowers & Pebbles scattered across the farm
            string[] grassPrefabs =
            {
                "Assets/PolygonFarm/Prefabs/Generic/SM_Generic_Grass_Patch_01.prefab",
                "Assets/PolygonFarm/Prefabs/Generic/SM_Generic_Grass_Patch_02.prefab",
                "Assets/PolygonFarm/Prefabs/Generic/SM_Generic_Grass_Patch_03.prefab"
            };
            string[] flowerPrefabs =
            {
                "Assets/PolygonFarm/Prefabs/Environments/SM_Env_Flowers_01.prefab",
                "Assets/PolygonFarm/Prefabs/Environments/SM_Env_Flowers_02.prefab",
                "Assets/PolygonFarm/Prefabs/Environments/SM_Env_Flowers_03.prefab"
            };
            string[] rockPrefabs =
            {
                "Assets/PolygonFarm/Prefabs/Generic/SM_Generic_Small_Rocks_01.prefab",
                "Assets/PolygonFarm/Prefabs/Generic/SM_Generic_Small_Rocks_03.prefab",
                "Assets/PolygonFarm/Prefabs/Generic/SM_Generic_Small_Rocks_04.prefab"
            };

            for (int i = 0; i < 42; i++)
            {
                float ang = i * 0.72f;
                float r = 17.5f + (i % 7) * 3.8f;
                float x = Mathf.Cos(ang) * r;
                float z = Mathf.Sin(ang) * r;
                if (z < -11f && Mathf.Abs(x) < 4.5f) continue;
                if (x >= -31f && x <= -17f && z >= 6f && z <= 20.5f) continue;

                PlacePrefab(grassPrefabs[i % grassPrefabs.Length], foliageRoot.transform, new Vector3(x, 0f, z), new Vector3(0f, i * 41f, 0f), Vector3.one * (0.9f + (i % 3) * 0.25f), false);
                if (i % 2 == 0)
                    PlacePrefab(flowerPrefabs[i % flowerPrefabs.Length], foliageRoot.transform, new Vector3(x + 1.2f, 0f, z - 0.9f), new Vector3(0f, i * 29f, 0f), Vector3.one, false);
                if (i % 4 == 0)
                    PlacePrefab(rockPrefabs[i % rockPrefabs.Length], foliageRoot.transform, new Vector3(x - 1.5f, 0f, z + 1.1f), new Vector3(0f, i * 67f, 0f), Vector3.one, false);
            }

            // Soft non-colliding grass tufts & flowers dotted around the paddock edges
            for (int i = 0; i < 20; i++)
            {
                float ang = i * (Mathf.PI * 2f / 20f);
                float gx = Mathf.Cos(ang) * (12.8f + (i % 2) * 1.4f);
                float gz = 2.0f + Mathf.Sin(ang) * (9.2f + (i % 2) * 1.0f);
                PlacePrefab(grassPrefabs[i % grassPrefabs.Length], foliageRoot.transform, new Vector3(gx, 0f, gz), new Vector3(0f, i * 33f, 0f), Vector3.one * 0.85f, false);
                if (i % 3 == 0)
                    PlacePrefab(flowerPrefabs[i % flowerPrefabs.Length], foliageRoot.transform, new Vector3(gx * 0.92f, 0f, gz), new Vector3(0f, i * 55f, 0f), Vector3.one * 0.9f, false);
            }
        }

        private static void BuildNightLanterns(Transform parent, List<Light> lanternsOut)
        {
            GameObject lanternRoot = new GameObject("FarmLanterns");
            lanternRoot.transform.SetParent(parent);

            Vector3[] lanternPositions =
            {
                new Vector3(0f, 3.6f, 15.2f),    // Barn Front Entrance
                new Vector3(-9f, 3.2f, -12.8f),  // Merchant Stand
                new Vector3(9f, 3.2f, -12.8f),   // Market Stand
                new Vector3(0f, 3.5f, -16.8f),   // Region Gate
                new Vector3(-18.2f, 3.35f, 13.0f), // Farmhouse Porch
                new Vector3(-16f, 2.5f, -10f),   // Paddock Front-Left Post
                new Vector3(16f, 2.5f, -10f)     // Paddock Front-Right Post
            };

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material glowMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Animations/LanternGlowMat.mat");
            if (glowMat == null)
            {
                glowMat = new Material(urpLit);
                Color warm = new Color(1f, 0.82f, 0.42f);
                glowMat.color = warm;
                if (glowMat.HasProperty("_BaseColor")) glowMat.SetColor("_BaseColor", warm);
                if (glowMat.HasProperty("_EmissionColor"))
                {
                    glowMat.EnableKeyword("_EMISSION");
                    glowMat.SetColor("_EmissionColor", warm * 2.2f);
                }
                AssetDatabase.CreateAsset(glowMat, "Assets/Animations/LanternGlowMat.mat");
            }

            for (int i = 0; i < lanternPositions.Length; i++)
            {
                GameObject lObj = new GameObject($"FarmLantern_{i + 1}");
                lObj.transform.SetParent(lanternRoot.transform);
                lObj.transform.position = lanternPositions[i];

                Light pt = lObj.AddComponent<Light>();
                pt.type = LightType.Point;
                pt.color = new Color(1.0f, 0.78f, 0.42f);
                pt.range = 18f;
                pt.intensity = 0f;
                pt.enabled = false;
                lanternsOut.Add(pt);

                GameObject bulb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                bulb.name = "LanternBulb";
                Object.DestroyImmediate(bulb.GetComponent<Collider>());
                bulb.transform.SetParent(lObj.transform, false);
                bulb.transform.localScale = Vector3.one * 0.28f;
                bulb.GetComponent<Renderer>().sharedMaterial = glowMat;
            }
        }

        private static void BuildConnectedFenceLine(Transform parent, Vector3 startPos, Vector3 endPos, GameObject fencePrefab, GameObject polePrefab)
        {
            MeshFilter mf = fencePrefab.GetComponentInChildren<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) return;

            Bounds b = mf.sharedMesh.bounds;
            bool xIsLongAxis = b.size.x >= b.size.z;
            float rawLength = xIsLongAxis ? b.size.x : b.size.z;
            if (rawLength < 0.1f) rawLength = 2.5f;

            Vector3 lineVec = endPos - startPos;
            lineVec.y = 0f;
            float totalDist = lineVec.magnitude;
            if (totalDist < 0.2f) return;

            Vector3 lineDir = lineVec / totalDist;
            int count = Mathf.Max(1, Mathf.RoundToInt(totalDist / rawLength));
            float segmentDist = totalDist / count;
            float lengthScale = (segmentDist / rawLength) * 1.03f;

            Quaternion lineRot = Quaternion.LookRotation(lineDir, Vector3.up);
            Quaternion pieceRot = xIsLongAxis ? (lineRot * Quaternion.Euler(0f, -90f, 0f)) : lineRot;
            Vector3 pieceScale = xIsLongAxis ? new Vector3(lengthScale, 1f, 1f) : new Vector3(1f, 1f, lengthScale);

            PlaceCenteredPole(parent, polePrefab, startPos, lineRot);

            for (int i = 0; i < count; i++)
            {
                Vector3 segCenterWorld = startPos + lineDir * ((i + 0.5f) * segmentDist);

                GameObject piece = (GameObject)PrefabUtility.InstantiatePrefab(fencePrefab, parent);
                piece.transform.rotation = pieceRot;
                piece.transform.localScale = pieceScale;

                Vector3 scaledLocalCenter = Vector3.Scale(b.center, pieceScale);
                Vector3 horizOffset = pieceRot * new Vector3(scaledLocalCenter.x, 0f, scaledLocalCenter.z);
                piece.transform.position = segCenterWorld - horizOffset;

                Vector3 jointPos = startPos + lineDir * ((i + 1) * segmentDist);
                PlaceCenteredPole(parent, polePrefab, jointPos, lineRot);
            }

            GameObject wallColObj = new GameObject("FenceWallCollider");
            wallColObj.transform.SetParent(parent);
            wallColObj.transform.position = (startPos + endPos) * 0.5f + Vector3.up * 0.75f;
            wallColObj.transform.rotation = lineRot;
            BoxCollider wallBc = wallColObj.AddComponent<BoxCollider>();
            wallBc.size = new Vector3(0.35f, 1.5f, totalDist);
        }

        private static void PlaceCenteredPole(Transform parent, GameObject polePrefab, Vector3 worldPos, Quaternion rot)
        {
            if (polePrefab == null) return;
            GameObject pole = (GameObject)PrefabUtility.InstantiatePrefab(polePrefab, parent);
            pole.transform.rotation = rot;
            pole.transform.localScale = new Vector3(1.15f, 1.05f, 1.15f);

            MeshFilter pmf = pole.GetComponentInChildren<MeshFilter>();
            if (pmf != null && pmf.sharedMesh != null)
            {
                Vector3 c = Vector3.Scale(pmf.sharedMesh.bounds.center, pole.transform.localScale);
                Vector3 horizOffset = rot * new Vector3(c.x, 0f, c.z);
                pole.transform.position = worldPos - horizOffset;
            }
            else
            {
                pole.transform.position = worldPos;
            }
        }

        private static void BuildInteractiveStations()
        {
            GameObject stationsRoot = new GameObject("InteractiveStations");

            // 1. Barn & Farm Upgrades Station
            GameObject barn = PlacePrefab("Assets/PolygonFarm/Prefabs/Buildings/SM_Bld_Barn_01.prefab",
                stationsRoot.transform, new Vector3(0f, 0f, 20f), new Vector3(0f, 180f, 0f), Vector3.one, true);
            if (barn != null)
            {
                barn.name = "Station_Barn";
                GameObject triggerPoint = new GameObject("BarnInteractPoint");
                triggerPoint.transform.SetParent(barn.transform);
                triggerPoint.transform.position = new Vector3(0f, 0f, 14.5f);
                var st = triggerPoint.AddComponent<InteractableStation>();
                st.stationType = StationType.BarnUpgrade;
                st.promptKey = "prompt_barn_interact";
            }

            // 2. Merchant Stand
            GameObject merchantStand = PlacePrefab("Assets/PolygonFarm/Prefabs/Buildings/SM_Bld_ProduceStand_01.prefab",
                stationsRoot.transform, new Vector3(-9f, 0f, -13.5f), new Vector3(0f, 25f, 0f), Vector3.one, true);
            if (merchantStand != null)
            {
                merchantStand.name = "Station_MerchantStand";
                PlacePrefab("Assets/PolygonFarm/Prefabs/Characters/SM_Chr_Farmer_Male_Old_01.prefab",
                    merchantStand.transform, new Vector3(-9f, 0f, -14.7f), new Vector3(0f, 20f, 0f), Vector3.one, false);
                PlacePrefab("Assets/PolygonFarm/Prefabs/Props/SM_Prop_GrainBag_Open_01.prefab",
                    merchantStand.transform, new Vector3(-7.2f, 0f, -13.0f), Vector3.zero, Vector3.one, false);
                PlacePrefab("Assets/PolygonFarm/Prefabs/Props/SM_Prop_Tool_Bucket_01.prefab",
                    merchantStand.transform, new Vector3(-10.5f, 0f, -12.8f), Vector3.zero, Vector3.one * 1.4f, false);
                PlacePrefab("Assets/PolygonFarm/Prefabs/Plants/SM_Prop_Box_Apple_01.prefab",
                    merchantStand.transform, new Vector3(-11.4f, 0f, -13.5f), new Vector3(0f, 20f, 0f), Vector3.one, false);
                PlacePrefab("Assets/PolygonFarm/Prefabs/Plants/SM_Prop_Box_Carrot_01.prefab",
                    merchantStand.transform, new Vector3(-6.8f, 0f, -14.1f), new Vector3(0f, 10f, 0f), Vector3.one, false);

                var st = merchantStand.AddComponent<InteractableStation>();
                st.stationType = StationType.Merchant;
                st.promptKey = "prompt_merchant_interact";
            }

            // 3. Market Stand
            GameObject marketStand = PlacePrefab("Assets/PolygonFarm/Prefabs/Buildings/SM_Bld_ProduceStand_01.prefab",
                stationsRoot.transform, new Vector3(9f, 0f, -13.5f), new Vector3(0f, -25f, 0f), Vector3.one, true);
            if (marketStand != null)
            {
                marketStand.name = "Station_MarketStand";
                PlacePrefab("Assets/PolygonFarm/Prefabs/Characters/SM_Chr_Farmer_Female_01.prefab",
                    marketStand.transform, new Vector3(9f, 0f, -14.7f), new Vector3(0f, -20f, 0f), Vector3.one, false);
                PlacePrefab("Assets/PolygonFarm/Prefabs/Props/SM_Prop_SignPost_01.prefab",
                    marketStand.transform, new Vector3(11.2f, 0f, -12.7f), new Vector3(0f, -30f, 0f), Vector3.one, false);

                var st = marketStand.AddComponent<InteractableStation>();
                st.stationType = StationType.Market;
                st.promptKey = "prompt_market_interact";
            }

            // 4. Region Travel Gate
            GameObject regionGate = PlacePrefab("Assets/PolygonFarm/Prefabs/Props/SM_Prop_Ranch_Sign_01.prefab",
                stationsRoot.transform, new Vector3(0f, 0f, -17.5f), Vector3.zero, Vector3.one, true);
            if (regionGate != null)
            {
                regionGate.name = "Station_RegionGate";
                var st = regionGate.AddComponent<InteractableStation>();
                st.stationType = StationType.RegionGate;
                st.promptKey = "prompt_region_gate";
            }
        }

        private static PlayerController BuildPlayerCharacter(Transform camTransform, AnimatorController cowboyAc)
        {
            GameObject playerRoot = new GameObject("Player_Cowboy");
            playerRoot.transform.position = new Vector3(0f, 0.05f, -6f);
            playerRoot.transform.rotation = Quaternion.identity;

            CharacterController cc = playerRoot.AddComponent<CharacterController>();
            cc.height = 1.8f;
            cc.radius = 0.38f;
            cc.center = new Vector3(0f, 0.9f, 0f);
            cc.stepOffset = 0.35f;

            GameObject cowboyPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Malbers Animations/Cowboy/Prefabs/Cowboy.prefab");
            if (cowboyPrefab == null)
                cowboyPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Malbers Animations/Cowboy/Model/Cowboy 1.1.prefab");

            if (cowboyPrefab != null)
            {
                GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(cowboyPrefab, playerRoot.transform);
                model.name = "CowboyModel";
                model.transform.localPosition = Vector3.zero;
                model.transform.localRotation = Quaternion.identity;
                model.transform.localScale = Vector3.one;

                Animator anim = model.GetComponentInChildren<Animator>();
                if (anim != null)
                {
                    anim.enabled = true;
                    anim.runtimeAnimatorController = cowboyAc;
                    anim.applyRootMotion = false;
                    anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                }
            }

            PlayerController pCtrl = playerRoot.AddComponent<PlayerController>();
            pCtrl.cameraTransform = camTransform;
            playerRoot.AddComponent<InteractionController>();

            return pCtrl;
        }

        private static void PopulateHorseCoatPrefabs(GameManager gm)
        {
            gm.horseCoatPrefabs.Clear();
            string baseDir = "Assets/LPHorse_Version_2_9/Version_2_9/Prefabs/Not Saddled/";
            string[] coats =
            {
                "Brown_01", "Brown_02", "Chestnut_01", "Chestnut_02",
                "Tan_01", "Tan_02", "Black_01", "Black_02", "White_01", "White_02"
            };

            foreach (string c in coats)
            {
                string path = $"{baseDir}LP_Horse_Mesh_2_9_{c} Variant.prefab";
                GameObject p = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (p != null)
                {
                    gm.horseCoatPrefabs.Add(new HorseCoatPrefabEntry { coatId = c, prefab = p });
                }
            }
        }

        private static GameObject PlacePrefab(string assetPath, Transform parent, Vector3 pos, Vector3 euler, Vector3 scale, bool addCollider)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (prefab == null) return null;

            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            inst.transform.position = pos;
            inst.transform.rotation = Quaternion.Euler(euler);
            inst.transform.localScale = scale;

            if (addCollider && inst.GetComponentInChildren<Collider>() == null)
            {
                MeshFilter mf = inst.GetComponentInChildren<MeshFilter>();
                if (mf != null && mf.sharedMesh != null)
                {
                    BoxCollider bc = mf.gameObject.AddComponent<BoxCollider>();
                    bc.center = mf.sharedMesh.bounds.center;
                    bc.size = mf.sharedMesh.bounds.size;
                }
            }
            return inst;
        }
    }
}
