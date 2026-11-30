using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

/// <summary>
/// Lav Slime dusmanini kurar:
///  1) Surunme sheet'ini 16 kareye boler (498x418, ayak noktasi tabanin ortasi)
///  2) LavaSlimeCrawl.anim (12 fps, dongu) + LavaSlime.controller ("Crawl")
///  3) Prefabs/Enemies/LavaSlime.prefab: Rigidbody2D, govde CapsuleCollider2D, tum govdeyi saran hasar alani (trigger),
///     Health (50), EnemyBody (temas hasari), can bari, LavaSlimeEnemy
///  4) Map1'de duz, yurunebilir ve genis zeminlere 3 tane koyar (oyuncunun baslangicindan uzak, lav/gri platformlar haric)
/// Derlemeden sonra bir kez kendiliginden calisir. Elle: Tools > FarToHell > Dusman Ekle: Lav Slime
/// </summary>
public static class LavaSlimeSetup
{
    private const string SheetPath = "Assets/Sprites/LavaSlime/LavSlime_Surunme_Sheet.png";
    private const string ClipPath = "Assets/Sprites/LavaSlime/LavaSlimeCrawl.anim";
    private const string ControllerPath = "Assets/Animations/Enemies/LavaSlime.controller";
    private const string PrefabPath = "Assets/Prefabs/Enemies/LavaSlime.prefab";
    private const string MapScenePath = "Assets/Scenes/Map1.unity";
    private const int FrameW = 498, FrameH = 418, Frames = 16;
    private const float Fps = 12f;
    private const float PPU = 110f;                                   // ~3 birim boy
    private static readonly Vector2 Pivot = new Vector2(0.5f, 0.024f); // tabanin ortasi
    private const int PlaceCount = 3;
    private const string Key = "FarToHell.LavaSlime.v1";

    [InitializeOnLoadMethod]
    private static void Auto()
    {
        EditorApplication.delayCall += () =>
        {
            if (EditorPrefs.GetBool(Key, false)) return;
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            EditorPrefs.SetBool(Key, true);
            Debug.Log("[Lav Slime] " + Build());
        };
    }

    [MenuItem("Tools/FarToHell/Dusman Ekle: Lav Slime")]
    public static void Menu() => EditorUtility.DisplayDialog("Lav Slime", Build(), "Tamam");

    private static string Build()
    {
        var sprites = Slice();
        if (sprites == null || sprites.Length == 0) return "Sheet bulunamadi ya da bolunemedi: " + SheetPath;
        var controller = BuildAnimation(sprites);
        var prefab = BuildPrefab(sprites[0], controller);
        return "Prefab hazir (" + PrefabPath + "). " + Place(prefab);
    }

    private static Sprite[] Slice()
    {
        AssetDatabase.Refresh();
        var imp = AssetImporter.GetAtPath(SheetPath) as TextureImporter;
        if (imp == null) return null;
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
            meta[i] = new SpriteMetaData { name = "LavaSlime_" + i, rect = new Rect(i * FrameW, 0, FrameW, FrameH), alignment = (int)SpriteAlignment.Custom, pivot = Pivot };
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
        keys[sprites.Length] = new ObjectReferenceKeyframe { time = sprites.Length / Fps, value = sprites[0] };
        AnimationUtility.SetObjectReferenceCurve(clip, EditorCurveBinding.PPtrCurve("", typeof(SpriteRenderer), "m_Sprite"), keys);
        var st = AnimationUtility.GetAnimationClipSettings(clip); st.loopTime = true; AnimationUtility.SetAnimationClipSettings(clip, st);
        EditorUtility.SetDirty(clip);

        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        if (controller == null) controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        var sm = controller.layers[0].stateMachine;
        var crawl = sm.states.Select(x => x.state).FirstOrDefault(x => x.name == "Crawl") ?? sm.AddState("Crawl");
        crawl.motion = clip;
        sm.defaultState = crawl;
        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        return controller;
    }

