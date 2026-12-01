using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

/// <summary>
/// Siyah, savrulan otlari Map1'in duz ve uzerinde yurunebilen zeminlerine koyar (arka katman):
///  1) Ot sheet'lerini boler (serit 16 x 512x160, obek 16 x 256x200), 90 PPU, alttan pivot
///  2) Zemin tilemap'inde "yurunebilir duz yuzey" bulur: karo dolu, ustunde 2 hucre bos (karakter sigar), yuzey egimsiz (isinla kontrol);
///     platformlar haric (gri tas ve lav platform karolari, Platform_Red)
///  3) Yan yana duz hucreleri tek seride birlestirir; her serit icin uzunlugu kadar (Tiled) dikissiz tekrar eden ot koyar
///  4) Uzun seritlere ara ara daha uzun ot obekleri ekler
/// Otlar zeminin ARKASINDA cizilir (dipleri karonun arkasinda kalir), oyuncu ve dusmanlarin da arkasinda; collider yok.
/// Hepsi "Arka Otlar (otomatik)" altinda; tekrar calistirinca eskiyi silip bastan kurar.
/// Derlemeden sonra bir kez kendiliginden calisir. Elle: Tools > FarToHell > Map1'e Arka Otlari Ekle
/// </summary>
public static class GrassSetup
{
    private const string StripPath = "Assets/Sprites/Grass/SiyahOt_Serit_Anim.png";
    private const string TuftPath = "Assets/Sprites/Grass/SiyahOt_Obek_Anim.png";
    private const string SegPath = "Assets/Sprites/Grass/SiyahOt_Parcali_Anim.png";   // 10 satir x 16 kare, 128x160
    private static Sprite[][] Segs;
    private const string MapScenePath = "Assets/Scenes/Map1.unity";
    private const string RootName = "Arka Otlar (otomatik)";
    private const string Key = "FarToHell.GrassSetup.v8";
    private const int Frames = 16;
    private const float PPU = 22.5f;        // serit 160 px -> ~7.1 birim boy (4 kat buyuk)
    private const float Fps = 12f;
    private const float Sink = 0.55f;       // dibi (toprak bandi) zeminin arkasina gomulsun
    private const int StripOrder = -6, TuftOrder = -5;   // arka plan (-200) onunde; dusman (-1), oyuncu (0), zemin (0) arkasinda
    private const float TuftChancePerCell = 0.12f;
    // agaclar (TasLav: olu agac, kurumus agac) - otlarin arkasinda, seyrek
    private static readonly string[] TreeSprites = { "Assets/Sprites/Tiles/TasLav/Parca_07.png", "Assets/Sprites/Tiles/TasLav/Parca_05.png" };
    private const float TreeChancePerCell = 0f;   // agaclar kapali (istenirse 0.09 yap)
    private const float TreeGap = 20f;              // iki agac arasi en az (birim)
    private const float TreeScaleMin = 2.2f, TreeScaleMax = 2.9f;   // ~7-9 birim boy (otlardan uzun)
    private const int TreeOrder = -7;
    private static Sprite[] trees;
    private static readonly List<float[]> treeSpots = new List<float[]>();
    // kaburgalar (TasLav: kucuk ve buyuk kaburga) - otlarin ONUNDE, oyuncu ve dusmanlarin arkasinda
    private static readonly string[] RibSprites = { "Assets/Sprites/Tiles/TasLav/Parca_25.png", "Assets/Sprites/Tiles/TasLav/Parca_29.png" };
    private const float RibChancePerCell = 0.1f;
    private const float RibGap = 15f;               // iki kaburga arasi en az (birim)
    private const float RibScaleMin = 1.8f, RibScaleMax = 2.3f;   // ~2-3 birim boy: otlarin (~7 birim) yaklasik ucte biri
    private const int RibOrder = -4;                 // otlar (-6, -5) onunde; dusman (-1), oyuncu (0) arkasinda
    private static Sprite[] ribs;
    private static readonly List<float[]> ribSpots = new List<float[]>();

    [InitializeOnLoadMethod]
    private static void Auto()
    {
        EditorApplication.delayCall += () =>
        {
            if (EditorPrefs.GetBool(Key, false)) return;
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            EditorPrefs.SetBool(Key, true);
            Debug.Log("[Ot] " + Build());
        };
    }

