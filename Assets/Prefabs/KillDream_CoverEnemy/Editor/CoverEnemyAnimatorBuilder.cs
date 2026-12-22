using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// Rebuilds CoverEnemy_Animator in place (the prefab reference is kept) and fixes clip import settings.
public static class CoverEnemyAnimatorBuilder
{
    private const string ControllerName = "CoverEnemy_Animator";

    private const string Idle = "8878b0b4c6b0639459c2090a6b2091a8";
    private const string Walk = "d3e0203a4ac2e2f4fb08f08222a3fd87";
    private const string Run = "217b29362d67c654b8f915b505952196";
    private const string Sprint = "4ec6bbd1ff0e76d44a3d8f85e4af0155";
    private const string Kneel = "2ec7f1d295fb6c245a0c93cea02dc23a";
    private const string KneelFire = "0a07730945dffff43a95c15fd74dc970";
    private const string StandFire = "862ca0f0fd6ec8449900e9fd25cce02a";
    private const string Turn = "2bc146ef7a4a3c04593e8a74ca4e1f2f";
    private const string StopWalk = "31981bca2c8ed2a43b6476414938e8f1";

    [MenuItem("Tools/Kill Dream/Build Cover Enemy Animator")]
    public static void Build()
    {
        string path = AssetDatabase.FindAssets(ControllerName + " t:AnimatorController")
            .Select(AssetDatabase.GUIDToAssetPath)
            .FirstOrDefault(p => System.IO.Path.GetFileNameWithoutExtension(p) == ControllerName);
        if (path == null) { Debug.LogError($"No controller named {ControllerName} found."); return; }

        string[] all = { Idle, Walk, Run, Sprint, Kneel, KneelFire, StandFire, Turn, StopWalk };
        string missing = all.FirstOrDefault(g => string.IsNullOrEmpty(AssetDatabase.GUIDToAssetPath(g)));
        if (missing != null) { Debug.LogError("Missing animation FBX with GUID " + missing); return; }

        foreach (string guid in all)
            ConfigureClip(guid, guid != Turn && guid != StopWalk);

        string backup = AssetDatabase.GenerateUniqueAssetPath(path.Replace(".controller", "_backup.controller"));
        AssetDatabase.CopyAsset(path, backup);

        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
        while (controller.layers.Length > 0) controller.RemoveLayer(0);
        foreach (var parameter in controller.parameters.ToArray()) controller.RemoveParameter(parameter);

        controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
        controller.AddLayer("Base Layer");

        // Locomotion blend tree: thresholds come from each clip's real speed to limit foot sliding.
        AnimatorState locomotion = controller.CreateBlendTreeInController("Locomotion", out BlendTree tree, 0);
        tree.blendType = BlendTreeType.Simple1D;
        tree.blendParameter = "Speed";
        tree.useAutomaticThresholds = false;

        float walk = NaturalSpeed(Walk, 1.6f);
        float run = Mathf.Max(walk + 0.5f, NaturalSpeed(Run, 4f));
        float sprint = Mathf.Max(run + 0.5f, NaturalSpeed(Sprint, 5.5f));
        tree.AddChild(Clip(Idle), 0f);
        tree.AddChild(Clip(Walk), walk);
        tree.AddChild(Clip(Run), run);
        tree.AddChild(Clip(Sprint), sprint);

        AnimatorStateMachine sm = controller.layers[0].stateMachine;
        sm.defaultState = locomotion;
        Add(sm, "Kneel", Kneel);
        Add(sm, "AimStand", StandFire, 0f);   // frozen first frame = aim pose
        Add(sm, "FireStand", StandFire);
        Add(sm, "AimKneel", KneelFire, 0f);
        Add(sm, "FireKneel", KneelFire);
        Add(sm, "TurnRight", Turn, 1.8f);
        Add(sm, "TurnLeft", Turn, 1.8f).mirror = true;
        Add(sm, "StopWalk", StopWalk);
        Add(sm, "TakedownIdle", Idle);        // EnemyAI looks this up by name

        // Upper body layer for aiming while walking.
        string maskPath = path.Replace(".controller", "_UpperBody.mask");
        var mask = AssetDatabase.LoadAssetAtPath<AvatarMask>(maskPath);
        if (mask == null) { mask = new AvatarMask(); AssetDatabase.CreateAsset(mask, maskPath); }
        for (var part = AvatarMaskBodyPart.Root; part < AvatarMaskBodyPart.LastBodyPart; part++)
        {
            bool upper = part == AvatarMaskBodyPart.Body || part == AvatarMaskBodyPart.Head ||
                         part == AvatarMaskBodyPart.LeftArm || part == AvatarMaskBodyPart.RightArm ||
                         part == AvatarMaskBodyPart.LeftFingers || part == AvatarMaskBodyPart.RightFingers ||
                         part == AvatarMaskBodyPart.LeftHandIK || part == AvatarMaskBodyPart.RightHandIK;
            mask.SetHumanoidBodyPartActive(part, upper);
        }
        EditorUtility.SetDirty(mask);

        controller.AddLayer("UpperBody");
        AnimatorControllerLayer[] layers = controller.layers;
        layers[1].avatarMask = mask;
        layers[1].defaultWeight = 0f;
        controller.layers = layers;
        Add(controller.layers[1].stateMachine, "AimStand", StandFire, 0f);

        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        Debug.Log($"Cover enemy animator rebuilt. Blend speeds: walk {walk:0.0}, run {run:0.0}, sprint {sprint:0.0} m/s. Backup: {backup}");
    }

    private static AnimatorState Add(AnimatorStateMachine machine, string name, string guid, float speed = 1f)
    {
        AnimatorState state = machine.AddState(name);
        state.motion = Clip(guid);
        state.speed = speed;
        return state;
    }

    private static AnimationClip Clip(string guid) =>
        AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GUIDToAssetPath(guid))
            .OfType<AnimationClip>()
            .First(c => !c.name.StartsWith("__preview__"));

    private static float NaturalSpeed(string guid, float fallback)
    {
        Vector3 v = Clip(guid).averageSpeed;
        float speed = new Vector2(v.x, v.z).magnitude;
        return speed > 0.3f ? speed : fallback;
    }

    private static void ConfigureClip(string guid, bool loop)
    {
        var importer = (ModelImporter)AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(guid));
        ModelImporterClipAnimation[] clips = importer.clipAnimations.Length > 0
            ? importer.clipAnimations
            : importer.defaultClipAnimations;

        foreach (var clip in clips)
        {
            clip.loopTime = loop;
            clip.lockRootHeightY = true;      // stops the kneel floating with root motion off
            clip.keepOriginalPositionY = true;
        }
        importer.clipAnimations = clips;
        importer.SaveAndReimport();
    }
}
