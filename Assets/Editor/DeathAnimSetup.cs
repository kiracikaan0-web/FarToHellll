using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// Ana karakterin olum animasyonu: SkeletonDeath_Sheet.png (8 sutun, 840x680 kare, idle ile ayni ayak noktasi, 38 kare)
/// bolunur ve Player.controller'a "Death" durumu eklenir (15 fps, dongu yok: son kare - yerdeki kemik yigini - kalir).
/// Kemikler teker teker dokulur: kilic elden kayar, kollar, kaburga, bacaklar ve lekene; en son kafatasi duser ve yuvarlanir.
/// PlayerMovement olunce bu durumu oynatir (yoksa eskisi gibi son karede donar).
/// Derlemeden sonra bir kez kendiliginden calisir. Elle: Tools > FarToHell > Olum Animasyonunu Kur
/// Kareleri yeniden uretmek: Tools/ArtGen/generate-death-anim.ps1
/// </summary>
public static class DeathAnimSetup
{
    private const string SheetPath = "Assets/Sprites/SkeletonDeath/SkeletonDeath_Sheet.png";
    private const string ControllerPath = "Assets/Animations/Player/Player.controller";
    private const string ClipPath = "Assets/Animations/Player/SkeletonDeath.anim";
    private const int FrameW = 840, FrameH = 680, Frames = 38;
    private const float Fps = 15f, Ppu = 140f;
    private static readonly Vector2 Pivot = new Vector2(0.7381f, 0.03071f);
    private const string Key = "FarToHell.DeathAnim.v2";

    [InitializeOnLoadMethod]
    private static void Auto()
    {
        EditorApplication.delayCall += () =>
        {
            if (EditorPrefs.GetBool(Key, false)) return;
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            if (Build()) { EditorPrefs.SetBool(Key, true); Debug.Log("[Olum] Kemiklerin dokuldugu olum animasyonu Player.controller'a eklendi (Death)."); }
        };
    }

    [MenuItem("Tools/FarToHell/Olum Animasyonunu Kur")]
    public static void Menu()
    {
        if (Build()) EditorUtility.DisplayDialog("Olum", "Death durumu Player.controller'a eklendi.", "Tamam");
    }

    private static bool Build()
    {
        var sprites = Slice();
        if (sprites == null || sprites.Length < Frames) { Debug.LogWarning("[Olum] Sheet bulunamadi ya da bolunemedi: " + SheetPath); return false; }
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        if (controller == null) { Debug.LogWarning("[Olum] Player.controller bulunamadi: " + ControllerPath); return false; }

        var frames = sprites.Take(Frames).ToArray();
        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(ClipPath);
        if (clip == null) { clip = new AnimationClip(); AssetDatabase.CreateAsset(clip, ClipPath); }
        clip.frameRate = Fps;
        var keys = new ObjectReferenceKeyframe[frames.Length + 1];
        for (int i = 0; i < frames.Length; i++) keys[i] = new ObjectReferenceKeyframe { time = i / Fps, value = frames[i] };
        keys[frames.Length] = new ObjectReferenceKeyframe { time = frames.Length / Fps, value = frames[frames.Length - 1] };
        AnimationUtility.SetObjectReferenceCurve(clip, EditorCurveBinding.PPtrCurve("", typeof(SpriteRenderer), "m_Sprite"), keys);
        var s = AnimationUtility.GetAnimationClipSettings(clip);
        s.loopTime = false;
        AnimationUtility.SetAnimationClipSettings(clip, s);
        EditorUtility.SetDirty(clip);

        var sm = controller.layers[0].stateMachine;
        var st = sm.states.Select(x => x.state).FirstOrDefault(x => x.name == "Death");
        if (st == null) { st = sm.AddState("Death", new Vector3(700, 500)); st.writeDefaultValues = false; }
        st.motion = clip;
        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        return true;
    }

    private static Sprite[] Slice()
    {
        AssetDatabase.Refresh();
        var imp = AssetImporter.GetAtPath(SheetPath) as TextureImporter;
        if (imp == null) return null;
        imp.GetSourceTextureWidthAndHeight(out int w, out int h);
        int cols = w / FrameW, rows = h / FrameH;
        int count = Mathf.Min(cols * rows, Frames);
#pragma warning disable 0618
        imp.textureType = TextureImporterType.Sprite;
        imp.spriteImportMode = SpriteImportMode.Multiple;
        imp.spritePixelsPerUnit = Ppu;
        imp.mipmapEnabled = false;
        imp.filterMode = FilterMode.Bilinear;
        imp.alphaIsTransparency = true;
        imp.maxTextureSize = 8192;
        imp.textureCompression = TextureImporterCompression.Uncompressed;
        var meta = new SpriteMetaData[count];
        for (int i = 0; i < count; i++)
            meta[i] = new SpriteMetaData
            {
                name = "SkeletonDeath_" + i,
                rect = new Rect((i % cols) * FrameW, h - (i / cols + 1) * FrameH, FrameW, FrameH),
                alignment = (int)SpriteAlignment.Custom,
                pivot = Pivot
            };
        imp.spritesheet = meta;
#pragma warning restore 0618
        imp.SaveAndReimport();
        return AssetDatabase.LoadAllAssetsAtPath(SheetPath).OfType<Sprite>()
            .OrderBy(sp => int.Parse(sp.name.Substring(sp.name.LastIndexOf('_') + 1))).ToArray();
    }
}
