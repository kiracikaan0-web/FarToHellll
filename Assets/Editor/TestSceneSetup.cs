using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Sistemleri denemek icin bos test sahnesi: Tools > FarToHell > Test Sahnesi (Sistemler) Kur
///  - Assets/Scenes/TestSistemler.unity: duz zemin, iki platform, karakter, kontrol noktasi, satici, 2 iskelet
///  - Gecici satici gorseli Assets/Sprites/NPC/Vendor_Placeholder.png olarak kaydedilir (tasarimci gorseli gelince degistir)
///  - Build Settings'e eklenir (olunce sahne yeniden yuklenebilsin diye); ana menudeki BASLA yine Map1'i acar
///  - Bu sahne acikken Play'e basinca ana menuye gitmeden dogrudan bu sahne baslar
///  - Kisayollar (sadece bu sahnede): F1 +10 Altin, F2 doldur, F3 iskelet, F4 canta bosalt
/// Tekrar calistirirsan sahneyi bastan kurar.
/// </summary>
public static class TestSceneSetup
{
    public const string ScenePath = "Assets/Scenes/TestSistemler.unity";
    private const string PlayerPrefab = "Assets/Prefabs/Player.prefab";
    private const string CheckpointPrefab = "Assets/Prefabs/Checkpoint.prefab";
    private const string SkeletonPrefab = "Assets/Prefabs/Enemies/Skeleton2.prefab";
    private const string VendorSpritePath = "Assets/Sprites/NPC/Vendor_Placeholder.png";
    private const float K = 1.5f;              // Map1 ile ayni karakter boyu
    private const float VendorHeight = 4.2f;   // olcek 1 iken satici boyu

