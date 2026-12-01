using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>
/// Kemik yigini resmini (Decor/BonePile.png) Map1'in ortasina, zeminin ustune tam oturacak sekilde koyar.
///  - Zemin tilemap'inin (collider'li) yatay ortasini bulur
///  - Yiginin kaplayacagi her sutunda zeminin ust yuzeyini bulur; en cok tekrar eden yukseklige oturtur
///  - Resmin alt kenari zemine hafifce gomulur (arada bosluk gorunmesin); zeminin, otlarin ve karakterlerin arkasinda cizilir
/// "Kemik Yigini" adli obje; tekrar calistirinca eskisini silip bastan koyar. Sonra elle tasiyip buyutebilirsin.
/// Derlemeden sonra bir kez kendiliginden calisir. Elle: Tools > FarToHell > Map1'e Kemik Yigini Koy
/// </summary>
public static class BonePilePlacer
{
    private const string SpritePath = "Assets/Sprites/Decor/BonePile.png";
    private const string MapScenePath = "Assets/Scenes/Map1.unity";
    private const string ObjName = "Kemik Yigini";
    private const string Key = "FarToHell.BonePilePlacer.v1";
    private const float Width = 24f;      // dunya birimi (8 karo); boyu orantili ~7.2 birim
    private const float Sink = 0.25f;     // alt kenar zeminin arkasina ne kadar gomulsun
    private const int Order = -7;         // arka plan (-200) onunde; otlar (-6/-5), kaburgalar (-4), zemin/oyuncu (0) arkasinda

    [InitializeOnLoadMethod]
    private static void Auto()
    {
        EditorApplication.delayCall += () =>
        {
            if (EditorPrefs.GetBool(Key, false)) return;
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            EditorPrefs.SetBool(Key, true);
            Debug.Log("[Kemik Yigini] " + Place());
        };
    }

    [MenuItem("Tools/FarToHell/Map1'e Kemik Yigini Koy")]
    public static void Menu() => EditorUtility.DisplayDialog("Kemik Yigini", Place(), "Tamam");