    [MenuItem("Tools/FarToHell/Map1'e Arka Otlari Ekle")]
    public static void Menu() => EditorUtility.DisplayDialog("Ot", Build(), "Tamam");

    private static Sprite[] Slice(string path, int fw, int fh)
    {
        AssetDatabase.Refresh();
        var imp = AssetImporter.GetAtPath(path) as TextureImporter;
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
        var s = new TextureImporterSettings(); imp.ReadTextureSettings(s); s.spriteMeshType = SpriteMeshType.FullRect; imp.SetTextureSettings(s);
        string prefix = System.IO.Path.GetFileNameWithoutExtension(path) + "_";
        var meta = new SpriteMetaData[Frames];
        for (int i = 0; i < Frames; i++)
            meta[i] = new SpriteMetaData { name = prefix + i, rect = new Rect(i * fw, 0, fw, fh), alignment = (int)SpriteAlignment.BottomCenter, pivot = new Vector2(0.5f, 0f) };
        imp.spritesheet = meta;
#pragma warning restore 0618
        imp.SaveAndReimport();
        return AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().OrderBy(x => Index(x.name)).ToArray();
    }

    /// <summary>Parcali ot atlasi: satir 0-3 normal parca, 4 sol uc, 5-8 sag uc (parca 0-3), 9 iki uc. Her satir 16 kare.</summary>
    private static Sprite[][] SliceSegments()
    {
        AssetDatabase.Refresh();
        var imp = AssetImporter.GetAtPath(SegPath) as TextureImporter;
        if (imp == null) return null;
        imp.GetSourceTextureWidthAndHeight(out int w, out int h);
#pragma warning disable 0618
        imp.textureType = TextureImporterType.Sprite;
        imp.spriteImportMode = SpriteImportMode.Multiple;
        imp.spritePixelsPerUnit = PPU;
        imp.mipmapEnabled = false;
        imp.filterMode = FilterMode.Bilinear;
        imp.alphaIsTransparency = true;
        imp.maxTextureSize = 4096;
        imp.textureCompression = TextureImporterCompression.Uncompressed;
        var meta = new SpriteMetaData[10 * Frames];
        for (int r = 0; r < 10; r++)
            for (int i = 0; i < Frames; i++)
                meta[r * Frames + i] = new SpriteMetaData { name = "OtParca_" + r + "_" + i, rect = new Rect(i * 128, h - (r + 1) * 160, 128, 160), alignment = (int)SpriteAlignment.BottomCenter, pivot = new Vector2(0.5f, 0f) };
        imp.spritesheet = meta;
#pragma warning restore 0618
        imp.SaveAndReimport();
        var all = AssetDatabase.LoadAllAssetsAtPath(SegPath).OfType<Sprite>().ToDictionary(s => s.name);
        var res = new Sprite[10][];
        for (int r = 0; r < 10; r++)
        {
            res[r] = new Sprite[Frames];
            for (int i = 0; i < Frames; i++) if (!all.TryGetValue("OtParca_" + r + "_" + i, out res[r][i])) return null;
        }
        return res;
    }

