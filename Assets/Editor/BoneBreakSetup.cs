using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// Iyilestirme kemigi animasyonu: karakter kilicsiz eliyle kemigi kaldirir, sikar, kemik catlar ve ikiye kirilir.
/// Sheet 7 sutunlu izgara (26 kare, her kare 960x680; idle karesinin saga 120 px genisletilmis hali, ayak noktasi ayni).
/// SkeletonBoneBreak.anim (24 fps, dongusuz) kurar ve Player.controller'a "BoneBreak" state'i ekler (bitince Idle).
/// PlayerFlask (R) bu state'i oynatir; can kemik kirildigi anda dolar.
/// Derlemeden sonra bir kez kendiliginden calisir. Elle: Tools > FarToHell > Kemik Kirma Animasyonunu Kur
/// </summary>
public static class BoneBreakSetup
{
    private const string SheetPath = "Assets/Sprites/SkeletonBoneBreak/SkeletonBoneBreak_Sheet.png";
    private const string ClipPath = "Assets/Sprites/SkeletonBoneBreak/SkeletonBoneBreak.anim";
    private const string ControllerPath = "Assets/Animations/Player/Player.controller";
    private const string StateName = "BoneBreak";
    private const int FrameW = 960, FrameH = 680, Cols = 7, Frames = 26;
    private const float Fps = 24f;
    // idle'in ayak noktasi (0.7381 * 840 = 620 px) genisletilmis karede ayni yerde
    private static readonly Vector2 Pivot = new Vector2(620f / 960f, 0.03071f);
    private const string Key = "FarToHell.BoneBreak.v2";
    private const string WalkSheetPath = "Assets/Sprites/SkeletonBoneBreak/SkeletonBoneBreakWalk_Sheet.png";
    private const string WalkClipPath = "Assets/Sprites/SkeletonBoneBreak/SkeletonBoneBreakWalk.anim";

    [InitializeOnLoadMethod]
    private static void Auto()
    {
        EditorApplication.delayCall += () =>
        {
            if (EditorPrefs.GetBool(Key, false)) return;
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            if (Build(false)) { EditorPrefs.SetBool(Key, true); Debug.Log("[Kemik] BoneBreak + BoneBreakWalk animasyonlari kuruldu (Player.controller). R ile kemik kirip can bas."); }
        };
    }

    [MenuItem("Tools/FarToHell/Kemik Kirma Animasyonunu Kur")]
    public static void Menu()
    {
        if (Build(true)) EditorUtility.DisplayDialog("Kemik", "BoneBreak animasyonu kuruldu (Player.controller).\nPlay'de R ile dene.", "Tamam");
    }

    private static bool Build(bool dialogs)
    {
        // dururken: BoneBreak, yururken: BoneBreakWalk (bacaklar yurur, kol ayni anda kemigi kirar)
        return BuildOne(dialogs, SheetPath, ClipPath, StateName, "SkeletonBoneBreak_", new Vector3(50, 210, 0))
            && BuildOne(dialogs, WalkSheetPath, WalkClipPath, "BoneBreakWalk", "SkeletonBoneBreakWalk_", new Vector3(50, 290, 0));
    }

    private static bool BuildOne(bool dialogs, string SheetPath, string ClipPath, string StateName, string prefix, Vector3 statePos)
    {
        AssetDatabase.Refresh();
        var imp = AssetImporter.GetAtPath(SheetPath) as TextureImporter;
        if (imp == null) { if (dialogs) EditorUtility.DisplayDialog("Kemik", "Sheet bulunamadi: " + SheetPath, "Tamam"); return false; }
        imp.GetSourceTextureWidthAndHeight(out int w, out int h);
        int rows = Mathf.CeilToInt(Frames / (float)Cols);
#pragma warning disable 0618
        imp.textureType = TextureImporterType.Sprite;
        imp.spriteImportMode = SpriteImportMode.Multiple;
        imp.spritePixelsPerUnit = 140;
        imp.mipmapEnabled = false;
        imp.filterMode = FilterMode.Bilinear;
        imp.alphaIsTransparency = true;
        imp.maxTextureSize = 8192;
        imp.textureCompression = TextureImporterCompression.Uncompressed;
        var meta = new SpriteMetaData[Frames];
        for (int i = 0; i < Frames; i++)
        {
            int col = i % Cols, row = i / Cols;
            // Unity'de rect alttan olculur: ilk satir en ustte
            meta[i] = new SpriteMetaData
            {
                name = prefix + i,
                rect = new Rect(col * FrameW, h - (row + 1) * FrameH, FrameW, FrameH),
                alignment = (int)SpriteAlignment.Custom,
                pivot = Pivot
            };
        }
        imp.spritesheet = meta;
#pragma warning restore 0618
        imp.SaveAndReimport();

        var sprites = AssetDatabase.LoadAllAssetsAtPath(SheetPath).OfType<Sprite>().OrderBy(s => Index(s.name)).ToArray();
        if (sprites.Length < Frames) { if (dialogs) EditorUtility.DisplayDialog("Kemik", "Sheet bolunemedi, Console'a bak.", "Tamam"); return false; }

        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(ClipPath);
        if (clip == null) { clip = new AnimationClip(); AssetDatabase.CreateAsset(clip, ClipPath); }
        clip.frameRate = Fps;
        var keys = new ObjectReferenceKeyframe[sprites.Length + 1];
        for (int i = 0; i < sprites.Length; i++) keys[i] = new ObjectReferenceKeyframe { time = i / Fps, value = sprites[i] };
        keys[sprites.Length] = new ObjectReferenceKeyframe { time = sprites.Length / Fps, value = sprites[sprites.Length - 1] };
        AnimationUtility.SetObjectReferenceCurve(clip, EditorCurveBinding.PPtrCurve("", typeof(SpriteRenderer), "m_Sprite"), keys);
        var st = AnimationUtility.GetAnimationClipSettings(clip);
        st.loopTime = false;
        AnimationUtility.SetAnimationClipSettings(clip, st);
        EditorUtility.SetDirty(clip);

        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        if (controller == null) { if (dialogs) EditorUtility.DisplayDialog("Kemik", "Controller bulunamadi: " + ControllerPath, "Tamam"); return false; }
        var sm = controller.layers[0].stateMachine;
        var state = sm.states.Select(x => x.state).FirstOrDefault(x => x.name == StateName);
        if (state == null) { state = sm.AddState(StateName, statePos); state.writeDefaultValues = false; }
        state.motion = clip;
        var idle = sm.states.Select(x => x.state).FirstOrDefault(x => x.name == "Idle");
        if (idle != null && !state.transitions.Any(t => t.destinationState == idle))
        {
            var tr = state.AddTransition(idle);
            tr.hasExitTime = true;
            tr.exitTime = 1f;
            tr.duration = 0f;
            tr.hasFixedDuration = true;
        }
        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        return true;
    }

    private static int Index(string name)
    {
        int u = name.LastIndexOf('_');
        return u >= 0 && int.TryParse(name.Substring(u + 1), out int n) ? n : 0;
    }
}
