#if UNITY_EDITOR
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.AI;

public static class CoverEnemySetupTool
{
    private const string ControllerPath = "Assets/CoverEnemy_Animator.controller";
    private const string PrefabOutputPath = "Assets/Ch35_CoverEnemy.prefab";

    [MenuItem("Tools/Cover Enemy/Build Animator & Setup Ch35 Prefab")]
    public static void BuildAll()
    {
        // 1. Locate character mesh FBX and ensure Humanoid avatar
        string modelPath = FindModelPath("Ch35_nonPBR-compressed");
        if (string.IsNullOrEmpty(modelPath))
        {
            EditorUtility.DisplayDialog("Cover Enemy Setup",
                "Could not find 'Ch35_nonPBR-compressed.fbx' in Assets/. Please import it first.", "OK");
            return;
        }

        Avatar avatar = EnsureHumanoidCharacter(modelPath);
        if (avatar == null)
        {
            Debug.LogWarning("[CoverEnemySetup] Could not extract Avatar from Ch35_nonPBR-compressed.fbx; Animator avatar will need manual assignment.");
        }

        // 2. Locate and configure animation clips from the uploaded pack
        AnimationClip clipIdle = LoadAnimationClip("Rifle Idle", avatar, loop: true);
        AnimationClip clipWalk = LoadAnimationClip("Rifle Walk", avatar, loop: true)
                              ?? LoadAnimationClip("Walk Forward", avatar, loop: true);
        AnimationClip clipRun = LoadAnimationClip("Run Forward", avatar, loop: true);
        AnimationClip clipLowCover = LoadAnimationClip("Rifle Kneel Idle", avatar, loop: true);
        AnimationClip clipSidePeek = LoadAnimationClip("Crouching Turn 90 Right", avatar, loop: false)
                                  ?? LoadAnimationClip("Walk Forward", avatar, loop: true);
        AnimationClip clipShoot = LoadAnimationClip("Firing Rifle", avatar, loop: true);

        // 3. Build AnimatorController using only available animations
        AnimatorController controller = BuildAnimatorController(
            clipIdle, clipWalk, clipRun, clipLowCover, clipSidePeek, clipShoot);

        // 4. Build Ch35 Cover Enemy Prefab with Cover_Enemy + Animator wired up
        GameObject savedPrefab = BuildCoverEnemyPrefab(modelPath, avatar, controller);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        if (savedPrefab != null)
            Selection.activeObject = savedPrefab;

        EditorUtility.DisplayDialog("Cover Enemy Setup Complete",
            $"Created:\n• {ControllerPath}\n• {PrefabOutputPath}\n\n" +
            "Skipped states with no animations in pack: HitReact, Death, GrenadeDeath, Smoke Search, Suffocating.",
            "OK");
    }

