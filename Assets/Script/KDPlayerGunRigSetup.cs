using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Animations.Rigging;

public static class KDPlayerGunRigSetup
{
    [MenuItem("Tools/Kill Dream/Set up selected player's gun rig")]
    private static void Setup()
    {
        if (Application.isPlaying) { Debug.LogWarning("Exit Play Mode first."); return; }
        var player = Selection.activeGameObject != null ? Selection.activeGameObject.GetComponentInParent<fpsmovement>() : null;
        if (player == null || EditorUtility.IsPersistent(player))
        { Debug.LogWarning("Select the player instance in the Hierarchy."); return; }

        Transform root = player.transform;
        Animator animator = player.GetComponent<Animator>();
        Camera camera = player.Camera != null ? player.Camera : player.GetComponentInChildren<Camera>(true);
        if (animator == null || camera == null)
        { Debug.LogError("The player root needs its body Animator and a player camera.", player); return; }

        Transform[] bones = root.GetComponentsInChildren<Transform>(true);
        string[] names = { "arm.L", "fore_arm.L", "hand.L", "arm.R", "fore_arm.R", "hand.R" };
        Transform[] chain = Array.ConvertAll(names, name => Array.Find(bones, t => t.name == name));
        for (int i = 0; i < chain.Length; i++)
            if (chain[i] == null) { Debug.LogError("Missing player bone " + names[i], player); return; }
        if (camera.transform.IsChildOf(chain[2]) || camera.transform.IsChildOf(chain[5]))
        { Debug.LogError("The gun camera must be independent of the wrists.", camera); return; }

        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Set up player gun rig");
        Transform layer = Child(root, "RigLayer", Vector3.zero);
        Animator empty = layer.GetComponent<Animator>();
        if (empty != null && empty.runtimeAnimatorController == null && empty.avatar == null)
            Undo.DestroyObjectImmediate(empty);

        Rig rig = Component<Rig>(layer);
        rig.weight = 1f;
        var driver = Component<WeaponHandIK>(root);
        Transform anchor = Child(camera.transform, "Gun Hip Anchor", new Vector3(0.15f, -0.21f, 0.28f));
        driver.gunHolder = Child(anchor, "Gun ADS Holder", Vector3.zero);
        driver.leftArmIK = Arm(layer, camera.transform, "LeftHandIK", chain, 0, out driver.leftHandTarget);
        driver.rightArmIK = Arm(layer, camera.transform, "RightHandIK", chain, 3, out driver.rightHandTarget);
        var builder = Component<RigBuilder>(root);
        var existing = builder.layers.FirstOrDefault(l => l.rig == rig);
        if (existing == null) builder.layers.Add(new RigLayer(rig));
        else existing.active = true;
        builder.enabled = true;
        foreach (var obj in new UnityEngine.Object[] { rig, driver, driver.leftArmIK, driver.rightArmIK, builder })
        {
            PrefabUtility.RecordPrefabInstancePropertyModifications(obj);
            EditorUtility.SetDirty(obj);
        }
        Undo.CollapseUndoOperations(group);
        EditorSceneManager.MarkSceneDirty(player.gameObject.scene);
        Debug.Log("Gun rig ready on " + player.name + ". Save the scene and equip the SMG.", player);
    }

    private static TwoBoneIKConstraint Arm(Transform layer, Transform camera, string name, Transform[] chain, int i, out Transform target)
    {
        var arm = Component<TwoBoneIKConstraint>(Child(layer, name, Vector3.zero));
        target = Child(layer, name + " Target", Vector3.zero);
        target.SetPositionAndRotation(chain[i+2].position, chain[i+2].rotation);
        var data = arm.data;
        data.root = chain[i]; data.mid = chain[i+1]; data.tip = chain[i+2]; data.target = target;
        data.hint = Child(camera, name + " Elbow Hint", new Vector3(i == 0 ? -0.36f : 0.36f, -0.48f, -0.10f));
        data.hintWeight = 0.65f;
        data.targetPositionWeight = 1f; data.targetRotationWeight = 1f;
        data.maintainTargetPositionOffset = false; data.maintainTargetRotationOffset = false;
        arm.data = data; arm.weight = 0f;
        return arm;
    }

    private static T Component<T>(Transform t) where T : UnityEngine.Component
    {
        var component = t.GetComponent<T>();
        if (component == null) return Undo.AddComponent<T>(t.gameObject);
        Undo.RecordObject(component, "Configure gun rig");
        return component;
    }

    private static Transform Child(Transform parent, string name, Vector3 position)
    {
        var found = parent.Find(name);
        if (found != null) return found;
        var obj = new GameObject(name);
        Undo.RegisterCreatedObjectUndo(obj, "Create " + name);
        obj.transform.SetParent(parent, false);
        obj.transform.localPosition = position;
        return obj.transform;
    }
}
