#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace KillDream.EditorTools
{
    public sealed class KDAkaiAttackSetup : EditorWindow
    {
        private string Folder => Path.GetDirectoryName(AssetDatabase.GetAssetPath(enemyPrefab)).Replace('\\', '/');
        private AnimationClip idleClip;
        private GameObject enemyPrefab;
        private GameObject akaiModel;
        private AnimatorController controller;
        private AnimationClip originalAttack;
        private BlendTree attackTree;
        private AnimationClip[] attacks;
        private float[] contactTimes;
        [SerializeField] private UnityEngine.Object crossPunch;
        [SerializeField] private UnityEngine.Object kicking;

        [MenuItem("Tools/Kill Dream/Build Akai Attack Prefab")]
        private static void Open() => GetWindow<KDAkaiAttackSetup>("Akai Attack Setup");

        private void OnEnable()
        {
            string editorDirectory = Path.GetDirectoryName(AssetDatabase.GetAssetPath(MonoScript.FromScriptableObject(this)));
            string packageDirectory = Path.GetDirectoryName(editorDirectory).Replace('\\', '/');
            enemyPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(packageDirectory + "/Akai Setup.prefab");
            akaiModel = AssetDatabase.LoadAssetAtPath<GameObject>(
                AssetDatabase.GUIDToAssetPath("963b86ab0773a7c45a415753c7c5d6ac"));
            if (enemyPrefab == null)
                enemyPrefab = FindUniqueNamedAsset("Akai Setup", "Prefab", ".prefab");
            if (crossPunch == null) crossPunch = FindAttack("Cross Punch", "4d8cd342a36558869880eac2288b635b");
            if (kicking == null) kicking = FindAttack("Kicking", "6470f33bf55e56368ddcd4d9443de3b0");
            ReadClips();
        }

        private void ReadClips()
        {
            if (enemyPrefab == null) return;
            var ai = enemyPrefab.GetComponentInChildren<EnemyAI>(true);
            var rig = ai != null ? ai.GetComponentInChildren<Animator>(true) : null;
            var source = rig != null ? rig.runtimeAnimatorController as AnimatorController : null;
            if (source == null || source.layers.Length == 0) return;
            var states = source.layers[0].stateMachine.states;
            idleClip = source.animationClips.FirstOrDefault(c => c.name.Equals("idle", StringComparison.OrdinalIgnoreCase));
            if (idleClip == null)
            {
                var idle = Array.Find(states, s => s.state.name.IndexOf("idle", StringComparison.OrdinalIgnoreCase) >= 0);
                if (idle.state != null) idleClip = idle.state.motion as AnimationClip;
            }
            var melee = Array.Find(states, s => s.state.name == "MeleeAttack").state;
            if (melee != null && melee.motion is BlendTree tree && tree.children.Length > 0)
                originalAttack = tree.children[0].motion as AnimationClip;
            if (originalAttack == null)
                originalAttack = source.animationClips.FirstOrDefault(c =>
                    string.Equals(c.name, "M_Attack", StringComparison.OrdinalIgnoreCase));
            if (originalAttack == null)
            {
                var attack = Array.Find(states, s => s.state.name.IndexOf("attack", StringComparison.OrdinalIgnoreCase) >= 0 &&
                    s.state.motion is AnimationClip).state;
                if (attack != null) originalAttack = attack.motion as AnimationClip;
            }
        }

        private void OnGUI()
        {
            EditorGUILayout.LabelField("Cross Punch and Kicking must move Akai. The existing attack is optional and is kept when it passes the same test.", EditorStyles.wordWrappedLabel);
            var selected = (GameObject)EditorGUILayout.ObjectField("Setup prefab", enemyPrefab, typeof(GameObject), false);
            if (selected != enemyPrefab) { enemyPrefab = selected; ReadClips(); }
            idleClip = (AnimationClip)EditorGUILayout.ObjectField("Idle pose clip", idleClip, typeof(AnimationClip), false);
            akaiModel = (GameObject)EditorGUILayout.ObjectField("Akai model FBX", akaiModel, typeof(GameObject), false);
            originalAttack = (AnimationClip)EditorGUILayout.ObjectField("Existing attack", originalAttack, typeof(AnimationClip), false);
            crossPunch = EditorGUILayout.ObjectField("Cross Punch", crossPunch, typeof(UnityEngine.Object), false);
            kicking = EditorGUILayout.ObjectField("Kicking", kicking, typeof(UnityEngine.Object), false);
            if (!crossPunch || !kicking)
                EditorGUILayout.HelpBox("Drag each missing FBX or its child animation clip from Project.", MessageType.Info);
            if (enemyPrefab == null) EditorGUILayout.HelpBox("Drag Akai Setup.prefab from Project into Setup prefab.", MessageType.Error);
            using (new EditorGUI.DisabledScope(!enemyPrefab || !akaiModel || !idleClip || !crossPunch || !kicking || EditorApplication.isPlayingOrWillChangePlaymode))
                if (GUILayout.Button("Build and check prefab")) Build();
        }

        private static GameObject FindUniqueNamedAsset(string name, string type, string extension)
        {
            var paths = AssetDatabase.FindAssets("t:" + type + " " + name, new[] { "Assets" })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(path => Path.GetFileName(path).Equals(name + extension, StringComparison.OrdinalIgnoreCase))
                .Take(2).ToArray();
            return paths.Length == 1 ? AssetDatabase.LoadAssetAtPath<GameObject>(paths[0]) : null;
        }

        private static GameObject FindAttack(string name, string packageGuid)
        {
            string path = AssetDatabase.GUIDToAssetPath(packageGuid);
            var model = string.IsNullOrEmpty(path) ? null : AssetDatabase.LoadAssetAtPath<GameObject>(path);
            return model != null ? model : FindUniqueNamedAsset(name, "Model", ".fbx");
        }

        private static AnimationClip ResolveAttack(UnityEngine.Object asset, string label)
        {
            if (asset == null)
                throw new InvalidOperationException("Choose the " + label + " FBX or its animation clip in the setup window.");
            string path = AssetDatabase.GetAssetPath(asset);
            var clip = asset as AnimationClip;
            if (clip == null)
            {
                var importer = AssetImporter.GetAtPath(path) as ModelImporter;
                if (importer == null)
                    throw new InvalidOperationException(label + ": select an FBX or AnimationClip. Selected: " + path);
                if (!importer.importAnimation)
                    throw new InvalidOperationException(path + ": enable Import Animation in the Animation tab and click Apply.");
                var clips = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>()
                    .Where(c => !c.name.StartsWith("__preview__", StringComparison.OrdinalIgnoreCase)).ToArray();
                if (clips.Length == 0)
                    throw new InvalidOperationException(path + ": no imported clips. Check the Animation tab and import messages.");
                var usable = clips.Where(c => c.humanMotion && c.length > 0f).ToArray();
                if (usable.Length > 1)
                    throw new InvalidOperationException(path + ": expand this FBX in Project and drag the desired child clip into " + label + ".");
                if (usable.Length == 1) return usable[0];
                throw new InvalidOperationException(path + ": no playable Humanoid clip. Check Rig > Humanoid, validate the Avatar, and click Apply.");
            }
            if (!clip.humanMotion || clip.length <= 0f || clip.name.StartsWith("__preview__", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException(label + ": " + clip.name + " in " + path + " must be a playable Humanoid clip.");
            return clip;
        }

        private AnimatorController BuildController(AnimatorController source, string path)
        {
            var punch = ResolveAttack(crossPunch, "Cross Punch");
            var kick = ResolveAttack(kicking, "Kicking");
            if (!AssetDatabase.CopyAsset(AssetDatabase.GetAssetPath(source), path))
                throw new InvalidOperationException("Failed to copy the enemy controller.");
            var copy = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            if (copy.layers.Length == 0 || copy.layers[0].name != "Base Layer")
                throw new InvalidOperationException("EnemyAI expects a controller with Base Layer as layer zero.");
            if (copy.parameters.Any(p => p.name == "AttackBlend" && p.type != AnimatorControllerParameterType.Float))
                throw new InvalidOperationException("AttackBlend must be a Float.");
            if (!copy.parameters.Any(p => p.name == "AttackBlend"))
                copy.AddParameter("AttackBlend", AnimatorControllerParameterType.Float);
            var machine = copy.layers[0].stateMachine;
            var hold = Array.Find(machine.states, c => c.state.name == "TakedownIdle").state;
            if (hold == null) hold = machine.AddState("TakedownIdle");
            hold.motion = idleClip;
            // Controllers with state-specific death transitions also need a route out of the hold.
            var death = Array.Find(machine.states, c =>
                string.Equals(c.state.name, "Death", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(c.state.name, "Dead", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(c.state.name, "Dying", StringComparison.OrdinalIgnoreCase)).state;
            if (death == null)
            {
                foreach (var entry in machine.states)
                {
                    var transition = Array.Find(entry.state.transitions, t => t.destinationState != null &&
                        Array.Exists(t.conditions, c => c.parameter == "IsDead" && c.mode == AnimatorConditionMode.If));
                    if (transition != null) { death = transition.destinationState; break; }
                }
            }
            if (death != null && copy.parameters.Any(p => p.name == "IsDead" && p.type == AnimatorControllerParameterType.Bool))
            {
                var deathTransition = hold.AddTransition(death);
                deathTransition.hasExitTime = false;
                deathTransition.hasFixedDuration = true;
                deathTransition.duration = 0.06f;
                deathTransition.AddCondition(AnimatorConditionMode.If, 0f, "IsDead");
                EditorUtility.SetDirty(deathTransition);
            }
            else
            {
                var resume = hold.AddTransition(machine.defaultState);
                resume.hasExitTime = true;
                resume.exitTime = 0.01f;
                resume.duration = 0f;
                EditorUtility.SetDirty(resume);
            }
            EditorUtility.SetDirty(hold);
            var recovery = machine.defaultState;
            var state = Array.Find(machine.states, child => child.state.name == "MeleeAttack").state;
            if (recovery == null || recovery == state)
                throw new InvalidOperationException("The original controller needs a default locomotion or idle state.");
            if (state == null) state = machine.AddState("MeleeAttack");
            var tree = new BlendTree
            {
                name = "Akai Attack Variants",
                blendType = BlendTreeType.Simple1D,
                blendParameter = "AttackBlend",
                useAutomaticThresholds = false
            };
            AssetDatabase.AddObjectToAsset(tree, copy);
            if (punch == kick) throw new InvalidOperationException("Choose two different clips for Cross Punch and Kicking.");
            attackTree = tree;
            SetAttackList(originalAttack == punch || originalAttack == kick ? null : originalAttack, punch, kick);
            state.motion = tree;
            state.speedParameterActive = false;
            state.speed = 1.6f;
            if (!state.transitions.Any(t => t.hasExitTime && t.conditions.Length == 0))
            {
                var exit = state.AddTransition(recovery);
                exit.hasExitTime = true;
                exit.exitTime = 0.98f;
                exit.hasFixedDuration = true;
                exit.duration = 0.08f;
                EditorUtility.SetDirty(exit);
            }
            EditorUtility.SetDirty(state);
            EditorUtility.SetDirty(tree);
            EditorUtility.SetDirty(machine);
            EditorUtility.SetDirty(copy);
            AssetDatabase.SaveAssets();
            return copy;
        }

        private void SetAttackList(AnimationClip first, AnimationClip punch, AnimationClip kick)
        {
            attacks = first == null ? new[] { punch, kick } : new[] { first, punch, kick };
            contactTimes = first == null ? new[] { 34f / 60f, 31f / 48f } : new[] { 0.38f, 34f / 60f, 31f / 48f };
            attackTree.children = Array.Empty<ChildMotion>();
            for (int i = 0; i < attacks.Length; i++) attackTree.AddChild(attacks[i], i);
            EditorUtility.SetDirty(attackTree);
        }

        // Old clips recorded from a parent object can address the child Animator by path.
        // Only remap when all float curves explicitly name the same Animator and the
        // destination is unambiguous. Keep this copy inside the generated controller.
        private AnimationClip RebindLegacyAnimator(string animatorName)
        {
            var bindings = AnimationUtility.GetCurveBindings(originalAttack);
            if (bindings.Length == 0 || AnimationUtility.GetObjectReferenceCurveBindings(originalAttack).Length != 0)
                return null;
            string path = bindings[0].path;
            if (string.IsNullOrEmpty(path) || Path.GetFileName(path).Trim() != animatorName.Trim() ||
                bindings.Any(b => b.type != typeof(Animator) || b.path != path))
                return null;
            var copy = Instantiate(originalAttack);
            copy.name = originalAttack.name + " (Akai)";
            foreach (var binding in bindings)
            {
                var curve = AnimationUtility.GetEditorCurve(originalAttack, binding);
                var root = binding;
                root.path = string.Empty;
                AnimationUtility.SetEditorCurve(copy, binding, null);
                AnimationUtility.SetEditorCurve(copy, root, curve);
            }
            AssetDatabase.AddObjectToAsset(copy, controller);
            EditorUtility.SetDirty(copy);
            return copy;
        }

        private void Build()
        {
            var scene = EditorSceneManager.NewPreviewScene();
            string controllerPath = null;
            bool saved = false;
            try
            {
                string original = AssetDatabase.GetAssetPath(enemyPrefab);
                string modelPath = AssetDatabase.GetAssetPath(akaiModel);
                if (!original.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase) ||
                    PrefabUtility.GetPrefabAssetType(akaiModel) != PrefabAssetType.Model)
                    throw new InvalidOperationException("Select the enemy .prefab and the original Akai model FBX in the Project window.");
                var avatar = AssetDatabase.LoadAllAssetsAtPath(modelPath).OfType<Avatar>().FirstOrDefault(a => a.isHuman && a.isValid);
                if (avatar == null)
                    throw new InvalidOperationException(modelPath + " needs a valid Humanoid Avatar. Open its Rig tab, configure the mapping and Apply.");

                var source = enemyPrefab.GetComponentInChildren<EnemyAI>(true)?.GetComponentInChildren<Animator>(true);
                if (source == null || !(source.runtimeAnimatorController is AnimatorController originalController))
                    throw new InvalidOperationException("The source enemy controller is missing. Open this tool inside the original Kill Dream project.");
                controllerPath = AssetDatabase.GenerateUniqueAssetPath(Folder + "/Akai Melee.controller");
                controller = BuildController(originalController, controllerPath);
                // Test a disposable instance so sampled poses cannot be saved as prefab overrides.
                bool useSourceRig = false;
                bool optionalPassed;
                try { optionalPassed = TestInstance(scene, avatar, false); }
                catch (RigFailure ex)
                {
                    Debug.Log("Akai: " + ex.Message + " Testing the original Akai FBX skeleton with its own skin.");
                    useSourceRig = true;
                    optionalPassed = TestInstance(scene, avatar, true);
                }

                if (!optionalPassed)
                {
                    AnimationClip punch = attacks[1], kick = attacks[2];
                    var rebound = RebindLegacyAnimator(source.gameObject.name);
                    if (rebound != null)
                    {
                        SetAttackList(rebound, punch, kick);
                        optionalPassed = TestInstance(scene, avatar, useSourceRig);
                    }
                    if (!optionalPassed)
                    {
                        SetAttackList(null, punch, kick);
                        if (rebound != null) DestroyImmediate(rebound, true);
                        TestInstance(scene, avatar, useSourceRig);
                        Debug.LogWarning("Akai: omitted " + originalAttack.name +
                            " from this controller's attack list. Its preview did not pass. Using Cross Punch and Kicking.");
                    }
                    AssetDatabase.SaveAssets();
                }
                var clean = (GameObject)PrefabUtility.InstantiatePrefab(enemyPrefab, scene);
                Configure(clean, avatar, useSourceRig);
                string dir = Path.GetDirectoryName(original).Replace('\\', '/');
                string path = AssetDatabase.GenerateUniqueAssetPath(dir + "/KD_Akai_Melee.prefab");
                var result = PrefabUtility.SaveAsPrefabAsset(clean, path, out bool success);
                if (!success || result == null) throw new InvalidOperationException("Unity could not save " + path);
                saved = true;
                EditorGUIUtility.PingObject(result);
                Selection.activeObject = result;
                Debug.Log("Saved " + path + ". Verified attacks: " + string.Join(", ", attacks.Select(c => c.name)) + ". Rig: " +
                    (useSourceRig ? "original Akai FBX child." : "existing enemy hierarchy."), result);
            }
            catch (Exception ex) { Debug.LogException(ex); }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
                if (!saved && controllerPath != null) AssetDatabase.DeleteAsset(controllerPath);
            }
        }

        private sealed class RigFailure : Exception
        {
            public RigFailure(string message) : base(message) { }
        }

        private bool TestInstance(Scene scene, Avatar avatar, bool sourceRig)
        {
            var clone = (GameObject)PrefabUtility.InstantiatePrefab(enemyPrefab, scene);
            try
            {
                Animator rig = Configure(clone, avatar, sourceRig);
                rig.fireEvents = false;
                rig.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                rig.Rebind();
                rig.Update(0f);
                if (!rig.isHuman || rig.GetBoneTransform(HumanBodyBones.Hips) == null)
                    throw new RigFailure("The Avatar could not resolve the hips on " + rig.name + ".");
                int state = Animator.StringToHash("Base Layer.MeleeAttack");
                if (!rig.HasState(0, state) || !rig.parameters.Any(p => p.name == "AttackBlend" && p.type == AnimatorControllerParameterType.Float))
                    throw new InvalidOperationException("The generated controller has no usable Base Layer.MeleeAttack.");
                var skins = AkaiSkins(rig.gameObject);
                if (skins.Length == 0) throw new RigFailure("No active Akai skinned mesh under the driven Animator.");
                bool optionalPassed = true;
                var failures = new System.Collections.Generic.List<string>();
                var baked = new Mesh();
                try
                {
                    for (int slot = 0; slot < attacks.Length; slot++)
                    {
                        rig.SetFloat("AttackBlend", slot);
                        rig.Play(state, 0, 0f);
                        rig.Update(0f);
                        var info = rig.GetCurrentAnimatorClipInfo(0).FirstOrDefault(c => c.weight > 0.95f);
                        bool optional = attacks.Length == 3 && slot == 0;
                        if (info.clip != attacks[slot])
                        {
                            if (optional) optionalPassed = false;
                            else failures.Add(attacks[slot].name + ": wrong active clip at threshold " + slot);
                            continue;
                        }
                        var start = skins.Select(s => Sample(s, baked, clone.transform)).ToArray();
                        float farthest = 0f;
                        for (int step = 1; step <= 16; step++)
                        {
                            rig.Play(state, 0, step * 0.05f);
                            rig.Update(0f);
                            for (int j = 0; j < skins.Length; j++)
                            {
                                var pose = Sample(skins[j], baked, clone.transform);
                                for (int k = 0; k < pose.Length; k++)
                                    farthest = Mathf.Max(farthest, Vector3.Distance(start[j][k], pose[k]));
                            }
                        }
                        if (farthest < 0.025f)
                        {
                            if (optional) optionalPassed = false;
                            else failures.Add(info.clip.name + ": maximum sampled mesh displacement " + farthest.ToString("F4"));
                        }
                    }
                }
                finally { DestroyImmediate(baked); }
                if (failures.Count > 0) throw new RigFailure(string.Join("; ", failures));
                return optionalPassed;
            }
            finally { DestroyImmediate(clone); }
        }

        private static Vector3[] Sample(SkinnedMeshRenderer skin, Mesh baked, Transform enemyRoot)
        {
            skin.BakeMesh(baked);
            var points = baked.vertices;
            var matrix = enemyRoot.worldToLocalMatrix * skin.localToWorldMatrix;
            int count = Mathf.Min(384, points.Length);
            var sample = new Vector3[count];
            for (int i = 0; i < count; i++) sample[i] = matrix.MultiplyPoint3x4(points[(int)((long)i * points.Length / count)]);
            return sample;
        }

        private SkinnedMeshRenderer[] AkaiSkins(GameObject root)
        {
            var modelMeshes = akaiModel.GetComponentsInChildren<SkinnedMeshRenderer>(true).Select(s => s.sharedMesh).ToArray();
            return root.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                .Where(s => s.enabled && s.gameObject.activeInHierarchy && s.sharedMesh != null && modelMeshes.Contains(s.sharedMesh)).ToArray();
        }

        private Animator Configure(GameObject root, Avatar avatar, bool sourceRig)
        {
            var enemies = root.GetComponentsInChildren<EnemyAI>(true);
            if (enemies.Length != 1 || enemies[0].GetType() != typeof(EnemyAI))
                throw new InvalidOperationException("Select the original prefab containing one base melee EnemyAI.");
            var ai = enemies[0];
            var data = new SerializedObject(ai);
            var binding = data.FindProperty("animationAnimator");
            var contacts = data.FindProperty("meleeContactTimes");
            if (binding == null || contacts == null) throw new InvalidOperationException("This prefab needs the updated melee EnemyAI.cs.");
            var oldAnimator = binding.objectReferenceValue as Animator;
            if (oldAnimator == null) oldAnimator = ai.GetComponent<Animator>();
            if (oldAnimator == null) oldAnimator = ai.GetComponentInChildren<Animator>(true);
            if (oldAnimator == null) throw new InvalidOperationException("Could not find an Animator on the original enemy.");
            Animator rig = oldAnimator;
            if (sourceRig)
            {
                var oldSkins = AkaiSkins(ai.gameObject);
                if (oldSkins.Length == 0)
                    throw new InvalidOperationException("The visible enemy mesh does not match the selected Akai FBX. Select the model that supplied the enemy's mesh.");
                var model = (GameObject)PrefabUtility.InstantiatePrefab(akaiModel, root.scene);
                model.transform.SetParent(oldAnimator.transform, false);
                model.transform.localPosition = Vector3.zero;
                model.transform.localRotation = Quaternion.identity;
                model.name = "Akai Visual";
                rig = model.GetComponent<Animator>();
                if (rig == null) throw new InvalidOperationException("The source Akai FBX has no root Animator.");
                foreach (var part in model.GetComponentsInChildren<Transform>(true))
                {
                    part.gameObject.layer = oldAnimator.gameObject.layer;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(part.gameObject);
                }
                foreach (var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    var old = oldSkins.FirstOrDefault(s => s.sharedMesh == skin.sharedMesh);
                    if (old != null) skin.sharedMaterials = old.sharedMaterials;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(skin);
                }
                foreach (var skin in oldSkins)
                {
                    skin.enabled = false;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(skin);
                }
                oldAnimator.enabled = false;
                PrefabUtility.RecordPrefabInstancePropertyModifications(oldAnimator);
                PrefabUtility.RecordPrefabInstancePropertyModifications(model.transform);
                PrefabUtility.RecordPrefabInstancePropertyModifications(model);
            }
            rig.enabled = true;
            rig.avatar = avatar;
            rig.runtimeAnimatorController = controller;
            rig.applyRootMotion = false;
            PrefabUtility.RecordPrefabInstancePropertyModifications(rig);
            binding.objectReferenceValue = rig;
            data.FindProperty("takedownIdleState").stringValue = "Base Layer.TakedownIdle";
            data.FindProperty("attackCooldown").floatValue = 0.35f;
            data.FindProperty("attackVariationCount").intValue = attacks.Length;
            contacts.arraySize = contactTimes.Length;
            for (int i = 0; i < contactTimes.Length; i++)
                contacts.GetArrayElementAtIndex(i).floatValue = contactTimes[i];
            data.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.RecordPrefabInstancePropertyModifications(ai);
            return rig;
        }
    }
}
#endif
