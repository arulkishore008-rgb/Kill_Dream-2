using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace KillDream
{
    public sealed class KDKnifeGripCapture : EditorWindow
    {
        private Transform previewKnife;
        private GameObject player;

        [MenuItem("Tools/Kill Dream/Save Knife Grip")]
        private static void Open()
        {
            var window = GetWindow<KDKnifeGripCapture>("Save Knife Grip");
            window.previewKnife = Selection.activeTransform;
        }

        private void OnGUI()
        {
            previewKnife = (Transform)EditorGUILayout.ObjectField("Posed KnifeHand", previewKnife, typeof(Transform), true);
            player = (GameObject)EditorGUILayout.ObjectField("Gameplay player", player, typeof(GameObject), true);
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode || previewKnife == null || player == null))
                if (GUILayout.Button("Copy grip to player"))
                    try { CopyGrip(); }
                    catch (InvalidOperationException ex) { EditorUtility.DisplayDialog("Knife grip", ex.Message, "OK"); }
        }

        private void CopyGrip()
        {
            if (!player.scene.IsValid() || player.scene != previewKnife.gameObject.scene || previewKnife.IsChildOf(player.transform))
                throw new InvalidOperationException("Choose the knife on the posed copy and the separate Final Character from the same scene.");
            var owner = player.GetComponentInChildren<Inventorynew>(true);
            if (owner == null || previewKnife.GetComponentInChildren<KnifeEquippedMarker>(true) == null)
                throw new InvalidOperationException("Select the equipped knife prefab instance and a player containing Inventorynew.");
            Transform mount = previewKnife.parent;
            Transform sourceHand = mount != null ? mount.parent : null;
            if (sourceHand == null || sourceHand.name != "hand.R")
                throw new InvalidOperationException("Pick KnifeHand directly under hand.R / HandINT on KNIFE GRIP PLAYER.");

            var hands = player.GetComponentsInChildren<Transform>(true).Where(t => t.name == sourceHand.name && t.Find(mount.name) != null).ToArray();
            Transform hand = hands.FirstOrDefault(h => h.Find(mount.name) == owner.Hand);
            if (hand == null && hands.Length == 1) hand = hands[0];
            if (hand == null) throw new InvalidOperationException("Could not identify the matching hand.R / HandINT on Final Character.");

            var targets = new List<Transform>();
            var pose = new List<Quaternion>();
            string[] roots = { "index_1.R", "middle_1.R", "ring_1.R", "pinky_1.R", "thumb_1.R" };
            foreach (string root in roots)
            {
                Transform finger = sourceHand.Find(root);
                if (finger == null) throw new InvalidOperationException("Missing finger on posed hand: " + root);
                foreach (Transform joint in finger.GetComponentsInChildren<Transform>(true))
                {
                    string path = AnimationUtility.CalculateTransformPath(joint, sourceHand);
                    Transform target = hand.Find(path);
                    if (target == null) throw new InvalidOperationException("Missing matching joint on Final Character: " + path);
                    targets.Add(target);
                    pose.Add(joint.localRotation);
                }
            }

            var grip = owner.GetComponent<KDSavedKnifeGrip>();
            if (grip == null) grip = Undo.AddComponent<KDSavedKnifeGrip>(owner.gameObject);
            Undo.RecordObject(grip, "Save knife grip");
            grip.Capture(owner, hand.Find(mount.name), targets.ToArray(), pose.ToArray(), previewKnife);
            PrefabUtility.RecordPrefabInstancePropertyModifications(grip);
            EditorUtility.SetDirty(grip);
            EditorSceneManager.MarkSceneDirty(player.scene);
            EditorUtility.DisplayDialog("Knife grip saved", "Copied " + targets.Count + " joint rotations and the knife offset. Save the scene, disable the preview player, then equip the knife on Final Character.", "OK");
        }
    }
}
