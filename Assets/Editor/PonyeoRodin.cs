using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static class PonyeoRodin
{
    const string Folder = "Assets/Game/Art/Rodin/";
    public const string Prefab = "Assets/Game/Prefabs/Ponyeo.prefab";
    static readonly string[] Motions = { "Idle", "Walk", "Talk", "SitDown", "Seated", "StandUp" };

    [MenuItem("Horora/Character/Prepare Ponyeo")]
    public static void Prepare()
    {
        if (EditorApplication.isPlaying) throw new InvalidOperationException("Edit mode only");
        string path = Folder + "Ponyeo.fbx";
        var importer = (ModelImporter)AssetImporter.GetAtPath(path);
        importer.animationType = ModelImporterAnimationType.Legacy;
        importer.importAnimation = true;
        importer.materialImportMode = ModelImporterMaterialImportMode.None;
        importer.animationCompression = ModelImporterAnimationCompression.Off;
        var takes = importer.defaultClipAnimations;
        foreach (var take in takes)
        {
            take.name = Motions.Single(n => take.name.EndsWith(n, StringComparison.OrdinalIgnoreCase));
            take.loopTime = take.name is "Idle" or "Walk" or "Seated";
            take.wrapMode = take.loopTime ? WrapMode.Loop : WrapMode.ClampForever;
        }
        importer.clipAnimations = takes;
        importer.SaveAndReimport();

        var color = MaterialFor("Color");
        var face = MaterialFor("Face");
        var actor = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path));
        try
        {
            actor.name = "Ponyeo";
            foreach (var skin in actor.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                skin.sharedMaterials = skin.name == "Ponyeo_Body" ? new[] { color, face } : new[] { color };
                skin.quality = SkinQuality.Bone4;
                skin.updateWhenOffscreen = true;
            }
            var clips = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().ToArray();
            var player = actor.GetComponent<Animation>() ?? actor.AddComponent<Animation>();
            foreach (string name in Motions)
                player.AddClip(clips.Single(c => c.name == name), name);
            player.clip = player.GetClip("Idle");
            player.playAutomatically = true;
            player.clip.SampleAnimation(actor, 0);
            if (!PrefabUtility.SaveAsPrefabAsset(actor, Prefab))
                throw new InvalidOperationException("Failed to save Ponyeo prefab");
            AssetDatabase.SaveAssets();
        }
        finally { UnityEngine.Object.DestroyImmediate(actor); }
    }

    static Material MaterialFor(string suffix)
    {
        string path = Folder + "Ponyeo_" + suffix;
        var texture = (TextureImporter)AssetImporter.GetAtPath(path + ".png");
        texture.npotScale = TextureImporterNPOTScale.None;
        texture.maxTextureSize = 2048;
        texture.textureCompression = TextureImporterCompression.Uncompressed;
        texture.sRGBTexture = true;
        texture.SaveAndReimport();
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path + ".mat");
        if (!mat)
        {
            mat = new Material(AssetDatabase.LoadAssetAtPath<Material>(Folder + "Horora.mat"));
            AssetDatabase.CreateAsset(mat, path + ".mat");
        }
        mat.shader = AssetDatabase.LoadAssetAtPath<Shader>(Folder + "HororaCharacter.shader");
        mat.SetFloat("_Ponyeo", 1);
        mat.EnableKeyword("_PONYEO");
        ActorShadingBake.Bind(mat,suffix=="Face"?"Ponyeo":null);
        if (suffix == "Face")
        {
            mat.SetFloat("_Portrait", 1);
            mat.EnableKeyword("_PORTRAIT");
        }
        var image = AssetDatabase.LoadAssetAtPath<Texture2D>(texture.assetPath);
        mat.mainTexture = image;
        mat.SetTexture("_BaseMap", image);
        mat.SetTexture("_MainTex", image);
        EditorUtility.SetDirty(mat);
        return mat;
    }
}