    private static string Build()
    {
        var strip = Slice(StripPath, 512, 160);
        var tuft = Slice(TuftPath, 256, 200);
        Segs = SliceSegments();
        if (Segs == null) return "Parcali ot sheet'i bulunamadi: " + SegPath;
        trees = TreeSprites.Select(p => AssetDatabase.LoadAssetAtPath<Sprite>(p)).Where(s => s != null).ToArray();
        treeSpots.Clear();
        ribs = RibSprites.Select(p => AssetDatabase.LoadAssetAtPath<Sprite>(p)).Where(s => s != null).ToArray();
        ribSpots.Clear();
        if (strip == null || strip.Length < Frames || tuft == null || tuft.Length < Frames) return "Ot sheet'leri bulunamadi/bolunemedi (Assets/Sprites/Grass).";

        var map = EditorSceneManager.GetSceneByPath(MapScenePath);
        bool wasLoaded = map.IsValid() && map.isLoaded;
        if (!wasLoaded) map = EditorSceneManager.OpenScene(MapScenePath, OpenSceneMode.Additive);
        try
        {
            Tilemap ground = null;
            foreach (var r in map.GetRootGameObjects())
                foreach (var tc in r.GetComponentsInChildren<TilemapCollider2D>(true)) { ground = tc.GetComponent<Tilemap>(); if (ground != null) break; }
            if (ground == null) return "Map1'de collider'li (zemin) tilemap bulunamadi.";
            int mask = 1 << ground.gameObject.layer;

            foreach (var r in map.GetRootGameObjects()) if (r.name == RootName) Undo.DestroyObjectImmediate(r);
            var root = new GameObject(RootName);
            SceneManager.MoveGameObjectToScene(root, map);
            Undo.RegisterCreatedObjectUndo(root, "Arka otlar");

            Physics2D.SyncTransforms();
            ground.CompressBounds();
            var b = ground.cellBounds;
            var cs = ground.layoutGrid.cellSize;
            var rnd = new System.Random(4242);
            int strips = 0, tufts = 0;

            for (int y = b.yMin; y < b.yMax; y++)
            {
                int runStart = int.MinValue; float runY = 0f;
                for (int x = b.xMin; x <= b.xMax; x++)
                {
                    float surfY = 0f;
                    bool ok = x < b.xMax && IsWalkable(ground, mask, new Vector3Int(x, y, 0), cs, out surfY);
                    if (ok && runStart != int.MinValue && Mathf.Abs(surfY - runY) > 0.25f) ok = false;   // yukseklik degisirse yeni serit
                    if (ok && runStart == int.MinValue) { runStart = x; runY = surfY; continue; }
                    if (ok) continue;
                    if (runStart != int.MinValue)
                    {
                        Place(root.transform, ground, runStart, x - 1, y, runY, cs, strip, tuft, rnd, ref strips, ref tufts);
                        runStart = int.MinValue;
                    }
                    // bu hucre duz degilse ama yeni bir serit baslatabiliyorsa
                    if (x < b.xMax && IsWalkable(ground, mask, new Vector3Int(x, y, 0), cs, out float sy2)) { runStart = x; runY = sy2; }
                }
            }

            EditorSceneManager.MarkSceneDirty(map);
            string msg = strips + " ot seridi, " + tufts + " ot obegi ve " + ribSpots.Count + " kaburga duz zeminlere eklendi (\"" + RootName + "\" altinda).";
            if (!wasLoaded) { EditorSceneManager.SaveScene(map); return msg + " Map1 kaydedildi."; }
            return msg + " Kalici olmasi icin Ctrl+S ile kaydet.";
        }
        finally
        {
            if (!wasLoaded) EditorSceneManager.CloseScene(map, true);
        }
    }

    /// <summary>Yurunebilir duz yuzey: karo dolu, ustunde 2 hucre bos, yukaridan inen isin egimsiz bir yuzeye carpiyor.</summary>
    private static bool IsWalkable(Tilemap g, int mask, Vector3Int c, Vector3 cs, out float surfaceY)
    {
        surfaceY = 0f;
        if (!g.HasTile(c) || g.HasTile(c + Vector3Int.up) || g.HasTile(c + Vector3Int.up * 2)) return false;
        // platformlara ot konmaz: gri tas / lav platform karolari (_TumSayfa_saydam setinden) ve Platform_Red
        if (IsPlatformTile(g, c)) return false;
        var center = g.GetCellCenterWorld(c);
        float top = center.y + cs.y * 0.5f;
        // hucrenin uc noktasinda yuzey ayni hizada ve duz olmali
        float sum = 0f;
        foreach (float fx in new[] { -0.3f, 0f, 0.3f })
        {
            var hit = Physics2D.Raycast(new Vector2(center.x + fx * cs.x, top + cs.y), Vector2.down, cs.y * 1.6f, mask);
            if (hit.collider == null || hit.normal.y < 0.94f) return false;
            sum += hit.point.y;
        }
        surfaceY = sum / 3f;
        return true;
    }

