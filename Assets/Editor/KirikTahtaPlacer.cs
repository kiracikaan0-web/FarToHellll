using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>
/// Kirik tahtayi (dusme animasyonlu) Map1'e koyar:
///  1) KirikTahta_Dusme_Sheet.png'yi 17 kareye boler (912x912); pivot her karede tahtanin sol alt kosesi (donme noktasi)
///  2) Dusme klibi (tek sefer, 20 fps) ve Animator Controller olusturur: "Dik" (bekler) -> "Dus" tetikleyicisiyle sola duser, yerde kalir
///  3) Tahtayi buyutup (12 birim boy) kemik yiginin soluna, zeminin ustune dik koyar
/// "Kirik Tahta" adli obje; tekrar calistirinca eskisini silip bastan koyar. Sonra elle tasiyip buyutebilirsin.
/// Dusurmek icin kodda: GetComponent&lt;Animator&gt;().SetTrigger("Dus");
/// Derlemeden sonra bir kez kendiliginden calisir. Elle: Tools > FarToHell > Map1'e Kirik Tahta Koy
/// </summary>
public static class KirikTahtaPlacer
{
    private const string SheetPath = "Assets/Sprites/Decor/KirikTahta_Dusme_Sheet.png";
    private const string AnimDir = "Assets/Animations/Decor";
    private const string ClipPath = AnimDir + "/KirikTahta_Dus.anim";
    private const string ControllerPath = AnimDir + "/KirikTahta.controller";
    private const string MapScenePath = "Assets/Scenes/Map1.unity";
    private const string ObjName = "Kirik Tahta";
    private const string PileName = "Kemik Yigini";
    private const string Key = "FarToHell.KirikTahtaPlacer.v1";

    private const int Cell = 912, Cols = 6, Frames = 17;
    private static readonly Vector2 PivotPx = new Vector2(793f, 20f);   // tahtanin sol alt kosesi (karenin altindan)
    private const float PlankPx = 768f;     // ilk karede tahtanin piksel boyu
    private const float Height = 12f;       // haritadaki boyu (dunya birimi, 4 karo)
    private const float Gap = 2f;           // kemik yiginindan uzaklik
    private const float Fps = 20f;
    private const int Order = -3;           // kaburgalarin (-4) onunde; dusman (-1), oyuncu/zemin (0) arkasinda

    [InitializeOnLoadMethod]
    private static void Auto()
    {
        EditorApplication.delayCall += () =>
        {
            if (EditorPrefs.GetBool(Key, false)) return;
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            EditorPrefs.SetBool(Key, true);
            Debug.Log("[Kirik Tahta] " + Place());
        };
    }

    [MenuItem("Tools/FarToHell/Map1'e Kirik Tahta Koy")]
    public static void Menu() => EditorUtility.DisplayDialog("Kirik Tahta", Place(), "Tamam");

    private static Sprite[] Slice()
    {
        var imp = AssetImporter.GetAtPath(SheetPath) as TextureImporter;
        if (imp == null) return null;
        imp.GetSourceTextureWidthAndHeight(out int w, out int h);
#pragma warning disable 0618
        imp.textureType = TextureImporterType.Sprite;
        imp.spriteImportMode = SpriteImportMode.Multiple;
        imp.spritePixelsPerUnit = 100f;
        imp.mipmapEnabled = false;
        imp.filterMode = FilterMode.Bilinear;
        imp.alphaIsTransparency = true;
        imp.maxTextureSize = 8192;
        imp.textureCompression = TextureImporterCompression.Uncompressed;
        var meta = new SpriteMetaData[Frames];
        for (int i = 0; i < Frames; i++)
        {
            int c = i % Cols, r = i / Cols;
            meta[i] = new SpriteMetaData
            {
                name = "KirikTahta_Dus_" + i,
                rect = new Rect(c * Cell, h - (r + 1) * Cell, Cell, Cell),
                alignment = (int)SpriteAlignment.Custom,
                pivot = new Vector2(PivotPx.x / Cell, PivotPx.y / Cell)
            };
        }
        imp.spritesheet = meta;
#pragma warning restore 0618
        imp.SaveAndReimport();
        var sprites = AssetDatabase.LoadAllAssetsAtPath(SheetPath).OfType<Sprite>()
            .OrderBy(s => int.Parse(s.name.Substring(s.name.LastIndexOf('_') + 1))).ToArray();
        return sprites.Length == Frames ? sprites : null;
    }