    [MenuItem("Tools/FarToHell/Test Sahnesi (Sistemler) Kur")]
    public static void Build()
    {
        var playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab);
        if (playerPrefab == null) { Fail(PlayerPrefab + " bulunamadi."); return; }
        if (File.Exists(ScenePath) &&
            !EditorUtility.DisplayDialog("Test Sahnesi", ScenePath + " zaten var. Bastan kurulsun mu? (Icine elle koyduklarin silinir)", "Evet", "Vazgec"))
            return;
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        var vendorSprite = EnsureVendorSprite();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // Kamera
        var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
        var cam = camGo.AddComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = 22f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.07f, 0.03f, 0.04f, 1f);
        camGo.transform.position = new Vector3(0f, 6f, -10f);
        camGo.AddComponent<AudioListener>();
        camGo.AddComponent<CameraFollow>();

        // Zemin ve duvarlar (gecici kutular)
        int ground = LayerMask.NameToLayer("Ground");
        if (ground < 0) ground = 6;
        var level = new GameObject("Zemin");
        Block(level.transform, "Taban", new Vector2(20f, -2f), new Vector2(170f, 4f), new Color(0.32f, 0.10f, 0.09f), ground);
        Block(level.transform, "SolDuvar", new Vector2(-66f, 18f), new Vector2(4f, 44f), new Color(0.22f, 0.07f, 0.07f), ground);
        Block(level.transform, "SagDuvar", new Vector2(106f, 18f), new Vector2(4f, 44f), new Color(0.22f, 0.07f, 0.07f), ground);
        Block(level.transform, "Platform1", new Vector2(-38f, 7f), new Vector2(14f, 1.6f), new Color(0.40f, 0.14f, 0.11f), ground);
        Block(level.transform, "Platform2", new Vector2(-52f, 14f), new Vector2(12f, 1.6f), new Color(0.40f, 0.14f, 0.11f), ground);

        // Karakter
        var player = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab, scene);
        player.name = "Player";
        player.transform.position = new Vector3(0f, 0.2f, 0f);
        var ps = player.transform.localScale;
        player.transform.localScale = new Vector3(Mathf.Sign(ps.x == 0 ? 1 : ps.x) * K, K, 1f);
        camGo.transform.position = new Vector3(0f, 0.2f + 2f, -10f);

        // Kontrol noktasi
        var cpPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(CheckpointPrefab);
        if (cpPrefab != null)
        {
            var cp = (GameObject)PrefabUtility.InstantiatePrefab(cpPrefab, scene);
            cp.name = "KontrolNoktasi";
            cp.transform.position = new Vector3(-18f, 0f, 0f);
            cp.transform.localScale = new Vector3(K, K, 1f);
            var c = cp.GetComponent<Checkpoint>();
            if (c != null)
            {
                var so = new SerializedObject(c);
                var r = so.FindProperty("interactRadius");
                if (r != null) r.floatValue *= K;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        // Satici
        var vendorGo = new GameObject("Satici");
        vendorGo.transform.position = new Vector3(14f, 0f, 0f);
        vendorGo.transform.localScale = new Vector3(K, K, 1f);
        var visual = new GameObject("Visual");
        visual.transform.SetParent(vendorGo.transform, false);
        var vsr = visual.AddComponent<SpriteRenderer>();
        vsr.sprite = vendorSprite;
        var vendor = vendorGo.AddComponent<Vendor>();
        var vso = new SerializedObject(vendor);
        vso.FindProperty("appearance").objectReferenceValue = vendorSprite;
        vso.ApplyModifiedPropertiesWithoutUndo();

        // Iskeletler (altin kasmak icin)
        var skPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SkeletonPrefab);
        if (skPrefab != null)
        {
            var root = new GameObject("Iskeletler");
            float pk = Mathf.Abs(skPrefab.transform.localScale.y) * K;
            foreach (float x in new[] { 50f, 78f })
            {
                var sk = (GameObject)PrefabUtility.InstantiatePrefab(skPrefab, scene);
                sk.transform.SetParent(root.transform, false);
                sk.transform.position = new Vector3(x, 0.05f, 0f);
                sk.transform.localScale = new Vector3(pk, pk, 1f);   // sola (oyuncuya) baksin
            }
        }

        // Test kisayollari
        var cheats = new GameObject("TestKisayollari (F1-F4)").AddComponent<DevCheats>();
        var cso = new SerializedObject(cheats);
        cso.FindProperty("skeletonPrefab").objectReferenceValue = skPrefab;
        cso.ApplyModifiedPropertiesWithoutUndo();

        Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
        EditorSceneManager.SaveScene(scene, ScenePath);
        AddToBuildSettings();
        Selection.activeGameObject = vendorGo;

        EditorUtility.DisplayDialog("Test Sahnesi",
            "Hazir: " + ScenePath + "\n\n" +
            "Play'e bas: bu sahne dogrudan baslar (ana menuye gitmez).\n" +
            "Saticinin yanina gel, E ile alisveris. Iskeletleri kesip altin topla ya da F1 ile +10 altin.\n" +
            "Alinan iksirleri 1-4 tuslariyla kullan.\n\n" +
            "Satici gorseli gecici: " + VendorSpritePath + "\n" +
            "Tasarimci gorseli gelince Satici > Appearance alanina surukle.", "Tamam");
    }

    private static Sprite white;

    private static void Block(Transform parent, string name, Vector2 center, Vector2 size, Color color, int layer)
    {
        if (white == null) white = EnsureWhiteSprite();
        var go = new GameObject(name) { layer = layer };
        go.transform.SetParent(parent, false);
        go.transform.position = center;
        go.transform.localScale = new Vector3(size.x, size.y, 1f);   // beyaz kare 1x1 birim
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = white;
        sr.color = color;
        sr.sortingOrder = -5;
        var col = go.AddComponent<BoxCollider2D>();
        col.size = Vector2.one;
    }

    private const string WhitePath = "Assets/Sprites/Test/Beyaz.png";

    private static Sprite EnsureWhiteSprite()
    {
        if (!File.Exists(WhitePath))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(WhitePath));
            var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
            var px = new Color[16];
            for (int i = 0; i < px.Length; i++) px[i] = Color.white;
            tex.SetPixels(px); tex.Apply();
            File.WriteAllBytes(WhitePath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(WhitePath, ImportAssetOptions.ForceUpdate);
            var imp = (TextureImporter)AssetImporter.GetAtPath(WhitePath);
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.filterMode = FilterMode.Point;
            imp.mipmapEnabled = false;
            imp.spritePixelsPerUnit = 4f;
            var st = new TextureImporterSettings();
            imp.ReadTextureSettings(st);
            st.spriteMeshType = SpriteMeshType.FullRect;
            imp.SetTextureSettings(st);
            imp.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(WhitePath);
    }

    /// <summary>Gecici satici gorselini PNG olarak kaydeder (yoksa) ve sprite olarak dondurur.</summary>
    private static Sprite EnsureVendorSprite()
    {
        if (!File.Exists(VendorSpritePath))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(VendorSpritePath));
            var tex = PlaceholderIcons.Vendor(26f / VendorHeight).texture;
            File.WriteAllBytes(VendorSpritePath, tex.EncodeToPNG());
            AssetDatabase.ImportAsset(VendorSpritePath, ImportAssetOptions.ForceUpdate);
            var imp = (TextureImporter)AssetImporter.GetAtPath(VendorSpritePath);
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.filterMode = FilterMode.Point;
            imp.textureCompression = TextureImporterCompression.Uncompressed;
            imp.mipmapEnabled = false;
            imp.spritePixelsPerUnit = 26f / VendorHeight;
            var settings = new TextureImporterSettings();
            imp.ReadTextureSettings(settings);
            settings.spriteAlignment = (int)SpriteAlignment.BottomCenter;
            imp.SetTextureSettings(settings);
            imp.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(VendorSpritePath);
    }

    private static void AddToBuildSettings()
    {
        var list = EditorBuildSettings.scenes.ToList();
        if (list.Any(s => s.path == ScenePath)) return;
        list.Add(new EditorBuildSettingsScene(ScenePath, true));
        EditorBuildSettings.scenes = list.ToArray();
    }

    private static void Fail(string msg) => EditorUtility.DisplayDialog("Test Sahnesi", msg, "Tamam");
}
