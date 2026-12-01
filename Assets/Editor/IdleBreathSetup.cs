using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Ana karakterin Idle animasyonunu nefes alan hale getirir: SkeletonIdle_Nefes_Sheet.png (12 kare, 840x680, idle ile ayni
/// ayak noktasi) bolunur ve Player.controller'daki Idle state'inin kullandigi SkeletonIdle.anim bu karelerle (12 fps, dongu) doldurulur.
/// Geri almak icin: Tools > FarToHell > Idle Animasyonunu Eski Haline Getir (tek kare)
/// Derlemeden sonra bir kez kendiliginden calisir. Elle: Tools > FarToHell > Idle Nefes Animasyonunu Kur
/// </summary>
public static class IdleBreathSetup
{
    private const string SheetPath = "Assets/Sprites/SkeletonIdle/SkeletonIdle_Nefes_Sheet.png";
    private const string OldSpritePath = "Assets/Sprites/SkeletonIdle/SkeletonIdle.png";
    private const string ClipPath = "Assets/Animations/Player/SkeletonIdle.anim";
    private const int FrameW = 840, FrameH = 680, Frames = 12;
    private const float Fps = 12f;
    private static readonly Vector2 Pivot = new Vector2(0.7381f, 0.03071f);
    private const string Key = "FarToHell.IdleBreath.v3";

    [InitializeOnLoadMethod]
    private static void Auto()
    {
        EditorApplication.delayCall += () =>
        {
            if (EditorPrefs.GetBool(Key, false)) return;
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            if (Build()) { EditorPrefs.SetBool(Key, true); Debug.Log("[Idle] Ana karakterin Idle animasyonu nefes alan 12 karelik animasyonla degistirildi."); }
        };
    }

    [MenuItem("Tools/FarToHell/Idle Nefes Animasyonunu Kur")]
    public static void Menu() { if (Build()) EditorUtility.DisplayDialog("Idle", "Idle nefes animasyonu kuruldu.", "Tamam"); }

    [MenuItem("Tools/FarToHell/Idle Animasyonunu Eski Haline Getir")]
    public static void Revert()
    {
        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(ClipPath);
        var old = AssetDatabase.LoadAssetAtPath<Sprite>(OldSpritePath);
        if (clip == null || old == null) { EditorUtility.DisplayDialog("Idle", "Klip ya da eski sprite bulunamadi.", "Tamam"); return; }
        AnimationUtility.SetObjectReferenceCurve(clip, Binding, new[] { new ObjectReferenceKeyframe { time = 0f, value = old } });
        EditorUtility.SetDirty(clip); AssetDatabase.SaveAssets();
        EditorUtility.DisplayDialog("Idle", "Idle eski tek karelik haline dondu.", "Tamam");
    }

    private static EditorCurveBinding Binding => EditorCurveBinding.PPtrCurve("", typeof(SpriteRenderer), "m_Sprite");

    private static bool Build()
    {
        AssetDatabase.Refresh();
        var imp = AssetImporter.GetAtPath(SheetPath) as TextureImporter;
        if (imp == null) return false;
#pragma warning disable 0618
        imp.textureType = TextureImporterType.Sprite;
        imp.spriteImportMode = SpriteImportMode.Multiple;
        imp.spritePixelsPerUnit = 140;
        imp.mipmapEnabled = false;
        imp.filterMode = FilterMode.Bilinear;
        imp.alphaIsTransparency = true;
        imp.maxTextureSize = 16384;
        imp.textureCompression = TextureImporterCompression.Uncompressed;
        var meta = new SpriteMetaData[Frames];
        for (int i = 0; i < Frames; i++)
            meta[i] = new SpriteMetaData { name = "SkeletonIdleNefes_" + i, rect = new Rect(i * FrameW, 0, FrameW, FrameH), alignment = (int)SpriteAlignment.Custom, pivot = Pivot };
        imp.spritesheet = meta;
#pragma warning restore 0618
        imp.SaveAndReimport();
        var sprites = AssetDatabase.LoadAllAssetsAtPath(SheetPath).OfType<Sprite>().OrderBy(s => Index(s.name)).ToArray();
        if (sprites.Length < Frames) return false;

        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(ClipPath);
        if (clip == null) return false;
        clip.frameRate = Fps;
        var keys = new ObjectReferenceKeyframe[Frames + 1];
        for (int i = 0; i < Frames; i++) keys[i] = new ObjectReferenceKeyframe { time = i / Fps, value = sprites[i] };
        keys[Frames] = new ObjectReferenceKeyframe { time = Frames / Fps, value = sprites[0] };
        AnimationUtility.SetObjectReferenceCurve(clip, Binding, keys);
        var st = AnimationUtility.GetAnimationClipSettings(clip); st.loopTime = true; AnimationUtility.SetAnimationClipSettings(clip, st);
        EditorUtility.SetDirty(clip);
        AssetDatabase.SaveAssets();
        return true;
    }

    private static int Index(string name)
    {
        int u = name.LastIndexOf('_');
        return u >= 0 && int.TryParse(name.Substring(u + 1), out int n) ? n : 0;
    }
}