    private static RuntimeAnimatorController BuildAnimation(Sprite[] frames)
    {
        if (!AssetDatabase.IsValidFolder(AnimDir)) AssetDatabase.CreateFolder("Assets/Animations", "Decor");

        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(ClipPath);
        if (clip == null) { clip = new AnimationClip(); AssetDatabase.CreateAsset(clip, ClipPath); }
        clip.frameRate = Fps;
        var binding = EditorCurveBinding.PPtrCurve("", typeof(SpriteRenderer), "m_Sprite");
        var keys = new ObjectReferenceKeyframe[frames.Length];
        for (int i = 0; i < frames.Length; i++) keys[i] = new ObjectReferenceKeyframe { time = i / Fps, value = frames[i] };
        AnimationUtility.SetObjectReferenceCurve(clip, binding, keys);
        var st = AnimationUtility.GetAnimationClipSettings(clip);
        st.loopTime = false;                              // dustukten sonra yerde kalsin
        AnimationUtility.SetAnimationClipSettings(clip, st);
        EditorUtility.SetDirty(clip);

        AssetDatabase.DeleteAsset(ControllerPath);
        var ctrl = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        ctrl.AddParameter("Dus", AnimatorControllerParameterType.Trigger);
        var sm = ctrl.layers[0].stateMachine;
        var dik = sm.AddState("Dik");                     // motion yok: ilk kare (dik) olarak bekler
        var dus = sm.AddState("Dus");
        dus.motion = clip;
        sm.defaultState = dik;
        var t = dik.AddTransition(dus);
        t.hasExitTime = false; t.duration = 0f;
        t.AddCondition(AnimatorConditionMode.If, 0f, "Dus");
        AssetDatabase.SaveAssets();
        return ctrl;
    }

    private static string Place()
    {
        var frames = Slice();
        if (frames == null) return "Animasyon resmi bulunamadi ya da bolunemedi: " + SheetPath;
        var ctrl = BuildAnimation(frames);

        var map = EditorSceneManager.GetSceneByPath(MapScenePath);
        bool wasLoaded = map.IsValid() && map.isLoaded;
        if (!wasLoaded) map = EditorSceneManager.OpenScene(MapScenePath, OpenSceneMode.Additive);
        try
        {
            Tilemap tm = null;
            GameObject pile = null;
            foreach (var r in map.GetRootGameObjects())
            {
                if (tm == null) { var tc = r.GetComponentInChildren<TilemapCollider2D>(true); if (tc != null) tm = tc.GetComponent<Tilemap>(); }
                if (r.name == PileName) pile = r;
            }
            if (tm == null) return "Map1'de zemin tilemap'i bulunamadi.";
            tm.CompressBounds();
            var b = tm.cellBounds;

            float k = Height / (PlankPx / 100f);
            float plankW = 0.97f * k;

            // yer: kemik yiginin solu; yigin yoksa haritanin ortasi
            float x;
            if (pile != null && pile.GetComponent<Renderer>() != null) x = pile.GetComponent<Renderer>().bounds.min.x - Gap - plankW;
            else x = (tm.CellToWorld(b.min).x + tm.CellToWorld(b.max).x) * 0.5f;

            // o sutunda zeminin ust yuzeyi
            int col = tm.WorldToCell(new Vector3(x + plankW * 0.5f, 0f, 0f)).x;
            int y = b.yMin;
            while (y < b.yMax && !tm.HasTile(new Vector3Int(col, y, 0))) y++;
            if (y >= b.yMax) return "Tahtanin konacagi yerde zemin bulunamadi.";
            while (y + 1 < b.yMax && tm.HasTile(new Vector3Int(col, y + 1, 0))) y++;
            float floorY = tm.CellToWorld(new Vector3Int(col, y + 1, 0)).y;

            foreach (var r in map.GetRootGameObjects())
                if (r.name == ObjName) Object.DestroyImmediate(r);

            var go = new GameObject(ObjName);
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, map);
            go.transform.position = new Vector3(x, floorY, 0f);
            go.transform.localScale = new Vector3(k, k, 1f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = frames[0];
            sr.sortingOrder = Order;
            var anim = go.AddComponent<Animator>();
            anim.runtimeAnimatorController = ctrl;

            EditorSceneManager.MarkSceneDirty(map);
            string where = "x=" + x.ToString("0.0") + ", zemin y=" + floorY.ToString("0.0") + ", boy " + Height;
            if (!wasLoaded) { EditorSceneManager.SaveScene(map); return "Kirik tahta Map1'e kondu ve kaydedildi (" + where + ")."; }
            return "Kirik tahta Map1'e kondu (" + where + "). Kalici olmasi icin Ctrl+S ile kaydet.";
        }
        finally
        {
            if (!wasLoaded) EditorSceneManager.CloseScene(map, true);
        }
    }
}
