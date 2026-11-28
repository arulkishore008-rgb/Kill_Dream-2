using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace KillDream.EditorTools
{
    internal static class KDSmgEffectsSetup
    {
        private const string Folder = "Assets/KD_SMG_FX";
        private const string GunPath = "Assets/Prefabs/SMG.prefab";
        private const string Output = Folder + "/Generated";

        [MenuItem("Tools/Kill Dream/Set up SMG shot effects")]
        private static void Install()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("Exit Play Mode before setting up SMG effects.");
                return;
            }
            GameObject source = Required<GameObject>(GunPath);
            EquippableGun original = source.GetComponentInChildren<EquippableGun>(true);
            if (original == null || original.muzzle == null)
                throw new InvalidOperationException("Assign the SMG's FirePoint to EquippableGun.muzzle first.");
            AudioClip shot = Required<AudioClip>(Folder + "/Art/SMG_Shot.wav");
            if (!AssetDatabase.IsValidFolder(Output)) AssetDatabase.CreateFolder(Folder, "Generated");
            Material flash = MaterialFor("Flash", 3f);
            Material sparks = MaterialFor("Spark", 2.2f);
            Material dust = MaterialFor("Dust", 1f);
            GameObject impact = MakeImpact(sparks, dust);

            GameObject root = PrefabUtility.LoadPrefabContents(GunPath);
            try
            {
                var gun = root.GetComponentInChildren<EquippableGun>(true);
                Transform emitter = Child(gun.muzzle, "KD SMG Muzzle Flash");
                var ps = Burst(emitter.gameObject, flash, 2, 0.016f, 0.043f, 0.072f, 0.14f, 0.1f, 0.55f, 12f, false);
                gun.muzzleFlash = ps;
                gun.impactEffect = impact;
                Transform sound = Child(gun.muzzle, "KD SMG Shot Audio");
                AudioSource audio = sound.GetComponent<AudioSource>();
                if (audio == null) audio = sound.gameObject.AddComponent<AudioSource>();
                audio.clip = shot;
                audio.playOnAwake = false;
                audio.loop = false;
                audio.volume = 0.65f;
                audio.spatialBlend = 0.2f;
                audio.dopplerLevel = 0f;
                gun.fireAudio = audio;
                Save(root, GunPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            AssetDatabase.SaveAssets();
            Selection.activeObject = AssetDatabase.LoadAssetAtPath<GameObject>(GunPath);
            Debug.Log("SMG ready: muzzle flash, impact and shot audio assigned.", Selection.activeObject);
        }

        private static Transform Child(Transform parent, string name)
        {
            Transform child = parent.Find(name);
            if (child != null) return child;
            child = new GameObject(name).transform;
            child.SetParent(parent, false);
            return child;
        }

        private static T Required<T>(string path) where T : UnityEngine.Object
        {
            T value = AssetDatabase.LoadAssetAtPath<T>(path);
            if (value == null) throw new InvalidOperationException("Missing SMG setup asset: " + path);
            return value;
        }

        private static Material MaterialFor(string name, float gain)
        {
            var tex = Required<Texture2D>(Folder + "/Art/" + name + ".png");
            var shader = Required<Shader>(Folder + "/Art/SMGParticle.shader");
            string path = Output + "/" + name + ".mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.shader = shader;
            mat.mainTexture = tex;
            mat.SetFloat("_Gain", gain);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static GameObject MakeImpact(Material spark, Material dust)
        {
            const string path = Output + "/SMG_Impact.prefab";
            GameObject root = new GameObject("SMG_Impact");
            try
            {
                var ps = Burst(root, spark, 9, 0.075f, 0.21f, 0.009f, 0.018f, 1.25f, 3.3f, 55f, true);
                var main = ps.main;
                main.gravityModifier = 0.5f;
                var renderer = ps.GetComponent<ParticleSystemRenderer>();
                renderer.renderMode = ParticleSystemRenderMode.Stretch;
                renderer.lengthScale = 1.8f;
                renderer.velocityScale = 0.025f;
                var plume = Child(root.transform, "Surface dust");
                plume.localPosition = Vector3.forward * 0.016f;
                var cloud = Burst(plume.gameObject, dust, 5, 0.17f, 0.38f, 0.07f, 0.15f, 0.22f, 0.75f, 48f, true);
                var size = cloud.sizeOverLifetime;
                size.enabled = true;
                size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.45f, 1f, 1f));
                return Save(root, path);
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        private static GameObject Save(GameObject root, string path)
        {
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path, out bool success);
            if (!success || prefab == null) throw new InvalidOperationException("Could not save " + path);
            return prefab;
        }

        private static ParticleSystem Burst(GameObject go, Material material, short count,
            float minLife, float maxLife, float minSize, float maxSize,
            float minSpeed, float maxSpeed, float angle, bool onAwake)
        {
            var ps = go.GetComponent<ParticleSystem>();
            if (ps == null) ps = go.AddComponent<ParticleSystem>();
            ps.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = false;
            main.duration = 0.018f;
            main.playOnAwake = onAwake;
            main.simulationSpace = onAwake ? ParticleSystemSimulationSpace.World : ParticleSystemSimulationSpace.Local;
            main.scalingMode = ParticleSystemScalingMode.Shape;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            main.startLifetime = new ParticleSystem.MinMaxCurve(minLife,maxLife);
            main.startSpeed = new ParticleSystem.MinMaxCurve(minSpeed,maxSpeed);
            main.startSize = new ParticleSystem.MinMaxCurve(minSize,maxSize);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.maxParticles = 24;
            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, count) });
            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.radius = 0.002f;
            shape.angle = angle;
            var fade = ps.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white,0f), new GradientColorKey(Color.white,1f) },
                new[] { new GradientAlphaKey(1f,0f), new GradientAlphaKey(0.82f,0.32f), new GradientAlphaKey(0f,1f) });
            fade.color = gradient;
            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return ps;
        }
    }
}