    /// <summary>Kaburgayi kilicla kirilabilir yap: trigger collider + BreakableProp (parca sprite'lari: kucuk kemikler).</summary>
    public static void MakeBreakable(GameObject go)
    {
        var sr = go.GetComponent<SpriteRenderer>(); if (sr == null || sr.sprite == null) return;
        var box = go.GetComponent<BoxCollider2D>(); if (box == null) box = go.AddComponent<BoxCollider2D>();
        box.isTrigger = true;
        var b = sr.sprite.bounds; box.size = new Vector2(b.size.x * 0.85f, b.size.y * 0.85f); box.offset = b.center;
        var bp = go.GetComponent<BreakableProp>(); if (bp == null) bp = go.AddComponent<BreakableProp>();
        var shards = new[] { "Parca_17", "Parca_13", "Parca_28", "Parca_16" }.Select(n => AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/Tiles/TasLav/" + n + ".png")).Where(s => s != null).ToArray();
        bp.Setup(shards);
        EditorUtility.SetDirty(go);
    }

    // Sahnede zaten olan kaburgalari bir kez kirilabilir yap
    [InitializeOnLoadMethod]
    private static void UpgradeRibs()
    {
        EditorApplication.delayCall += () =>
        {
            const string k = "FarToHell.BreakableRibs.v1";
            if (EditorPrefs.GetBool(k, false)) return;
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            EditorPrefs.SetBool(k, true);
            var map = EditorSceneManager.GetSceneByPath(MapScenePath);
            bool wasLoaded = map.IsValid() && map.isLoaded;
            if (!wasLoaded) map = EditorSceneManager.OpenScene(MapScenePath, OpenSceneMode.Additive);
            int n = 0;
            try
            {
                foreach (var r in map.GetRootGameObjects())
                    foreach (var t in r.GetComponentsInChildren<Transform>(true))
                        if (t.name == "Kaburga") { MakeBreakable(t.gameObject); n++; }
                if (n > 0) { EditorSceneManager.MarkSceneDirty(map); if (!wasLoaded) EditorSceneManager.SaveScene(map); }
            }
            finally { if (!wasLoaded) EditorSceneManager.CloseScene(map, true); }
            Debug.Log("[Ot] " + n + " kaburga kilicla kirilabilir yapildi." + (wasLoaded && n > 0 ? " Ctrl+S ile kaydet." : ""));
        };
    }

    private static bool IsPlatformTile(Tilemap g, Vector3Int c)
    {
        var tile = g.GetTile(c);
        if (tile == null) return false;
        string n = tile.name.ToLowerInvariant();
        if (n.Contains("platform") || n.Contains("tumsayfa")) return true;
        var sp = g.GetSprite(c);
        if (sp != null && sp.texture != null) { string t = sp.texture.name.ToLowerInvariant(); if (t.Contains("tumsayfa") || t.Contains("platform")) return true; }
        return false;
    }

    private static void Place(Transform root, Tilemap g, int x0, int x1, int y, float surfY, Vector3 cs, Sprite[] strip, Sprite[] tuft, System.Random rnd, ref int strips, ref int tufts)
    {
        float left = g.GetCellCenterWorld(new Vector3Int(x0, y, 0)).x - cs.x * 0.5f + 0.15f;
        float right = g.GetCellCenterWorld(new Vector3Int(x1, y, 0)).x + cs.x * 0.5f - 0.15f;
        float len = right - left;
        if (len < 1f) return;

        // serit parcalardan kurulur: bastaki parca sol uc, sondaki sag uc (otlar kenara dogru kisalir, kesik gorunmez),
        // aradakiler normal parcalar; toplam boy zemine tam otursun diye parcalar hafifce genisletilip daraltilir
        float segW = Segs[0][0].bounds.size.x;
        int m = Mathf.Max(1, Mathf.RoundToInt(len / segW));
        float sx = len / (m * segW);
        var go = new GameObject("Ot_Serit");
        go.transform.SetParent(root, false);
        go.transform.position = new Vector3((left + right) * 0.5f, surfY - Sink, 0f);
        float phase = go.transform.position.x, off = (float)rnd.NextDouble() * 0.15f;
        for (int k = 0; k < m; k++)
        {
            int seg = k % 4;
            int row = m == 1 ? 9 : k == 0 ? 4 : k == m - 1 ? 5 + seg : seg;
            var p = new GameObject("Parca");
            p.transform.SetParent(go.transform, false);
            p.transform.localPosition = new Vector3(-len * 0.5f + (k + 0.5f) * segW * sx, 0f, 0f);
            p.transform.localScale = new Vector3(sx, 1f, 1f);
            var psr = p.AddComponent<SpriteRenderer>();
            psr.sprite = Segs[row][0];
            psr.sortingOrder = StripOrder;
            p.AddComponent<GrassSway>().Setup(Segs[row], Fps, off, phase);   // ayni zemindeki parcalar birlikte sallanir
        }
        strips++;

        // kaburgalar: seyrek, kenarlardan uzak, otlarin onunde, dibi zemine hafif gomulu
        if (ribs != null && ribs.Length > 0)
            for (int i = 0; i < x1 - x0 + 1; i++)
            {
                if (rnd.NextDouble() > RibChancePerCell) continue;
                float rx = left + cs.x * (i + 0.25f + (float)rnd.NextDouble() * 0.5f);
                if (rx < left + 2.5f || rx > right - 2.5f) continue;
                if (ribSpots.Any(p => Mathf.Abs(p[0] - rx) < RibGap && Mathf.Abs(p[1] - surfY) < 6f)) continue;
                var rg = new GameObject("Kaburga");
                rg.transform.SetParent(root, false);
                float s = Mathf.Lerp(RibScaleMin, RibScaleMax, (float)rnd.NextDouble());
                rg.transform.position = new Vector3(rx, surfY - 0.2f, 0f);
                rg.transform.localScale = new Vector3(rnd.NextDouble() < 0.5 ? -s : s, s, 1f);
                var rsr = rg.AddComponent<SpriteRenderer>();
                rsr.sprite = ribs[rnd.Next(ribs.Length)];
                rsr.sortingOrder = RibOrder;
                MakeBreakable(rg);
                ribSpots.Add(new[] { rx, surfY });
            }

        // agaclar: seyrek, kenarlardan uzak, birbirinden en az TreeGap uzak
        if (trees != null && trees.Length > 0)
            for (int i = 0; i < x1 - x0 + 1; i++)
            {
                if (rnd.NextDouble() > TreeChancePerCell) continue;
                float tx = left + cs.x * (i + 0.5f);
                if (tx < left + 3f || tx > right - 3f) continue;
                var tc = new Vector3Int(x0 + i, y, 0);   // uzun agac: ustunde 3 hucre bosluk olsun (tavana degmesin)
                if (g.HasTile(tc + Vector3Int.up * 3)) continue;
                if (treeSpots.Any(p => Mathf.Abs(p[0] - tx) < TreeGap && Mathf.Abs(p[1] - surfY) < 6f)) continue;
                var tg = new GameObject("Agac");
                tg.transform.SetParent(root, false);
                float s = Mathf.Lerp(TreeScaleMin, TreeScaleMax, (float)rnd.NextDouble());
                tg.transform.position = new Vector3(tx, surfY - 0.25f, 0f);
                tg.transform.localScale = new Vector3(rnd.NextDouble() < 0.5 ? -s : s, s, 1f);
                var trr = tg.AddComponent<SpriteRenderer>();
                trr.sprite = trees[rnd.Next(trees.Length)];
                trr.sortingOrder = TreeOrder;
                trr.color = new Color(0.55f, 0.5f, 0.52f, 1f);   // arka katman: biraz koyu
                treeSpots.Add(new[] { tx, surfY });
            }

        // uzun seritlere ara ara daha uzun obekler (kenarlardan uzak)
        int cells = x1 - x0 + 1;
        for (int i = 0; i < cells; i++)
        {
            if (rnd.NextDouble() > TuftChancePerCell) continue;
            float px = left + cs.x * (i + 0.2f + (float)rnd.NextDouble() * 0.6f);
            if (px < left + 2.5f || px > right - 2.5f) continue;
            var t = new GameObject("Ot_Obek");
            t.transform.SetParent(root, false);
            float s = 0.75f + (float)rnd.NextDouble() * 0.45f;
            t.transform.position = new Vector3(px, surfY - Sink * 0.6f, 0f);
            t.transform.localScale = new Vector3(rnd.NextDouble() < 0.5 ? -s : s, s, 1f);
            var tr = t.AddComponent<SpriteRenderer>();
            tr.sprite = tuft[0];
            tr.sortingOrder = TuftOrder;
            t.AddComponent<GrassSway>().Setup(tuft, Fps, (float)rnd.NextDouble() * 0.3f);
            tufts++;
        }
    }

    private static int Index(string name)
    {
        int u = name.LastIndexOf('_');
        return u >= 0 && int.TryParse(name.Substring(u + 1), out int n) ? n : 0;
    }
}
