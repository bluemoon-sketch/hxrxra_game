using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

[InitializeOnLoad]
public static class HororaSceneSetup
{
    const string Root = "Assets/Horora";
    static HororaSceneSetup() { EditorApplication.delayCall += AutoSetup; }
    static void AutoSetup()
    {
        if (File.Exists("Library/HororaLookSetup.done") || EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (EditorApplication.isCompiling || EditorApplication.isUpdating) { EditorApplication.delayCall += AutoSetup; return; }
        try { Create(); File.WriteAllText("Library/HororaLookSetup.done", "ok"); }
        catch (Exception e) { Debug.LogException(e); File.WriteAllText("Library/HororaSetup.error", e.ToString()); }
    }
    [MenuItem("Horora/Create Character Scene")]
    public static void Create()
    {
        Directory.CreateDirectory(Root + "/Materials");
        Directory.CreateDirectory(Root + "/Prefabs");
        AssetDatabase.Refresh();
        var paths = new[] { Root + "/Source/base.fbx", Root + "/Source/base_basic_pbr.fbx", Root + "/Source/base_basic_shaded.fbx" };
        string report = "";
        foreach (var path in paths)
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(path);
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.SaveAndReimport();
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            report += path + "\n" + string.Join("\n", model.GetComponentsInChildren<Renderer>(true).Select(r => r.name + " " + r.GetType().Name + (r is SkinnedMeshRenderer s ? " bones=" + s.bones.Length : ""))) + "\n";
        }
        var source = paths.Select(p => AssetDatabase.LoadAssetAtPath<GameObject>(p)).FirstOrDefault(m => m.GetComponentsInChildren<SkinnedMeshRenderer>(true).Any(s => s.bones.Length > 0));
        if (!source) { source = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/Source/base_basic_shaded.fbx"); report += "No embedded skeleton or skin weights. Static character placed.\n"; }
        var colorPath = Root + "/Source/shaded.png";
        var colorImporter = (TextureImporter)AssetImporter.GetAtPath(colorPath);
        colorImporter.maxTextureSize = 8192;
        colorImporter.textureCompression = TextureImporterCompression.Uncompressed;
        colorImporter.mipmapEnabled = false;
        colorImporter.filterMode = FilterMode.Bilinear;
        foreach (var platform in new[] { "Standalone", "Android", "iPhone", "WebGL" }) colorImporter.ClearPlatformTextureSettings(platform);
        colorImporter.SaveAndReimport();
        var material = AssetDatabase.LoadAssetAtPath<Material>(Root + "/Materials/Horora.mat");
        if (!material) { material = new Material(Shader.Find("Universal Render Pipeline/Unlit")); AssetDatabase.CreateAsset(material, Root + "/Materials/Horora.mat"); }
        material.shader = Shader.Find("Universal Render Pipeline/Unlit");
        material.shaderKeywords = new string[0];
        material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(colorPath));
        material.SetColor("_BaseColor", Color.white);
        material.SetFloat("_Cull", 0);
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var character = new GameObject("Horora");
        var visual = (GameObject)PrefabUtility.InstantiatePrefab(source);
        visual.transform.SetParent(character.transform, false);
        visual.name = "Model";
        foreach (var r in visual.GetComponentsInChildren<Renderer>(true)) r.sharedMaterials = Enumerable.Repeat(material, r.sharedMaterials.Length).ToArray();
        var bounds = BoundsOf(character);
        character.transform.localScale = Vector3.one * (1.65f / bounds.size.y);
        bounds = BoundsOf(character);
        character.transform.position = new Vector3(-bounds.center.x, -bounds.min.y, -bounds.center.z);
        bounds = BoundsOf(character);
        PrefabUtility.SaveAsPrefabAssetAndConnect(character, Root + "/Prefabs/Horora.prefab", InteractionMode.AutomatedAction);
        var cameraObject = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
        cameraObject.tag = "MainCamera";
        var camera = cameraObject.GetComponent<Camera>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.115f, 0.115f, 0.115f);
        camera.fieldOfView = 32;
        camera.nearClipPlane = 0.01f;
        cameraObject.transform.position = new Vector3(0, 1.18f, 2.25f);
        cameraObject.transform.LookAt(new Vector3(0, 1.18f, 0));
        var key = new GameObject("Key Light", typeof(Light));
        key.GetComponent<Light>().type = LightType.Directional;
        key.GetComponent<Light>().intensity = 1.5f;
        key.transform.rotation = Quaternion.Euler(35, -35, 0);
        var fill = new GameObject("Fill Light", typeof(Light));
        fill.GetComponent<Light>().type = LightType.Directional;
        fill.GetComponent<Light>().intensity = 0.7f;
        fill.transform.rotation = Quaternion.Euler(20, 140, 0);
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.65f, 0.65f, 0.7f);
        EditorSceneManager.SaveScene(scene, "Assets/Scenes/Horora.unity");
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene("Assets/Scenes/Horora.unity", true) };
        Selection.activeGameObject = character;
        if (SceneView.lastActiveSceneView) SceneView.lastActiveSceneView.Frame(bounds, false);
        AssetDatabase.SaveAssets();
        var rt = new RenderTexture(1600, 1600, 24);
        camera.targetTexture = rt;
        camera.Render();
        RenderTexture.active = rt;
        var image = new Texture2D(1600, 1600, TextureFormat.RGB24, false);
        image.ReadPixels(new Rect(0, 0, 1600, 1600), 0, 0);
        image.Apply();
        Directory.CreateDirectory("Logs/Horora");
        File.WriteAllBytes("Logs/Horora/preview.png", image.EncodeToPNG());
        camera.targetTexture = null;
        RenderTexture.active = null;
        UnityEngine.Object.DestroyImmediate(image);
        UnityEngine.Object.DestroyImmediate(rt);
        report += "Selected: " + AssetDatabase.GetAssetPath(source) + "\nBounds: " + bounds + "\n";
        File.WriteAllText("Logs/Horora/setup.txt", report);
        Debug.Log("Horora scene and character prefab created.\n" + report);
    }
    static Bounds BoundsOf(GameObject obj)
    {
        var renderers = obj.GetComponentsInChildren<Renderer>(true);
        var bounds = renderers[0].bounds;
        foreach (var r in renderers) bounds.Encapsulate(r.bounds);
        return bounds;
    }
}


// Refresh appearance after leaving play mode.