    private static GameObject BuildPrefab(Sprite first, AnimatorController controller)
    {
        LayerMask ground = ReadGroundLayer();
        var root = new GameObject("LavaSlime");
        var visual = new GameObject("Visual");
        visual.transform.SetParent(root.transform, false);
        var sr = visual.AddComponent<SpriteRenderer>();
        sr.sprite = first;
        sr.sortingOrder = -1;
        var anim = visual.AddComponent<Animator>();
        anim.runtimeAnimatorController = controller;
        anim.applyRootMotion = false;

        var rb = root.AddComponent<Rigidbody2D>();
        rb.mass = 4f;
        rb.freezeRotation = true;
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

        ApplyColliders(root);

        var health = root.AddComponent<Health>();
        var hso = new SerializedObject(health);
        hso.FindProperty("maxHealth").intValue = 50;
        var inv = hso.FindProperty("invulnerableAfterHit"); if (inv != null) inv.floatValue = 0.15f;
        hso.ApplyModifiedPropertiesWithoutUndo();

        root.AddComponent<EnemyBody>();
        var enemy = root.AddComponent<LavaSlimeEnemy>();
        var eso = new SerializedObject(enemy);
        eso.FindProperty("groundLayer").intValue = ground.value;
        eso.ApplyModifiedPropertiesWithoutUndo();

        var bar = root.AddComponent<EnemyHealthBar>();
        var bso = new SerializedObject(bar);
        bso.FindProperty("offset").vector2Value = new Vector2(0f, 3.5f);
        bso.FindProperty("size").vector2Value = new Vector2(1.6f, 0.13f);
        bso.ApplyModifiedPropertiesWithoutUndo();

        root.transform.localScale = new Vector3(1.4f, 1.4f, 1f);   // biraz buyuk
        var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);
        return prefab;
    }

    /// <summary>Map1'de genis ve duz zeminlere (en az 6 hucre) yerlestirir; oyuncunun baslangicindan ve birbirinden uzak.</summary>
    private static string Place(GameObject prefab)
    {
        var map = EditorSceneManager.GetSceneByPath(MapScenePath);
        bool wasLoaded = map.IsValid() && map.isLoaded;
        if (!wasLoaded) map = EditorSceneManager.OpenScene(MapScenePath, OpenSceneMode.Additive);
        try
        {
            foreach (var r in map.GetRootGameObjects()) if (r.name.StartsWith("LavSlime_")) return "Map1'de zaten Lav Slime var, yenisi eklenmedi.";
            Tilemap g = null;
            foreach (var r in map.GetRootGameObjects())
                foreach (var tc in r.GetComponentsInChildren<TilemapCollider2D>(true)) { g = tc.GetComponent<Tilemap>(); if (g != null) break; }
            if (g == null) return "Zemin tilemap'i bulunamadi, sahneye koyulmadi.";
            Vector3 start = Vector3.zero;
            foreach (var r in map.GetRootGameObjects()) { var pm = r.GetComponentInChildren<PlayerMovement>(true); if (pm != null) { start = pm.transform.position; break; } }

            g.CompressBounds();
            var b = g.cellBounds; var cs = g.layoutGrid.cellSize;
            var spots = new System.Collections.Generic.List<Vector3>();
            for (int y = b.yMin; y < b.yMax; y++)
            {
                int run = 0;
                for (int x = b.xMin; x <= b.xMax; x++)
                {
                    var c = new Vector3Int(x, y, 0);
                    bool ok = x < b.xMax && g.HasTile(c) && !g.HasTile(c + Vector3Int.up) && !g.HasTile(c + Vector3Int.up * 2) && !IsPlatform(g, c);
                    if (ok) { run++; continue; }
                    if (run >= 6)
                    {
                        var mid = g.GetCellCenterWorld(new Vector3Int(x - 1 - run / 2, y, 0));
                        spots.Add(new Vector3(mid.x, mid.y + cs.y * 0.5f + 0.05f, 0f));
                    }
                    run = 0;
                }
            }
            // oyuncudan uzak (>25) ve birbirinden uzak (>30) olanlari sec
            var chosen = new System.Collections.Generic.List<Vector3>();
            foreach (var s in spots.OrderBy(s => (s - start).sqrMagnitude))
            {
                if ((s - start).magnitude < 25f) continue;
                if (chosen.Any(c => (c - s).magnitude < 30f)) continue;
                chosen.Add(s);
                if (chosen.Count >= PlaceCount) break;
            }
            int n = 0;
            foreach (var p in chosen)
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, map);
                go.name = "LavSlime_" + (++n);
                go.transform.position = p;
                Undo.RegisterCreatedObjectUndo(go, "Lav Slime ekle");
            }
            if (n == 0) return "Uygun zemin bulunamadi, sahneye koyulmadi (prefab'i elle surukleyebilirsin).";
            EditorSceneManager.MarkSceneDirty(map);
            if (!wasLoaded) { EditorSceneManager.SaveScene(map); return n + " tane Map1'e eklendi ve kaydedildi."; }
            return n + " tane Map1'e eklendi. Kalici olmasi icin Ctrl+S ile kaydet.";
        }
        finally
        {
            if (!wasLoaded) EditorSceneManager.CloseScene(map, true);
        }
    }

    private static bool IsPlatform(Tilemap g, Vector3Int c)
    {
        var t = g.GetTile(c); if (t == null) return false;
        string n = t.name.ToLowerInvariant();
        return n.Contains("platform");
    }

    private static LayerMask ReadGroundLayer()
    {
        var player = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Player.prefab");
        var pm = player != null ? player.GetComponent<PlayerMovement>() : null;
        if (pm == null) return 1 << 6;
        var prop = new SerializedObject(pm).FindProperty("groundLayer");
        return prop != null && prop.intValue != 0 ? prop.intValue : (1 << 6);
    }

    // sprite'in dis hatti (kare 0, dunya birimi, pivot = tabanin ortasi)
    private static readonly Vector2[] Outline =
    {
        new Vector2(1.491f, 1.306f), new Vector2(1.487f, 1.028f), new Vector2(1.436f, 0.745f), new Vector2(1.325f, 0.467f), new Vector2(1.117f, 0.246f),
        new Vector2(0.845f, 0.118f), new Vector2(0.550f, 0.091f), new Vector2(0.273f, 0.087f), new Vector2(-0.006f, 0.082f), new Vector2(-0.315f, 0.085f),
        new Vector2(-0.702f, 0.083f), new Vector2(-1.255f, 0.087f), new Vector2(-1.636f, 0.386f), new Vector2(-1.039f, 1.006f), new Vector2(-0.718f, 1.306f),
        new Vector2(-0.587f, 1.502f), new Vector2(-0.497f, 1.676f), new Vector2(-0.431f, 1.867f), new Vector2(-0.334f, 2.066f), new Vector2(-0.201f, 2.288f),
        new Vector2(-0.004f, 2.520f), new Vector2(0.273f, 2.751f), new Vector2(0.633f, 2.883f), new Vector2(1.050f, 2.919f), new Vector2(1.457f, 2.791f),
        new Vector2(1.644f, 2.399f), new Vector2(1.387f, 1.842f), new Vector2(1.443f, 1.573f),
    };

    /// <summary>Diger moblar gibi: fiziksel govde = kapsul (zemine basar, oyuncuyla carpisir); tum govdeyi saran cokgen = hasar alani (trigger).
    /// Kilic cokgene deger; oyuncu cokgene ya da govdeye degince carpisma hasari alir (EnemyBody). Baska saldirisi yok.</summary>
    public static void ApplyColliders(GameObject root)
    {
        foreach (var c in root.GetComponents<Collider2D>()) Object.DestroyImmediate(c, true);
        var cap = root.AddComponent<CapsuleCollider2D>();
        cap.isTrigger = false;
        cap.direction = CapsuleDirection2D.Horizontal;
        cap.size = new Vector2(2.7f, 1.7f);
        cap.offset = new Vector2(0f, 0.9f);
        var poly = root.AddComponent<PolygonCollider2D>();
        poly.isTrigger = true;
        poly.pathCount = 1;
        poly.SetPath(0, Outline);
    }

    // Onceden kurulmus prefab'in collider'larini bir kez yenile (sahnedekiler prefab'a bagli, onlar da guncellenir)
    [InitializeOnLoadMethod]
    private static void FixColliders()
    {
        EditorApplication.delayCall += () =>
        {
            const string k = "FarToHell.LavaSlimeColliders.v1";
            if (EditorPrefs.GetBool(k, false)) return;
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) == null) return;
            EditorPrefs.SetBool(k, true);
            var root = PrefabUtility.LoadPrefabContents(PrefabPath);
            ApplyColliders(root);
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            PrefabUtility.UnloadPrefabContents(root);
            Debug.Log("[Lav Slime] Collider'lar diger moblar gibi kuruldu: govde kapsulu + sekle oturan hasar alani.");
        };
    }

    private static int Index(string name)
    {
        int u = name.LastIndexOf('_');
        return u >= 0 && int.TryParse(name.Substring(u + 1), out int n) ? n : 0;
    }
}