    private static string FindModelPath(string exactFileNameWithoutExt)
    {
        string[] guids = AssetDatabase.FindAssets(exactFileNameWithoutExt + " t:Model");
        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (string.Equals(Path.GetFileNameWithoutExtension(path), exactFileNameWithoutExt,
                System.StringComparison.OrdinalIgnoreCase))
            {
                return path;
            }
        }
        return guids.Length > 0 ? AssetDatabase.GUIDToAssetPath(guids[0]) : null;
    }

    private static Avatar EnsureHumanoidCharacter(string modelPath)
    {
        ModelImporter importer = AssetImporter.GetAtPath(modelPath) as ModelImporter;
        if (importer != null && importer.animationType != ModelImporterAnimationType.Human)
        {
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.SaveAndReimport();
        }

        return AssetDatabase.LoadAllAssetsAtPath(modelPath).OfType<Avatar>().FirstOrDefault();
    }

    private static AnimationClip LoadAnimationClip(string fbxName, Avatar sourceAvatar, bool loop)
    {
        string path = FindModelPath(fbxName);
        if (string.IsNullOrEmpty(path))
        {
            Debug.LogWarning($"[CoverEnemySetup] Animation FBX not found: '{fbxName}' (skipping).");
            return null;
        }

        ModelImporter importer = AssetImporter.GetAtPath(path) as ModelImporter;
        if (importer != null)
        {
            bool dirty = false;
            if (importer.animationType != ModelImporterAnimationType.Human)
            {
                importer.animationType = ModelImporterAnimationType.Human;
                dirty = true;
            }
            if (sourceAvatar != null && importer.sourceAvatar != sourceAvatar)
            {
                importer.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
                importer.sourceAvatar = sourceAvatar;
                dirty = true;
            }

            ModelImporterClipAnimation[] clips = importer.clipAnimations;
            if (clips == null || clips.Length == 0)
                clips = importer.defaultClipAnimations;

            if (clips != null && clips.Length > 0)
            {
                for (int i = 0; i < clips.Length; i++)
                {
                    if (clips[i].loopTime != loop)
                    {
                        clips[i].loopTime = loop;
                        dirty = true;
                    }
                }
                if (dirty)
                    importer.clipAnimations = clips;
            }

            if (dirty)
                importer.SaveAndReimport();
        }

        AnimationClip clip = AssetDatabase.LoadAllAssetsAtPath(path)
            .OfType<AnimationClip>()
            .FirstOrDefault(c => !c.name.StartsWith("__preview__"));

        if (clip == null)
            Debug.LogWarning($"[CoverEnemySetup] No AnimationClip found inside '{path}'.");
        return clip;
    }

    private static AnimatorController BuildAnimatorController(
        AnimationClip clipIdle,
        AnimationClip clipWalk,
        AnimationClip clipRun,
        AnimationClip clipLowCover,
        AnimationClip clipSidePeek,
        AnimationClip clipShoot)
    {
        if (AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath) != null)
            AssetDatabase.DeleteAsset(ControllerPath);

        AnimatorController ctrl = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);

        // Base EnemyAI parameters (only those backed by available clips)
        ctrl.AddParameter("Isidle", AnimatorControllerParameterType.Bool);
        ctrl.AddParameter("Iswalking", AnimatorControllerParameterType.Bool);
        ctrl.AddParameter("IsChasing", AnimatorControllerParameterType.Bool);
        ctrl.AddParameter("IsProcessing", AnimatorControllerParameterType.Bool);
        ctrl.AddParameter("MoveSpeed", AnimatorControllerParameterType.Float);

        // Cover_Enemy combat phase parameters
        ctrl.AddParameter("IsInCover", AnimatorControllerParameterType.Bool);
        ctrl.AddParameter("IsCrouching", AnimatorControllerParameterType.Bool);
        ctrl.AddParameter("IsPeeking", AnimatorControllerParameterType.Bool);
        ctrl.AddParameter("PeekMirror", AnimatorControllerParameterType.Bool);
        ctrl.AddParameter("IsAiming", AnimatorControllerParameterType.Bool);
        ctrl.AddParameter("IsShooting", AnimatorControllerParameterType.Bool);
        ctrl.AddParameter("Shoot", AnimatorControllerParameterType.Trigger);

        AnimatorStateMachine sm = ctrl.layers[0].stateMachine;

        // Core locomotion & alert states
        AnimatorState sIdle = AddState(sm, "Idle", clipIdle, new Vector3(260, 120, 0));
        sm.defaultState = sIdle;

        AnimatorState sWalk = clipWalk != null ? AddState(sm, "Walk", clipWalk, new Vector3(540, 40, 0)) : null;
        AnimatorState sRun = clipRun != null ? AddState(sm, "Run", clipRun, new Vector3(540, 180, 0)) : null;
        AnimatorState sAlert = AddState(sm, "Alert", clipIdle, new Vector3(260, -20, 0));
        AnimatorState sTakedown = AddState(sm, "TakedownIdle", clipIdle, new Vector3(260, 260, 0));

        // Cover combat states
        AnimatorState sLowCover = clipLowCover != null ? AddState(sm, "LowCoverIdle", clipLowCover, new Vector3(540, 320, 0)) : null;
        AnimatorState sTallCover = AddState(sm, "TallCoverIdle", clipIdle, new Vector3(540, 400, 0));
        AnimatorState sSidePeek = clipSidePeek != null ? AddState(sm, "SidePeek", clipSidePeek, new Vector3(540, 480, 0)) : null;
        if (sSidePeek != null)
        {
            sSidePeek.mirrorParameterActive = true;
            sSidePeek.mirrorParameter = "PeekMirror";
        }
        AnimatorState sAim = AddState(sm, "AimIdle", clipIdle, new Vector3(540, 560, 0));
        AnimatorState sShoot = clipShoot != null ? AddState(sm, "Shooting", clipShoot, new Vector3(540, 640, 0)) : null;

        // Locomotion transitions
        if (sWalk != null)
        {
            AddTransition(sIdle, sWalk, 0.15f, ("Iswalking", true));
            AddTransition(sWalk, sIdle, 0.15f, ("Iswalking", false), ("IsChasing", false));
        }

        if (sRun != null)
        {
            AddTransition(sIdle, sRun, 0.12f, ("IsChasing", true));
            AddTransition(sRun, sIdle, 0.15f, ("IsChasing", false), ("Iswalking", false));
            if (sWalk != null)
            {
                AddTransition(sWalk, sRun, 0.12f, ("IsChasing", true));
                AddTransition(sRun, sWalk, 0.15f, ("IsChasing", false), ("Iswalking", true));
            }
        }

        // Alert / Processing transitions
        AddTransition(sIdle, sAlert, 0.12f, ("IsProcessing", true));
        AddTransition(sAlert, sIdle, 0.15f, ("IsProcessing", false), ("IsChasing", false), ("Iswalking", false));
        if (sWalk != null)
        {
            AddTransition(sWalk, sAlert, 0.12f, ("IsProcessing", true));
            AddTransition(sAlert, sWalk, 0.15f, ("IsProcessing", false), ("Iswalking", true));
        }
        if (sRun != null)
        {
            AddTransition(sAlert, sRun, 0.12f, ("IsChasing", true));
        }

        // Cover combat AnyState transitions (with canTransitionToSelf = false so loops don't restart every frame)
        if (sLowCover != null)
        {
            AddAnyStateTransition(sm, sLowCover, 0.14f, ("IsInCover", true), ("IsCrouching", true));
            AddCoverExitTransitions(sLowCover, sIdle, sWalk, sRun, ("IsInCover", false));
        }

        AddAnyStateTransition(sm, sTallCover, 0.14f, ("IsInCover", true), ("IsCrouching", false));
        AddCoverExitTransitions(sTallCover, sIdle, sWalk, sRun, ("IsInCover", false));

        if (sSidePeek != null)
        {
            AddAnyStateTransition(sm, sSidePeek, 0.10f, ("IsPeeking", true));
            AddCoverExitTransitions(sSidePeek, sIdle, sWalk, sRun, ("IsPeeking", false));
        }

        AddAnyStateTransition(sm, sAim, 0.10f, ("IsAiming", true), ("IsShooting", false));
        AddCoverExitTransitions(sAim, sIdle, sWalk, sRun, ("IsAiming", false));

        if (sShoot != null)
        {
            AddAnyStateTransition(sm, sShoot, 0.06f, ("IsShooting", true));
            AddTransition(sShoot, sAim, 0.10f, ("IsShooting", false), ("IsAiming", true));
            AddCoverExitTransitions(sShoot, sIdle, sWalk, sRun, ("IsShooting", false), ("IsAiming", false));
        }

        // Keep sTakedown reachable via CrossFade("Base Layer.TakedownIdle")
        if (sTakedown != null)
        {
            AddTransition(sTakedown, sIdle, 0.15f, ("Isidle", true));
        }

        EditorUtility.SetDirty(ctrl);
        return ctrl;
    }

    private static AnimatorState AddState(AnimatorStateMachine sm, string name, AnimationClip clip, Vector3 pos)
    {
        AnimatorState state = sm.AddState(name, pos);
        state.motion = clip;
        return state;
    }

    private static void AddTransition(AnimatorState from, AnimatorState to, float duration,
        params (string param, bool val)[] conditions)
    {
        AnimatorStateTransition t = from.AddTransition(to);
        t.hasExitTime = false;
        t.duration = duration;
        foreach (var c in conditions)
            t.AddCondition(c.val ? AnimatorConditionMode.If : AnimatorConditionMode.IfNot, 0f, c.param);
    }

    private static void AddAnyStateTransition(AnimatorStateMachine sm, AnimatorState to, float duration,
        params (string param, bool val)[] conditions)
    {
        AnimatorStateTransition t = sm.AddAnyStateTransition(to);
        t.hasExitTime = false;
        t.canTransitionToSelf = false;
        t.duration = duration;
        foreach (var c in conditions)
            t.AddCondition(c.val ? AnimatorConditionMode.If : AnimatorConditionMode.IfNot, 0f, c.param);
    }

    private static void AddCoverExitTransitions(
        AnimatorState from,
        AnimatorState sIdle,
        AnimatorState sWalk,
        AnimatorState sRun,
        params (string param, bool val)[] exitConditions)
    {
        if (sRun != null)
        {
            AnimatorStateTransition tRun = from.AddTransition(sRun);
            tRun.hasExitTime = false;
            tRun.duration = 0.12f;
            foreach (var c in exitConditions)
                tRun.AddCondition(c.val ? AnimatorConditionMode.If : AnimatorConditionMode.IfNot, 0f, c.param);
            tRun.AddCondition(AnimatorConditionMode.If, 0f, "IsChasing");
        }

        if (sWalk != null)
        {
            AnimatorStateTransition tWalk = from.AddTransition(sWalk);
            tWalk.hasExitTime = false;
            tWalk.duration = 0.14f;
            foreach (var c in exitConditions)
                tWalk.AddCondition(c.val ? AnimatorConditionMode.If : AnimatorConditionMode.IfNot, 0f, c.param);
            tWalk.AddCondition(AnimatorConditionMode.If, 0f, "Iswalking");
            tWalk.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsChasing");
        }

        AnimatorStateTransition tIdle = from.AddTransition(sIdle);
        tIdle.hasExitTime = false;
        tIdle.duration = 0.14f;
        foreach (var c in exitConditions)
            tIdle.AddCondition(c.val ? AnimatorConditionMode.If : AnimatorConditionMode.IfNot, 0f, c.param);
        tIdle.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsChasing");
        tIdle.AddCondition(AnimatorConditionMode.IfNot, 0f, "Iswalking");
        tIdle.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsInCover");
        tIdle.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsPeeking");
        tIdle.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsAiming");
        tIdle.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsShooting");
    }

    private static GameObject BuildCoverEnemyPrefab(string modelPath, Avatar avatar, AnimatorController controller)
    {
        GameObject modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
        if (modelAsset == null) return null;

        GameObject root = new GameObject("Ch35_CoverEnemy");
        try
        {
            // Instantiate Ch35 model as child so root stays clean for NavMeshAgent + Collider
            GameObject visual = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset);
            visual.name = "Ch35_Model";
            visual.transform.SetParent(root.transform, false);
            visual.transform.localPosition = Vector3.zero;
            visual.transform.localRotation = Quaternion.identity;
            visual.transform.localScale = Vector3.one;

            Animator anim = visual.GetComponent<Animator>();
            if (anim == null) anim = visual.AddComponent<Animator>();
            anim.runtimeAnimatorController = controller;
            if (avatar != null) anim.avatar = avatar;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            // Add core components and copy values from existing cover_enemy.prefab if found
            CapsuleCollider col = root.AddComponent<CapsuleCollider>();
            NavMeshAgent agent = root.AddComponent<NavMeshAgent>();
            LineRenderer line = root.AddComponent<LineRenderer>();
            Cover_Enemy enemy = root.AddComponent<Cover_Enemy>();

            string existingPrefabPath = FindPrefabPath("cover_enemy");
            if (!string.IsNullOrEmpty(existingPrefabPath))
            {
                GameObject src = AssetDatabase.LoadAssetAtPath<GameObject>(existingPrefabPath);
                if (src != null)
                {
                    CopyIfPresent<Cover_Enemy>(src, enemy);
                    CopyIfPresent<NavMeshAgent>(src, agent);
                    CopyIfPresent<LineRenderer>(src, line);
                }
            }

            // Configure humanoid-proper collider & NavMeshAgent (feet at y = 0)
            col.radius = 0.35f;
            col.height = 1.9f;
            col.center = new Vector3(0f, 0.95f, 0f);

            agent.radius = 0.35f;
            agent.height = 1.9f;
            agent.baseOffset = 0f;

            // Create FirePoint and Alert anchor children
            GameObject firePoint = new GameObject("FirePoint");
            firePoint.transform.SetParent(root.transform, false);
            firePoint.transform.localPosition = new Vector3(0.15f, 1.35f, 0.55f);

            GameObject alertAnchor = new GameObject("AlertAnchor");
            alertAnchor.transform.SetParent(root.transform, false);
            alertAnchor.transform.localPosition = new Vector3(0f, 2.1f, 0f);

            // Wire Cover_Enemy references cleanly
            SerializedObject enemySO = new SerializedObject(enemy);
            SerializedProperty animProp = enemySO.FindProperty("animationAnimator");
            if (animProp != null) animProp.objectReferenceValue = anim;
            enemySO.ApplyModifiedPropertiesWithoutUndo();
            enemy.firePoint = firePoint.transform;
            enemy.tracerLine = line;
            enemy.enemyrad = alertAnchor.transform;
            enemy.TriggerPoint = alertAnchor.transform;
            enemy.AlertImg = alertAnchor;


            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, PrefabOutputPath);
            return saved;
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    private static string FindPrefabPath(string nameWithoutExt)
    {
        string[] guids = AssetDatabase.FindAssets(nameWithoutExt + " t:Prefab");
        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (string.Equals(Path.GetFileNameWithoutExtension(path), nameWithoutExt,
                System.StringComparison.OrdinalIgnoreCase))
            {
                return path;
            }
        }
        return null;
    }

    private static void CopyIfPresent<T>(GameObject src, T dst) where T : Component
    {
        T srcComp = src.GetComponent<T>();
        if (srcComp != null && UnityEditorInternal.ComponentUtility.CopyComponent(srcComp))
            UnityEditorInternal.ComponentUtility.PasteComponentValues(dst);
    }
}
#endif
