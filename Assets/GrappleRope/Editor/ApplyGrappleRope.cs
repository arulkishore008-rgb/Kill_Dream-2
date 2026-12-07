using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

internal static class ApplyGrappleRope
{
    [MenuItem("Tools/Kill Dream/Apply Grapple Rope")]
    private static void Apply()
    {
        GameObject target = Selection.activeGameObject;
        LineRenderer line = target ? target.GetComponent<LineRenderer>() : null;
        if (!line)
        {
            Debug.LogWarning("Select the GameObject with the grapple Line Renderer.");
            return;
        }

        string folder = Path.GetDirectoryName(AssetDatabase.GUIDToAssetPath("5cdbfcef02175974a92b16285683aff0")).Replace('\\', '/');
        var pipeline = GraphicsSettings.currentRenderPipeline;
        string shaderName = !pipeline ? "Standard" :
            pipeline.GetType().Name.Contains("HDRenderPipeline") ? "HDRP/Lit" : "Universal Render Pipeline/Lit";
        var shader = Shader.Find(shaderName);
        if (!shader) { Debug.LogError("Could not find " + shaderName); return; }
        bool hd = shaderName == "HDRP/Lit";
        string file = hd ? "GrappleRope_HDRP" : !pipeline ? "GrappleRope_Standard" : "GrappleRope";
        string path = folder + "/" + file + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!material)
        {
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, path);
        }
        string color = hd ? "_BaseColorMap" : !pipeline ? "_MainTex" : "_BaseMap";
        string normal = hd ? "_NormalMap" : "_BumpMap";
        material.SetTexture(color, AssetDatabase.LoadAssetAtPath<Texture2D>(folder + "/RopeWeave.png"));
        material.SetTexture(normal, AssetDatabase.LoadAssetAtPath<Texture2D>(folder + "/RopeNormal.png"));
        material.SetTextureScale(color, new Vector2(8, 1));
        material.SetTextureScale(normal, new Vector2(8, 1));
        material.SetFloat("_Metallic", 0);
        material.SetFloat(!pipeline ? "_Glossiness" : "_Smoothness", 0.26f);
        material.SetFloat(hd ? "_NormalScale" : "_BumpScale", 0.65f);
        material.EnableKeyword(hd ? "_NORMALMAP_TANGENT_SPACE" : "_NORMALMAP");
        if (hd) material.EnableKeyword("_NORMALMAP");
        EditorUtility.SetDirty(material);
        AssetDatabase.SaveAssets();
        Undo.RecordObject(line, "Apply grapple rope");
        line.sharedMaterial = material;
        line.textureMode = LineTextureMode.Tile;
        line.alignment = LineAlignment.View;
        line.generateLightingData = true;
        line.widthCurve = AnimationCurve.Linear(0, 1, 1, 1);
        line.widthMultiplier = 0.025f;
        PrefabUtility.RecordPrefabInstancePropertyModifications(line);
        EditorUtility.SetDirty(line);
    }
}
