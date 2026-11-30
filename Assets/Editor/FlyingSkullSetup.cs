using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Ucan Kafatasi dusmanini kurar:
///  1) Ucma sheet'ini 24 kareye boler (680x470, ayak noktasi kafatasinin ortasi)
///  2) FlyingSkullFly.anim (30 fps, dongu) + FlyingSkull.controller ("Fly")
///  3) Prefabs/Enemies/FlyingSkull.prefab: Rigidbody2D (yercekimsiz), govde CircleCollider2D,
///     kanatlari da saran hasar alani (trigger CapsuleCollider2D), Health, EnemyBody (temas hasari), can bari, FlyingSkullEnemy
///  4) Map1'e, oyuncunun baslangicinin ilerisine 2 tane koyar (zeminden 4.5 birim yukari).
/// Derlemeden sonra bir kez kendiliginden calisir. Elle: Tools > FarToHell > Dusman Ekle: Ucan Kafatasi
/// </summary>
public static class FlyingSkullSetup
{
    private const string SheetPath = "Assets/Sprites/FlyingSkull/FlyingSkull_Fly_Sheet.png";
    private const string ClipPath = "Assets/Sprites/FlyingSkull/FlyingSkullFly.anim";
    private const string ControllerPath = "Assets/Animations/Enemies/FlyingSkull.controller";
    private const string PrefabPath = "Assets/Prefabs/Enemies/FlyingSkull.prefab";
    private const string MapScenePath = "Assets/Scenes/Map1.unity";
    private const int FrameW = 680, FrameH = 470;
    private const float Fps = 30f;
    private const float PPU = 110f;                                   // kanat acikligi ~4.6 birim
    private static readonly Vector2 Pivot = new Vector2(0.485f, 0.451f); // kafatasinin ortasi
    private static readonly float[] PlaceOffsets = { 18f, 32f };
    private const float HoverHeight = 4.5f;
    private const string Key = "FarToHell.FlyingSkull.v1";

    [InitializeOnLoadMethod]
    private static void Auto()
    {
        EditorApplication.delayCall += () =>
        {
            if (EditorPrefs.GetBool(Key, false)) return;
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            EditorPrefs.SetBool(Key, true);
            Debug.Log("[Ucan Kafatasi] " + Build());
        };
    }

    [MenuItem("Tools/FarToHell/Dusman Ekle: Ucan Kafatasi")]
    public static void Menu() => EditorUtility.DisplayDialog("Ucan Kafatasi", Build(), "Tamam");

    private static string Build()
    {
        var sprites = SliceSheet();
        if (sprites == null || sprites.Length == 0) return "Sheet bulunamadi ya da bolunemedi: " + SheetPath;
        var controller = BuildAnimation(sprites);
        var prefab = BuildPrefab(sprites[0], controller);
        return "Prefab hazir (" + PrefabPath + "). " + PlaceInMap(prefab);
    }

    private static Sprite[] SliceSheet()
    {
        AssetDatabase.Refresh();
        var imp = AssetImporter.GetAtPath(SheetPath) as TextureImporter;
        if (imp == null) return null;
        imp.GetSourceTextureWidthAndHeight(out int w, out int h);
        int frames = Mathf.Max(1, w / FrameW);
#pragma warning disable 0618
        imp.textureType = TextureImporterType.Sprite;
        imp.spriteImportMode = SpriteImportMode.Multiple;
        imp.spritePixelsPerUnit = PPU;
        imp.mipmapEnabled = false;
        imp.filterMode = FilterMode.Bilinear;
        imp.alphaIsTransparency = true;
        imp.maxTextureSize = 16384;
        imp.textureCompression = TextureImporterCompression.Uncompressed;
        var meta = new SpriteMetaData[frames];
        for (int i = 0; i < frames; i++)
            meta[i] = new SpriteMetaData { name = "FlyingSkull_" + i, rect = new Rect(i * FrameW, 0, FrameW, FrameH), alignment = (int)SpriteAlignment.Custom, pivot = Pivot };
        imp.spritesheet = meta;
#pragma warning restore 0618
        imp.SaveAndReimport();
        return AssetDatabase.LoadAllAssetsAtPath(SheetPath).OfType<Sprite>().OrderBy(s => Index(s.name)).ToArray();
    }

    private static AnimatorController BuildAnimation(Sprite[] sprites)
    {
        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(ClipPath);
        if (clip == null) { clip = new AnimationClip(); AssetDatabase.CreateAsset(clip, ClipPath); }
        clip.frameRate = Fps;
        var keys = new ObjectReferenceKeyframe[sprites.Length + 1];
        for (int i = 0; i < sprites.Length; i++) keys[i] = new ObjectReferenceKeyframe { time = i / Fps, value = sprites[i] };
        keys[sprites.Length] = new ObjectReferenceKeyframe { time = sprites.Length / Fps, value = sprites[0] };   // donguyu kapat
        AnimationUtility.SetObjectReferenceCurve(clip, EditorCurveBinding.PPtrCurve("", typeof(SpriteRenderer), "m_Sprite"), keys);
        var st = AnimationUtility.GetAnimationClipSettings(clip);
        st.loopTime = true;
        AnimationUtility.SetAnimationClipSettings(clip, st);
        EditorUtility.SetDirty(clip);

        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        if (controller == null) controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        var sm = controller.layers[0].stateMachine;
        var fly = sm.states.Select(x => x.state).FirstOrDefault(x => x.name == "Fly");
        if (fly == null) fly = sm.AddState("Fly");
        fly.motion = clip;
        sm.defaultState = fly;
        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        return controller;
    }

