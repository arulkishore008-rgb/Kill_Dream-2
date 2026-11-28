using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace KillDream.MeleeGuardTools
{
    internal sealed class KDMeleeGuardImport : AssetPostprocessor
    {
        private const string PrefabGuid = "04a0f80decce5735b2d35f5d1b404f5f";
        private static readonly string[] AttackFiles = { "Jab", "CrossPunch", "Kick" };

        private static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved,
            string[] movedFrom, bool didDomainReload)
        {
            string prefabPath = AssetDatabase.GUIDToAssetPath(PrefabGuid);
            if (string.IsNullOrEmpty(prefabPath)) return;
            string firstRun = "KillDream.MeleeGuard.Import.v1." + Application.dataPath;
            if (!imported.Contains(prefabPath) && !(didDomainReload && !SessionState.GetBool(firstRun, false)))
                return;
            SessionState.SetBool(firstRun, true);
            EditorApplication.delayCall -= Prepare;
            EditorApplication.delayCall += Prepare;
        }

        [MenuItem("Tools/Kill Dream/Test Melee Guard Attacks")]
        private static void Prepare()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            string path = AssetDatabase.GUIDToAssetPath(PrefabGuid);
            if (string.IsNullOrEmpty(path)) return;
            string folder = Path.GetDirectoryName(path).Replace('\\', '/') + "/";
            try
            {
                var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(folder + "Guard.controller");
                var states = controller.layers[0].stateMachine.states.Select(c => c.state).ToArray();
                var attack = states.Single(s => s.name == "MeleeAttack");
                var attacks = BindTree(folder, (BlendTree)attack.motion, AttackFiles);
                BindTree(folder, (BlendTree)states.Single(s => s.name == "Locomotion").motion, new[] { "Guard", "Walk", "Run" });
                foreach (string file in new[] { "Flinch", "Death" })
                {
                    var state = states.Single(s => s.name == file);
                    var clip = Clip(folder, file);
                    if (state.motion == clip) continue;
                    state.motion = clip;
                    EditorUtility.SetDirty(state);
                }
                AdaptMaterials(folder);
                AssetDatabase.SaveAssetIfDirty(controller);
                // Sub-assets such as blend trees can carry the dirty flag independently.
                foreach (var sub in AssetDatabase.LoadAllAssetsAtPath(folder + "Guard.controller"))
                    AssetDatabase.SaveAssetIfDirty(sub);

                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                var ai = prefab.GetComponentInChildren<EnemyAI>();
                if (ai == null || new SerializedObject(ai).FindProperty("meleeContactTimes") == null)
                    throw new InvalidOperationException("Install the EnemyAI.cs from the melee blend update in your existing project.");
                var scene = EditorSceneManager.NewPreviewScene();
                try
                {
                    var clone = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                    var animator = clone.GetComponentInChildren<Animator>();
                    if (animator == null || animator.avatar == null || !animator.avatar.isValid || !animator.isHuman ||
                        animator.runtimeAnimatorController != controller)
                        throw new InvalidOperationException("The Guard model must own a valid Humanoid Avatar and the packaged controller.");
                    animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                    animator.Rebind();
                    for (int i = 0; i < attacks.Length; i++) CheckAttack(animator, attacks[i], i);
                }
                finally { EditorSceneManager.ClosePreviewScene(scene); }
                Debug.Log("KD Melee Guard: Jab, Cross Punch and Kick each selected their own clip and moved a limb on the prefab.", prefab);
            }
            catch (Exception ex)
            {
                Debug.LogError("KD Melee Guard check: " + ex.Message);
            }
        }

        private static AnimationClip Clip(string folder, string file)
        {
            string path = folder + "Animations/" + file + ".fbx";
            var clips = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__preview__", StringComparison.Ordinal)).ToArray();
            if (clips.Length != 1 || !clips[0].humanMotion)
                throw new InvalidOperationException("Expected one Humanoid clip in " + path);
            return clips[0];
        }

        private static AnimationClip[] BindTree(string folder, BlendTree tree, string[] files)
        {
            var children = tree.children;
            if (children.Length != files.Length) throw new InvalidOperationException("Unexpected child count in " + tree.name);
            var clips = files.Select(file => Clip(folder, file)).ToArray();
            bool changed = false;
            for (int i = 0; i < clips.Length; i++)
            {
                if (children[i].motion == clips[i]) continue;
                children[i].motion = clips[i];
                changed = true;
            }
            if (changed)
            {
                tree.children = children;
                EditorUtility.SetDirty(tree);
            }
            return clips;
        }

        private static void CheckAttack(Animator animator, AnimationClip clip, int index)
        {
            int state = Animator.StringToHash("Base Layer.MeleeAttack");
            animator.SetFloat("AttackBlend", index);
            Transform[] limbs = { animator.GetBoneTransform(HumanBodyBones.LeftHand),
                animator.GetBoneTransform(HumanBodyBones.RightHand), animator.GetBoneTransform(HumanBodyBones.LeftFoot),
                animator.GetBoneTransform(HumanBodyBones.RightFoot) };
            var hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            animator.Play(state, 0, 0f);
            animator.Update(0f);
            Vector3[] initial = limbs.Select(limb => limb.position - hips.position).ToArray();
            float excursion = 0f;
            for (int frame = 1; frame <= 16; frame++)
            {
                animator.Play(state, 0, frame * 0.05f);
                animator.Update(0f);
                for (int j = 0; j < limbs.Length; j++)
                    excursion = Mathf.Max(excursion, (limbs[j].position - hips.position - initial[j]).magnitude);
            }
            if (!animator.GetCurrentAnimatorClipInfo(0).Any(info => info.clip == clip && info.weight > 0.95f) ||
                excursion < 0.04f)
                throw new InvalidOperationException(clip.name + " failed its blend slot or limb motion check.");
        }

        private static void AdaptMaterials(string folder)
        {
            var pipeline = GraphicsSettings.currentRenderPipeline;
            string kind = pipeline == null ? "" : pipeline.GetType().Name;
            string shaderName = pipeline == null ? "Standard" : kind.Contains("HDRender") ? "HDRP/Lit" :
                kind.Contains("Universal") ? "Universal Render Pipeline/Lit" : null;
            if (shaderName == null) return;
            var shader = Shader.Find(shaderName);
            if (shader == null) return;
            for (int i = 0; i < 2; i++)
            {
                string character = folder + "Character/";
                var material = AssetDatabase.LoadAssetAtPath<Material>(character + "Ch15_body" + (i + 2) + ".mat");
                if (material.shader == shader) continue;
                material.shader = shader;
                string prefix = character + "Ch15_100" + (i + 1);
                string color = shaderName == "HDRP/Lit" ? "_BaseColorMap" : shaderName == "Standard" ? "_MainTex" : "_BaseMap";
                string normal = shaderName == "HDRP/Lit" ? "_NormalMap" : "_BumpMap";
                material.SetTexture(color, AssetDatabase.LoadAssetAtPath<Texture>(prefix + "_Diffuse.png"));
                material.SetTexture(normal, AssetDatabase.LoadAssetAtPath<Texture>(prefix + "_Normal.png"));
                material.EnableKeyword("_NORMALMAP");
                EditorUtility.SetDirty(material);
                AssetDatabase.SaveAssetIfDirty(material);
            }
        }
    }
}
