using System;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace KillDream.Editor
{
    public sealed class KDMeleeBlendSetup : EditorWindow
    {
        [SerializeField] private AnimatorController source;
        [SerializeField] private AnimationClip first;
        [SerializeField] private AnimationClip second;
        [SerializeField] private AnimationClip third;

        [SerializeField] private AnimationClip jog;
        [SerializeField] private AnimationClip run;
        [SerializeField] private int chaseStateIndex;

        [MenuItem("Tools/Kill Dream/Build Melee Blend Tree")]
        private static void Open()
        {
            GetWindow<KDMeleeBlendSetup>("Melee Blend Tree");
        }

        private void OnGUI()
        {
            EditorGUILayout.HelpBox("Choose the controller currently on the enemy and two or three non-looping attack clips. This creates a controller copy next to the original.", MessageType.Info);
            source = (AnimatorController)EditorGUILayout.ObjectField("Enemy Controller", source, typeof(AnimatorController), false);
            first = ClipField("Attack 0", first);
            second = ClipField("Attack 1", second);
            third = ClipField("Attack 2 (optional)", third);

            var states = source != null && source.layers.Length > 0
                ? source.layers[0].stateMachine.states : Array.Empty<ChildAnimatorState>();
            string[] options = new string[states.Length + 1];
            options[0] = "Keep current chase animation";
            for (int i = 0; i < states.Length; i++) options[i + 1] = states[i].state.name;
            chaseStateIndex = EditorGUILayout.Popup("Existing chase state", Mathf.Clamp(chaseStateIndex, 0, states.Length), options);
            if (chaseStateIndex > 0)
            {
                jog = ClipField("Chase jog (looping)", jog);
                run = ClipField("Chase run (looping)", run);
            }

            using (new EditorGUI.DisabledScope(source == null || first == null || second == null || (chaseStateIndex > 0 && (jog == null || run == null))))
            {
                if (GUILayout.Button("Create Melee Controller"))
                    CreateController();
            }
        }

        private static AnimationClip ClipField(string label, AnimationClip clip)
        {
            return (AnimationClip)EditorGUILayout.ObjectField(label, clip, typeof(AnimationClip), false);
        }

        private void CreateController()
        {
            var layers = source.layers;
            if (layers.Length == 0 || layers[0].name != "Base Layer" || layers[0].stateMachine.defaultState == null)
            {
                ShowNotification(new GUIContent("Select a controller with a Base Layer and a default state."));
                return;
            }

            foreach (var child in layers[0].stateMachine.states)
                if (child.state.name == "MeleeAttack")
                {
                    ShowNotification(new GUIContent("Select the original controller. MeleeAttack already exists."));
                    return;
                }

            foreach (var parameter in source.parameters)
                if ((parameter.name == "AttackBlend" || (chaseStateIndex > 0 && parameter.name == "MoveSpeed")) && parameter.type != AnimatorControllerParameterType.Float)
                {
                    ShowNotification(new GUIContent(parameter.name + " must be a Float."));
                    return;
                }

            string original = AssetDatabase.GetAssetPath(source);
            string directory = Path.GetDirectoryName(original);
            string path = AssetDatabase.GenerateUniqueAssetPath((directory + "/" + source.name + "_Melee.controller").Replace('\\', '/'));
            if (!AssetDatabase.CopyAsset(original, path))
            {
                Debug.LogError("Could not copy the controller. Select a writable controller under Assets.");
                return;
            }

            try
            {
                var copy = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
                var machine = copy.layers[0].stateMachine;
                if (!Array.Exists(copy.parameters, p => p.name == "AttackBlend"))
                    copy.AddParameter("AttackBlend", AnimatorControllerParameterType.Float);

                var tree = new BlendTree
                {
                    name = "Melee Variants",
                    blendType = BlendTreeType.Simple1D,
                    blendParameter = "AttackBlend",
                    useAutomaticThresholds = false
                };
                AssetDatabase.AddObjectToAsset(tree, copy);
                tree.AddChild(first, 0f);
                tree.AddChild(second, 1f);
                if (third != null) tree.AddChild(third, 2f);

                if (chaseStateIndex > 0)
                {
                    if (!Array.Exists(copy.parameters, p => p.name == "MoveSpeed"))
                        copy.AddParameter("MoveSpeed", AnimatorControllerParameterType.Float);
                    var chaseTree = new BlendTree
                    {
                        name = "Chase Speed",
                        blendType = BlendTreeType.Simple1D,
                        blendParameter = "MoveSpeed",
                        useAutomaticThresholds = false
                    };
                    AssetDatabase.AddObjectToAsset(chaseTree, copy);
                    chaseTree.AddChild(jog, 2.5f);
                    chaseTree.AddChild(run, 6.5f);
                    string chaseStateName = layers[0].stateMachine.states[chaseStateIndex - 1].state.name;
                    var chaseState = Array.Find(machine.states, child => child.state.name == chaseStateName).state;
                    chaseState.motion = chaseTree;
                    EditorUtility.SetDirty(chaseTree);
                    EditorUtility.SetDirty(chaseState);
                }

                var state = machine.AddState("MeleeAttack");
                state.motion = tree;
                var recover = state.AddTransition(machine.defaultState);
                recover.hasExitTime = true;
                recover.exitTime = 0.97f;
                recover.hasFixedDuration = true;
                recover.duration = 0.08f;

                EditorUtility.SetDirty(tree);
                EditorUtility.SetDirty(state);
                EditorUtility.SetDirty(recover);
                EditorUtility.SetDirty(machine);
                EditorUtility.SetDirty(copy);
                AssetDatabase.SaveAssets();
                EditorGUIUtility.PingObject(copy);
                Debug.Log("Assign " + path + " to the melee enemy Animator. Set Attack Variation Count to " + (third == null ? 2 : 3) + ".", copy);
            }
            catch
            {
                AssetDatabase.DeleteAsset(path);
                throw;
            }
        }
    }
}