    private static GameObject BuildPrefab(Sprite firstFrame, AnimatorController controller)
    {
        LayerMask ground = ReadGroundLayer();
        var root = new GameObject("FlyingSkull");

        var visual = new GameObject("Visual");
        visual.transform.SetParent(root.transform, false);
        var sr = visual.AddComponent<SpriteRenderer>();
        sr.sprite = firstFrame;
        sr.sortingOrder = -1;
        var anim = visual.AddComponent<Animator>();
        anim.runtimeAnimatorController = controller;
        anim.applyRootMotion = false;

        var rb = root.AddComponent<Rigidbody2D>();
        rb.gravityScale = 0f;
        rb.mass = 1.5f;
        rb.freezeRotation = true;
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

        // govde (fizik): kafatasi
        var body = root.AddComponent<CircleCollider2D>();
        body.radius = 0.82f;
        // hasar alani (trigger): kafatasi + kanatlar; kilic buna deger, oyuncu degince de hasar alir
        var hurt = root.AddComponent<CapsuleCollider2D>();
        hurt.isTrigger = true;
        hurt.direction = CapsuleDirection2D.Horizontal;
        hurt.size = new Vector2(4.1f, 1.9f);
        hurt.offset = new Vector2(0f, -0.05f);

        var health = root.AddComponent<Health>();
        var hso = new SerializedObject(health);
        hso.FindProperty("maxHealth").intValue = 30;
        var inv = hso.FindProperty("invulnerableAfterHit");
        if (inv != null) inv.floatValue = 0.15f;
        hso.ApplyModifiedPropertiesWithoutUndo();

        root.AddComponent<EnemyBody>();

        var enemy = root.AddComponent<FlyingSkullEnemy>();
        var eso = new SerializedObject(enemy);
        eso.FindProperty("groundLayer").intValue = ground.value;
        eso.ApplyModifiedPropertiesWithoutUndo();

        var bar = root.AddComponent<EnemyHealthBar>();
        var bso = new SerializedObject(bar);
        bso.FindProperty("offset").vector2Value = new Vector2(0f, 1.6f);
        bso.FindProperty("size").vector2Value = new Vector2(1.5f, 0.12f);
        bso.ApplyModifiedPropertiesWithoutUndo();

        root.transform.localScale = new Vector3(1.5f, 1.5f, 1f);   // 1.5 kat buyuk (hizlar ve mesafeler de olcekle buyur)
        var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);
        return prefab;
    }

    private static string PlaceInMap(GameObject prefab)
    {
        if (!System.IO.File.Exists(MapScenePath)) return "Map1 bulunamadi, sahneye koyulmadi.";
        var map = EditorSceneManager.GetSceneByPath(MapScenePath);
        bool wasLoaded = map.IsValid() && map.isLoaded;
        if (!wasLoaded) map = EditorSceneManager.OpenScene(MapScenePath, OpenSceneMode.Additive);
        try
        {
            foreach (var r in map.GetRootGameObjects())
                if (r.name.StartsWith("UcanKafatasi")) return "Map1'de zaten Ucan Kafatasi var, yenisi eklenmedi.";

            PlayerMovement pm = null;
            foreach (var r in map.GetRootGameObjects()) { pm = r.GetComponentInChildren<PlayerMovement>(true); if (pm != null) break; }
            Vector3 start = pm != null ? pm.transform.position : Vector3.zero;
            int dir = pm != null && pm.transform.localScale.x < 0f ? -1 : 1;
            LayerMask ground = ReadGroundLayer();

            Physics2D.SyncTransforms();
            int n = 0;
            foreach (float off in PlaceOffsets)
            {
                float x = start.x + dir * off;
                // oyuncu hizasindan basla; duvar/zemin icindeysek bos alana kadar yukari cik
                float y0 = start.y + 2f;
                for (int i = 0; i < 40 && Physics2D.OverlapPoint(new Vector2(x, y0), ground) != null; i++) y0 += 1f;
                float y = y0 + HoverHeight;
                var down = Physics2D.Raycast(new Vector2(x, y0), Vector2.down, 40f, ground);
                if (down.collider != null)
                {
                    float floor = down.point.y;
                    y = floor + HoverHeight;
                    // tavan alcaksa araya koy
                    var up = Physics2D.Raycast(new Vector2(x, floor + 0.3f), Vector2.up, HoverHeight + 2f, ground);
                    if (up.collider != null) y = (floor + up.point.y) * 0.5f;
                }
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, map);
                go.name = "UcanKafatasi_" + (++n);
                go.transform.position = new Vector3(x, y, 0f);
                Undo.RegisterCreatedObjectUndo(go, "Ucan Kafatasi ekle");
            }
            EditorSceneManager.MarkSceneDirty(map);
            if (!wasLoaded) { EditorSceneManager.SaveScene(map); return n + " tane Map1'e eklendi ve kaydedildi."; }
            return n + " tane Map1'e eklendi. Map1 acik: kalici olmasi icin Ctrl+S ile kaydet.";
        }
        finally
        {
            if (!wasLoaded) EditorSceneManager.CloseScene(map, true);
        }
    }

    private static LayerMask ReadGroundLayer()
    {
        var player = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Player.prefab");
        var pm = player != null ? player.GetComponent<PlayerMovement>() : null;
        if (pm == null) return 1 << 6;
        var prop = new SerializedObject(pm).FindProperty("groundLayer");
        return prop != null && prop.intValue != 0 ? prop.intValue : (1 << 6);
    }

    private static int Index(string name)
    {
        int u = name.LastIndexOf('_');
        return u >= 0 && int.TryParse(name.Substring(u + 1), out int n) ? n : 0;
    }
}
