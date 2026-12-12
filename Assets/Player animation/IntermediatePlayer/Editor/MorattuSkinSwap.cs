using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace KillDream.EditorTools
{
    internal static class MorattuSkinSwap
    {
        const string Body = "Ch36";
        const string Head = "Intermediate_Headgear";

        [MenuItem("Tools/Kill Dream/Apply Intermediate Skin to Selected Player")]
        static void Apply()
        {
            var selected = Selection.activeGameObject;
            if (EditorApplication.isPlayingOrWillChangePlaymode || !selected || !selected.scene.IsValid())
            {
                Debug.LogWarning("In Edit Mode select the player in the Hierarchy or open its prefab and select its root.");
                return;
            }
            try { ApplyTo(selected); }
            catch (InvalidOperationException error) { Debug.LogError(error.Message, selected); }
        }

        static void ApplyTo(GameObject player)
        {
            var candidates = player.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                .Where(r => r.name == Body && r.sharedMesh).ToArray();
            if (candidates.Length != 1)
                throw new InvalidOperationException("Select the player's original Ch36 renderer in the Hierarchy, or its containing player.");
            var destination = candidates[0];
            var paths = AssetDatabase.FindAssets("Intermediate_Morattu_Rig t:Model")
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => p.EndsWith("/Intermediate_Morattu_Rig.fbx", StringComparison.OrdinalIgnoreCase)).ToArray();
            if (paths.Length != 1) throw new InvalidOperationException("Expected one Intermediate_Morattu_Rig.fbx in Assets.");
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(paths[0]);
            var skins = model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            var body = skins.Single(r => r.name == Body);
            var head = skins.Single(r => r.name == Head);
            var originalBones = destination.bones;
            var pelvis = originalBones.FirstOrDefault(b => b && b.name == "hip");
            if (!pelvis || !pelvis.parent)
                throw new InvalidOperationException("The selected Ch36 must expose the Morattu hip and root bones. Check Rig > Optimize Game Objects.");
            var lookup = new Dictionary<string,Transform>();
            foreach (var bone in pelvis.parent.GetComponentsInChildren<Transform>(true))
            {
                // Attachments can contain their own rigs. Only resolve original paths.
                lookup[AnimationUtility.CalculateTransformPath(bone, pelvis.parent)] = bone;
            }
            var sourceRoot = body.bones.First(b => b && b.name == "hip").parent;
            Transform Map(Transform bone)
            {
                if (!bone) return null;
                if (bone == sourceRoot.parent) return pelvis.parent.parent;
                var path = AnimationUtility.CalculateTransformPath(bone, sourceRoot);
                if (!lookup.TryGetValue(path, out var match))
                    throw new InvalidOperationException("Missing Morattu bone on the selected player: " + path);
                return match;
            }
            var bodyBones = body.bones.Select(Map).ToArray();
            var headBones = head.bones.Select(Map).ToArray();
            var bodyRoot = Map(body.rootBone);
            var headRoot = Map(head.rootBone);
            // Test shared bind matrices before changing the live player.
            var oldBind = destination.sharedMesh.bindposes;
            var newBind = body.sharedMesh.bindposes;
            for (int i = 0; i < bodyBones.Length; i++)
            {
                int j = Array.IndexOf(originalBones, bodyBones[i]);
                if (j < 0 || j >= oldBind.Length) continue;
                for (int k = 0; k < 16; k++)
                    if (Mathf.Abs(oldBind[j][k] - newBind[i][k]) > 0.002f * Mathf.Max(1f, Mathf.Abs(oldBind[j][k])))
                        throw new InvalidOperationException("The renderer uses different bind transforms. Match both FBXs' scale, unit and axis import settings before applying.");
            }
            Transform headObject = destination.transform.Find(Head);
            if (headObject && !headObject.GetComponent<SkinnedMeshRenderer>())
                throw new InvalidOperationException("An unrelated object already uses the headgear name.");
            Undo.RecordObject(destination, "Swap Morattu body");
            var oldBounds = destination.localBounds;
            Copy(body, destination, bodyBones, bodyRoot);
            var bounds = destination.localBounds;
            bounds.Encapsulate(oldBounds);
            destination.localBounds = bounds;
            if (!headObject)
            {
                var go = new GameObject(Head);
                Undo.RegisterCreatedObjectUndo(go, "Add Intermediate headgear");
                go.transform.SetParent(destination.transform, false);
                go.layer = destination.gameObject.layer;
                headObject = go.transform;
            }
            var accessory = headObject.GetComponent<SkinnedMeshRenderer>();
            if (!accessory) accessory = Undo.AddComponent<SkinnedMeshRenderer>(headObject.gameObject);
            Undo.RecordObject(accessory, "Bind Intermediate headgear");
            Copy(head, accessory, headBones, headRoot);
            accessory.updateWhenOffscreen = destination.updateWhenOffscreen;
            PrefabUtility.RecordPrefabInstancePropertyModifications(destination);
            PrefabUtility.RecordPrefabInstancePropertyModifications(accessory);
            EditorSceneManager.MarkSceneDirty(destination.gameObject.scene);
            Debug.Log("Intermediate body and headgear bound to the existing player. Save the scene or prefab.", destination);
        }

        static void Copy(SkinnedMeshRenderer source, SkinnedMeshRenderer target, Transform[] bones, Transform root)
        {
            target.sharedMesh = source.sharedMesh;
            target.bones = bones;
            target.rootBone = root;
            target.sharedMaterials = source.sharedMaterials;
            target.localBounds = source.localBounds;
        }
    }
}
