using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// Kamp atesinde dinlenme animasyonu: SkeletonRest_Sheet.png (8 sutun x 2 satir, 840x680 kare, idle ile ayni ayak noktasi)
/// bolunur ve Player.controller'a uc durum eklenir:
///   RestSit   : kilici one indirip ucunu yere saplar, diz coker (1. satir, 8 kare, 12 fps)
///   RestLoop  : diz ustunde dinlenir, nefes alir (2. satir ilk 6 kare, 8 fps, dongu)
///   RestStand : ayaga kalkar (RestSit'in tersi)
/// Durumlar arasi gecisi Checkpoint.cs kodla yapar (gecis oku gerekmez).
/// Derlemeden sonra bir kez kendiliginden calisir. Elle: Tools > FarToHell > Dinlenme Animasyonunu Kur
/// Kareleri yeniden cizmek: Tools/ArtGen/generate-rest.ps1
/// </summary>
public static class RestAnimSetup
{
    private const string SheetPath = "Assets/Sprites/SkeletonRest/SkeletonRest_Sheet.png";
    private const string Folder = "Assets/Animations/Player";
    private const string ControllerPath = Folder + "/Player.controller";
    private const string SitClip = Folder + "/SkeletonRest_Sit.anim";
    private const string LoopClip = Folder + "/SkeletonRest_Loop.anim";
    private const string StandClip = Folder + "/SkeletonRest_Stand.anim";
    private const int FrameW = 840, FrameH = 680, SitFrames = 8, LoopFrames = 6;
    private const float Ppu = 140f;
    private static readonly Vector2 Pivot = new Vector2(0.7381f, 0.03071f);
    private const string Key = "FarToHell.RestAnim.v1";

    [InitializeOnLoadMethod]
    private static void Auto()
    {
        EditorApplication.delayCall += () =>
        {
            if (EditorPrefs.GetBool(Key, false)) return;
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            if (Build()) { EditorPrefs.SetBool(Key, true); Debug.Log("[Dinlenme] Kamp atesi dinlenme animasyonu Player.controller'a eklendi (RestSit, RestLoop, RestStand)."); }
        };
    }

    [MenuItem("Tools/FarToHell/Dinlenme Animasyonunu Kur")]
    public static void Menu()
    {
        if (Build()) EditorUtility.DisplayDialog("Dinlenme", "RestSit, RestLoop ve RestStand Player.controller'a eklendi.", "Tamam");
    }

    private static bool Build()
    {
        var sprites = Slice();
        if (sprites == null || sprites.Length < 16) { Debug.LogWarning("[Dinlenme] Sheet bulunamadi ya da bolunemedi: " + SheetPath); return false; }
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        if (controller == null) { Debug.LogWarning("[Dinlenme] Player.controller bulunamadi: " + ControllerPath); return false; }

        var sit = sprites.Take(SitFrames).ToArray();
        var loop = sprites.Skip(8).Take(LoopFrames).ToArray();
        var stand = sit.Reverse().ToArray();

        var sitClip = BuildClip(SitClip, sit, 12f, false);
        var loopClip = BuildClip(LoopClip, loop, 8f, true);
        var standClip = BuildClip(StandClip, stand, 12f, false);

        var sm = controller.layers[0].stateMachine;
        AnimatorState Get(string name, Vector3 pos, Motion m)
        {
            var st = sm.states.Select(x => x.state).FirstOrDefault(x => x.name == name);
            if (st == null) { st = sm.AddState(name, pos); st.writeDefaultValues = false; }
            st.motion = m;
            return st;
        }
        Get("RestSit", new Vector3(700, 300), sitClip);
        Get("RestLoop", new Vector3(950, 300), loopClip);
        Get("RestStand", new Vector3(700, 400), standClip);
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
#pragma warning disable 0618
        imp.textureType = TextureImporterType.Sprite;
        imp.spriteImportMode = SpriteImportMode.Multiple;
        imp.spritePixelsPerUnit = Ppu;
        imp.mipmapEnabled = false;
        imp.filterMode = FilterMode.Bilinear;
        imp.alphaIsTransparency = true;
        imp.maxTextureSize = 8192;
        imp.textureCompression = TextureImporterCompression.Uncompressed;
        var meta = new SpriteMetaData[cols * rows];
        for (int i = 0; i < meta.Length; i++)
            meta[i] = new SpriteMetaData
            {
                name = "SkeletonRest_" + i,
                rect = new Rect((i % cols) * FrameW, h - (i / cols + 1) * FrameH, FrameW, FrameH),
                alignment = (int)SpriteAlignment.Custom,
                pivot = Pivot
            };
        imp.spritesheet = meta;
#pragma warning restore 0618
        imp.SaveAndReimport();
        return AssetDatabase.LoadAllAssetsAtPath(SheetPath).OfType<Sprite>()
            .OrderBy(s => int.Parse(s.name.Substring(s.name.LastIndexOf('_') + 1))).ToArray();
    }

    private static AnimationClip BuildClip(string path, Sprite[] sprites, float fps, bool loop)
    {
        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        if (clip == null) { clip = new AnimationClip(); AssetDatabase.CreateAsset(clip, path); }
        clip.frameRate = fps;
        var keys = new ObjectReferenceKeyframe[sprites.Length + 1];
        for (int i = 0; i < sprites.Length; i++) keys[i] = new ObjectReferenceKeyframe { time = i / fps, value = sprites[i] };
        keys[sprites.Length] = new ObjectReferenceKeyframe { time = sprites.Length / fps, value = sprites[loop ? 0 : sprites.Length - 1] };
        // Karakterin SpriteRenderer'i Animator ile ayni objede (idle klibi gibi)
        AnimationUtility.SetObjectReferenceCurve(clip, EditorCurveBinding.PPtrCurve("", typeof(SpriteRenderer), "m_Sprite"), keys);
        var s = AnimationUtility.GetAnimationClipSettings(clip);
        s.loopTime = loop;
        AnimationUtility.SetAnimationClipSettings(clip, s);
        EditorUtility.SetDirty(clip);
        return clip;
    }
}