    private static string Place()
    {
        var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(SpritePath);
        if (sprite == null) return "Resim bulunamadi: " + SpritePath;

        var map = EditorSceneManager.GetSceneByPath(MapScenePath);
        bool wasLoaded = map.IsValid() && map.isLoaded;
        if (!wasLoaded) map = EditorSceneManager.OpenScene(MapScenePath, OpenSceneMode.Additive);
        try
        {
            Tilemap tm = null;
            foreach (var r in map.GetRootGameObjects())
            {
                var tc = r.GetComponentInChildren<TilemapCollider2D>(true);
                if (tc != null) { tm = tc.GetComponent<Tilemap>(); break; }
            }
            if (tm == null) return "Map1'de zemin tilemap'i (TilemapCollider2D) bulunamadi.";
            tm.CompressBounds();
            var b = tm.cellBounds;

            // haritanin yatay ortasi (dunya)
            Vector3 wMin = tm.CellToWorld(b.min), wMax = tm.CellToWorld(b.max);
            float midX = (wMin.x + wMax.x) * 0.5f;

            // yiginin kaplayacagi sutunlar
            Vector3 cs = tm.layoutGrid.cellSize;
            float cellW = Mathf.Abs(cs.x * tm.transform.lossyScale.x);
            int midCol = tm.WorldToCell(new Vector3(midX, (wMin.y + wMax.y) * 0.5f, 0f)).x;
            int half = Mathf.CeilToInt(Width * 0.5f / cellW);

            // her sutunda zeminin ust yuzeyi: alttan baslayip ilk dolu blogun en ust hucresi
            var tops = new List<int>();
            for (int x = midCol - half; x <= midCol + half; x++)
            {
                int y = b.yMin;
                while (y < b.yMax && !tm.HasTile(new Vector3Int(x, y, 0))) y++;
                if (y >= b.yMax) continue;                 // bos sutun (cukur)
                while (y + 1 < b.yMax && tm.HasTile(new Vector3Int(x, y + 1, 0))) y++;
                tops.Add(y);
            }
            if (tops.Count == 0) return "Haritanin ortasinda zemin bulunamadi.";
            int topCell = tops.GroupBy(t => t).OrderByDescending(g => g.Count()).ThenBy(g => g.Key).First().Key;
            bool uneven = tops.Any(t => t != topCell);

            // zemin ust kenari (dunya): ust hucrenin ust siniri
            float floorY = tm.CellToWorld(new Vector3Int(midCol, topCell + 1, 0)).y;

            // eskisini sil
            foreach (var r in map.GetRootGameObjects())
                if (r.name == ObjName) Object.DestroyImmediate(r);

            var go = new GameObject(ObjName);
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, map);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = Order;

            float k = Width / sprite.bounds.size.x;
            go.transform.localScale = new Vector3(k, k, 1f);
            // pivot ne olursa olsun: resmin alt kenari zemine, ortasi harita ortasina
            float bottomOff = sprite.bounds.min.y * k, centerOff = sprite.bounds.center.x * k;
            go.transform.position = new Vector3(midX - centerOff, floorY - Sink - bottomOff, 0f);

            go.layer = tm.gameObject.layer;            // oyuncu zemin gibi algilasin
            BuildCollider(go, sprite);

            EditorSceneManager.MarkSceneDirty(map);
            string where = "x=" + midX.ToString("0.0") + ", zemin y=" + floorY.ToString("0.0") +
                           ", genislik " + Width + ", boy " + (sprite.bounds.size.y * k).ToString("0.0");
            string warn = uneven ? "\nUyari: bu bolgede zemin duz degil; en yaygin yukseklige oturtuldu, gerekirse elle kaydir." : "";
            if (!wasLoaded) { EditorSceneManager.SaveScene(map); return "Kemik yigini Map1'in ortasina kondu ve kaydedildi (" + where + ")." + warn; }
            return "Kemik yigini Map1'in ortasina kondu (" + where + "). Kalici olmasi icin Ctrl+S ile kaydet." + warn;
        }
        finally
        {
            if (!wasLoaded) EditorSceneManager.CloseScene(map, true);
        }
    }

    // ---------------- Collider ----------------

    private const string ColliderKey = "FarToHell.BonePileCollider.v1";
    private const int Samples = 48;            // ust cizgi kac noktadan olussun
    private const int SmoothRadius = 3;        // komsu nokta ortalamasi: buyudukce daha puruzsuz
    private const float SinkRatio = 0.02f;     // ayaklar kemiklerin icine hafif gomulsun (resim boyunun orani)

    [InitializeOnLoadMethod]
    private static void AutoCollider()
    {
        EditorApplication.delayCall += () =>
        {
            if (EditorPrefs.GetBool(ColliderKey, false)) return;
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            EditorPrefs.SetBool(ColliderKey, true);
            Debug.Log("[Kemik Yigini] " + AddColliders());
        };
    }

    [MenuItem("Tools/FarToHell/Kemik Yiginina Collider Ekle")]
    public static void ColliderMenu() => EditorUtility.DisplayDialog("Kemik Yigini", AddColliders(), "Tamam");

    /// <summary>Sahnedeki "Kemik Yigini" objelerine (elle tasinmis/buyutulmus olsa da) ust cizgiyi izleyen collider kurar.</summary>
    private static string AddColliders()
    {
        var map = EditorSceneManager.GetSceneByPath(MapScenePath);
        bool wasLoaded = map.IsValid() && map.isLoaded;
        if (!wasLoaded) map = EditorSceneManager.OpenScene(MapScenePath, OpenSceneMode.Additive);
        try
        {
            int layer = -1;
            foreach (var r in map.GetRootGameObjects())
            {
                var tc = r.GetComponentInChildren<TilemapCollider2D>(true);
                if (tc != null) { layer = tc.gameObject.layer; break; }
            }
            int n = 0;
            foreach (var r in map.GetRootGameObjects())
            {
                if (r.name != ObjName) continue;
                var sr = r.GetComponent<SpriteRenderer>();
                if (sr == null || sr.sprite == null) continue;
                if (layer >= 0) r.layer = layer;
                if (BuildCollider(r, sr.sprite)) n++;
            }
            if (n == 0) return "Map1'de \"" + ObjName + "\" bulunamadi. Once Tools > FarToHell > Map1'e Kemik Yigini Koy.";
            EditorSceneManager.MarkSceneDirty(map);
            if (!wasLoaded) { EditorSceneManager.SaveScene(map); return "Kemik yiginina collider eklendi ve Map1 kaydedildi."; }
            return "Kemik yiginina collider eklendi. Kalici olmasi icin Ctrl+S ile kaydet.";
        }
        finally
        {
            if (!wasLoaded) EditorSceneManager.CloseScene(map, true);
        }
    }

    /// <summary>Resmin saydam olmayan ust kenarini orneklenip yumusatir; altini kapatan PolygonCollider2D kurar (sprite yerel biriminde, olcekle birlikte buyur).</summary>
    private static bool BuildCollider(GameObject go, Sprite sprite)
    {
        string path = AssetDatabase.GetAssetPath(sprite);
        if (string.IsNullOrEmpty(path) || !System.IO.File.Exists(path)) return false;
        var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        if (!tex.LoadImage(System.IO.File.ReadAllBytes(path))) { Object.DestroyImmediate(tex); return false; }
        int w = tex.width, h = tex.height;
        var px = tex.GetPixels32();
        Object.DestroyImmediate(tex);

        // her bant icin en ust opak piksel (alttan yukseklik, piksel)
        var top = new float[Samples + 1];
        for (int i = 0; i <= Samples; i++)
        {
            int x0 = Mathf.Clamp(Mathf.RoundToInt((i - 0.5f) * w / Samples), 0, w - 1);
            int x1 = Mathf.Clamp(Mathf.RoundToInt((i + 0.5f) * w / Samples), 0, w - 1);
            int best = 0;
            for (int x = x0; x <= x1; x += 2)
                for (int y = h - 1; y > best; y--)
                    if (px[y * w + x].a > 128) { best = y; break; }
            top[i] = best;
        }
        // yumusat (kemik uclari puruz yapmasin)
        var smooth = new float[Samples + 1];
        for (int i = 0; i <= Samples; i++)
        {
            float sum = 0f; int c = 0;
            for (int j = i - SmoothRadius; j <= i + SmoothRadius; j++)
                if (j >= 0 && j <= Samples) { sum += top[j]; c++; }
            smooth[i] = Mathf.Max(0f, sum / c - h * SinkRatio);
        }

        // piksel -> sprite yerel birim (pivota gore)
        float ppu = sprite.pixelsPerUnit;
        Vector2 pivot = sprite.pivot;
        var r = sprite.rect;
        float sx = r.width / w, sy = r.height / h;   // kaynak resim ile sprite rect farkliysa (max size kucultmesi)
        Vector2 P(float x, float y) => new Vector2((x * sx - pivot.x) / ppu, (y * sy - pivot.y) / ppu);

        var pts = new List<Vector2> { P(0, 0) };
        for (int i = 0; i <= Samples; i++) pts.Add(P((float)i * w / Samples, smooth[i]));
        pts.Add(P(w, 0));

        foreach (var old in go.GetComponents<Collider2D>()) Object.DestroyImmediate(old);
        var pc = go.AddComponent<PolygonCollider2D>();
        pc.pathCount = 1;
        pc.SetPath(0, pts.ToArray());
        EditorUtility.SetDirty(go);
        return true;
    }
}
