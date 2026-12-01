using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Yeni kilic saldirilari (8 kare / 24 fps, savrulma izli): SkeletonAttack2_Sheet.png ve SkeletonSlash2_Sheet.png'yi
/// 1440x980 karelere boler (eski saldiri sheet'iyle ayni pivot) ve SkeletonAttack.anim / SkeletonSlash.anim kliplerini
/// bu karelerle yeniden kurar. Klip boyu ayni kalir (0.33 sn), vurus 5. karede (0.17 sn = PlayerCombat.hitDelay).
/// Eski sheet'ler (SkeletonAttack_Sheet / SkeletonSlash_Sheet) silinmez: agir saldiri (HeavyStrike) eski kareleri kullanir.
/// Derlemeden sonra bir kez kendiliginden calisir. Elle: Tools > FarToHell > Yeni Kilic Saldirilarini Kur
/// Kareleri yeniden cizmek: Tools/ArtGen/WalkCycle.cs (WalkCycleArt.RunAttack)
/// </summary>
public static class AttackAnimSetup
{
    private const int FrameW = 1440, FrameH = 980;
    private const float Fps = 24f;
    private const float Ppu = 140f;
    private static readonly Vector2 Pivot = new Vector2(0.63889f, 0.16416f);
    private const string Key = "FarToHell.AttackAnim.v2";

    private static readonly (string sheet, string prefix, string clip)[] Sets =
    {
        ("Assets/Sprites/SkeletonAttack/SkeletonAttack2_Sheet.png", "SkeletonAttack2_", "Assets/Sprites/SkeletonAttack/SkeletonAttack.anim"),
        ("Assets/Sprites/SkeletonSlash/SkeletonSlash2_Sheet.png", "SkeletonSlash2_", "Assets/Sprites/SkeletonSlash/SkeletonSlash.anim"),
    };

    [InitializeOnLoadMethod]
    private static void Auto()
    {
        EditorApplication.delayCall += () =>
        {
            if (EditorPrefs.GetBool(Key, false)) return;
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            string r = Build();
            if (r.StartsWith("Tamam")) EditorPrefs.SetBool(Key, true);
            Debug.Log("[Saldiri] " + r);
        };
    }

    [MenuItem("Tools/FarToHell/Yeni Kilic Saldirilarini Kur")]
    public static void Menu() => EditorUtility.DisplayDialog("Saldiri", Build(), "Tamam");

    private static string Build()
    {
        AssetDatabase.Refresh();
        int total = 0;
        foreach (var set in Sets)
        {
            var imp = AssetImporter.GetAtPath(set.sheet) as TextureImporter;
            if (imp == null) return "Sheet bulunamadi: " + set.sheet;
            imp.GetSourceTextureWidthAndHeight(out int w, out int h);
            int frames = Mathf.Max(1, w / FrameW);
#pragma warning disable 0618
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Multiple;
            imp.spritePixelsPerUnit = Ppu;
            imp.maxTextureSize = 16384;   // 8 kare x 1440 = 11520 px
            imp.textureCompression = TextureImporterCompression.Uncompressed;
            imp.alphaIsTransparency = true;
            imp.filterMode = FilterMode.Trilinear;
            imp.mipmapEnabled = true;
            var meta = new SpriteMetaData[frames];
            for (int i = 0; i < frames; i++)
                meta[i] = new SpriteMetaData
                {
                    name = set.prefix + i,
                    rect = new Rect(i * FrameW, 0, FrameW, FrameH),
                    alignment = (int)SpriteAlignment.Custom,
                    pivot = Pivot
                };
            imp.spritesheet = meta;
#pragma warning restore 0618
            imp.SaveAndReimport();

            var sprites = AssetDatabase.LoadAllAssetsAtPath(set.sheet).OfType<Sprite>()
                .Where(s => s.name.StartsWith(set.prefix)).OrderBy(s => Index(s.name)).ToArray();
            if (sprites.Length == 0) return "Sheet bolunemedi: " + set.sheet;

            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(set.clip);
            if (clip == null) return "Klip bulunamadi: " + set.clip;
            clip.frameRate = Fps;
            var binding = EditorCurveBinding.PPtrCurve("", typeof(SpriteRenderer), "m_Sprite");
            var keys = new ObjectReferenceKeyframe[sprites.Length + 1];
            for (int i = 0; i < sprites.Length; i++) keys[i] = new ObjectReferenceKeyframe { time = i / Fps, value = sprites[i] };
            // son kare kendi suresi kadar kalsin: klip tam 8/24 = 0.33 sn
            keys[sprites.Length] = new ObjectReferenceKeyframe { time = sprites.Length / Fps, value = sprites[sprites.Length - 1] };
            AnimationUtility.SetObjectReferenceCurve(clip, binding, keys);
            var st = AnimationUtility.GetAnimationClipSettings(clip);
            st.loopTime = false;
            AnimationUtility.SetAnimationClipSettings(clip, st);
            EditorUtility.SetDirty(clip);
            total += sprites.Length;
        }
        AssetDatabase.SaveAssets();
        return "Tamam: yeni kilic saldirilari kuruldu (Attack + Slash, " + total + " kare, " + Fps + " fps).";
    }

    private static int Index(string name)
    {
        int u = name.LastIndexOf('_');
        return u >= 0 && int.TryParse(name.Substring(u + 1), out int n) ? n : 0;
    }
}
