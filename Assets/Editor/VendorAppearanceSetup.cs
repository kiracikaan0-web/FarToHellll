using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Gezgin Satici'nin gorunumunu cadi/satici cizimi yapar ve bekleme (idle) animasyonu ekler:
///  1) Cadi_NPC_Idle_Sheet.png -> 12 kare (398x485, ayak noktasi cuppenin alti)
///  2) VendorIdle.anim (8 fps, dongu) + Vendor.controller ("Idle")
///  3) Map1 ve TestSistemler'deki her Vendor: Appearance = ilk kare, Visual objesine SpriteRenderer + Animator
///     (NpcBase, Visual'da Animator varsa kendi gecici sallanmasini kapatir; kod, magaza ve etkilesim degismez)
/// Derlemeden sonra bir kez kendiliginden calisir. Elle: Tools > FarToHell > Satici Gorunumunu Kur
/// </summary>
public static class VendorAppearanceSetup
{
    private const string SheetPath = "Assets/Sprites/NPC/Cadi_NPC_Idle_Sheet.png";
    private const string ClipPath = "Assets/Sprites/NPC/VendorIdle.anim";
    private const string ControllerPath = "Assets/Animations/NPC/Vendor.controller";
    private static readonly string[] Scenes = { "Assets/Scenes/Map1.unity", "Assets/Scenes/TestSistemler.unity" };
    private const int FrameW = 398, FrameH = 485, Frames = 12;
    private const float Fps = 8f;
    private const float PPU = 150f;                                    // ~3.2 birim boy (Satici olcegi 1.5 ile ~4.8)
    private static readonly Vector2 Pivot = new Vector2(0.5f, 0.008f); // cuppenin alti
    private const string Key = "FarToHell.VendorAppearance.v1";

    [InitializeOnLoadMethod]
    private static void Auto()
    {
        EditorApplication.delayCall += () =>
        {
            if (EditorPrefs.GetBool(Key, false)) return;
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            EditorPrefs.SetBool(Key, true);
            Debug.Log("[Satici] " + Build());
        };
    }

    [MenuItem("Tools/FarToHell/Satici Gorunumunu Kur")]
    public static void Menu() => EditorUtility.DisplayDialog("Satici", Build(), "Tamam");

    private static string Build()
    {
        AssetDatabase.Refresh();
        var imp = AssetImporter.GetAtPath(SheetPath) as TextureImporter;
        if (imp == null) return "Sheet bulunamadi: " + SheetPath;
#pragma warning disable 0618
        imp.textureType = TextureImporterType.Sprite;
        imp.spriteImportMode = SpriteImportMode.Multiple;
        imp.spritePixelsPerUnit = PPU;
        imp.mipmapEnabled = false;
        imp.filterMode = FilterMode.Bilinear;
        imp.alphaIsTransparency = true;
        imp.maxTextureSize = 8192;
        imp.textureCompression = TextureImporterCompression.Uncompressed;
        var meta = new SpriteMetaData[Frames];
        for (int i = 0; i < Frames; i++)
            meta[i] = new SpriteMetaData { name = "VendorIdle_" + i, rect = new Rect(i * FrameW, 0, FrameW, FrameH), alignment = (int)SpriteAlignment.Custom, pivot = Pivot };
        imp.spritesheet = meta;
#pragma warning restore 0618
        imp.SaveAndReimport();
        var sprites = AssetDatabase.LoadAllAssetsAtPath(SheetPath).OfType<Sprite>().OrderBy(s => Index(s.name)).ToArray();
        if (sprites.Length < Frames) return "Sheet bolunemedi.";

        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(ClipPath);
        if (clip == null) { clip = new AnimationClip(); AssetDatabase.CreateAsset(clip, ClipPath); }
        clip.frameRate = Fps;
        var keys = new ObjectReferenceKeyframe[Frames + 1];
        for (int i = 0; i < Frames; i++) keys[i] = new ObjectReferenceKeyframe { time = i / Fps, value = sprites[i] };
        keys[Frames] = new ObjectReferenceKeyframe { time = Frames / Fps, value = sprites[0] };
        AnimationUtility.SetObjectReferenceCurve(clip, EditorCurveBinding.PPtrCurve("", typeof(SpriteRenderer), "m_Sprite"), keys);
        var st = AnimationUtility.GetAnimationClipSettings(clip); st.loopTime = true; AnimationUtility.SetAnimationClipSettings(clip, st);
        EditorUtility.SetDirty(clip);

        if (!AssetDatabase.IsValidFolder("Assets/Animations/NPC")) AssetDatabase.CreateFolder("Assets/Animations", "NPC");
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        if (controller == null) controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        var sm = controller.layers[0].stateMachine;
        var idle = sm.states.Select(x => x.state).FirstOrDefault(x => x.name == "Idle") ?? sm.AddState("Idle");
        idle.motion = clip; sm.defaultState = idle;
        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();

        int changed = 0;
        foreach (var path in Scenes)
        {
            if (!System.IO.File.Exists(path)) continue;
            var scene = EditorSceneManager.GetSceneByPath(path);
            bool wasLoaded = scene.IsValid() && scene.isLoaded;
            if (!wasLoaded) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                int n = 0;
                foreach (var r in scene.GetRootGameObjects())
                    foreach (var v in r.GetComponentsInChildren<Vendor>(true))
                    {
                        var so = new SerializedObject(v);
                        so.FindProperty("appearance").objectReferenceValue = sprites[0];
                        so.ApplyModifiedProperties();
                        var vis = v.transform.Find("Visual");
                        if (vis == null) { vis = new GameObject("Visual").transform; vis.SetParent(v.transform, false); }
                        var sr = vis.GetComponent<SpriteRenderer>(); if (sr == null) sr = vis.gameObject.AddComponent<SpriteRenderer>();
                        sr.sprite = sprites[0];
                        var an = vis.GetComponent<Animator>(); if (an == null) an = vis.gameObject.AddComponent<Animator>();
                        an.runtimeAnimatorController = controller;
                        EditorUtility.SetDirty(v); EditorUtility.SetDirty(sr); EditorUtility.SetDirty(an);
                        n++;
                    }
                if (n > 0) { EditorSceneManager.MarkSceneDirty(scene); if (!wasLoaded) EditorSceneManager.SaveScene(scene); changed += n; }
            }
            finally { if (!wasLoaded) EditorSceneManager.CloseScene(scene, true); }
        }
        return changed + " saticinin gorunumu degistirildi ve bekleme animasyonu eklendi. Acik sahneleri Ctrl+S ile kaydet.";
    }

    private static int Index(string name)
    {
        int u = name.LastIndexOf('_');
        return u >= 0 && int.TryParse(name.Substring(u + 1), out int n) ? n : 0;
    }
}
