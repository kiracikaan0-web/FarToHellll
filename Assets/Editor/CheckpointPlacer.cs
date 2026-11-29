using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>
/// Map1'e kontrol noktalari (ates sunagi) yerlestirir.
/// Tools > FarToHell > Map1: Kontrol Noktalarini Yerlestir
///  - 1. nokta: karakterin baslangicinin hemen arkasi (Seytan Kiz'a da buradan donulur)
///  - Digerleri: haritaya olabildigince yayilmis, duz ve genis zeminler; dusmanlarin dibine konmaz
///  - Karakterin boyuna gore buyutulur (Map1'de 1.5)
///  - Hepsi "KontrolNoktalari" objesinin altinda; tekrar calistirirsan bastan dagitir (Ctrl+Z ile geri alinir)
/// Yerini begenmezsen Hierarchy'den secip surukle. Ayak noktasi zemine degmeli.
/// </summary>
public static class CheckpointPlacer
{
    private const string MapScene = "Assets/Scenes/Map1.unity";
    private const string PrefabPath = "Assets/Prefabs/Checkpoint.prefab";
    private const string RootName = "KontrolNoktalari";

    private const int Count = 4;
    private const float MinSpacing = 40f;      // iki kontrol noktasi arasi en az
    private const float AvoidSkeleton = 10f;
    private const float AvoidDemon = 25f;
    private const float Height = 4.5f;         // olcek 1 iken ustte bos kalmasi gereken yukseklik
    private const float MinWidth = 5f;         // olcek 1 iken gereken duz zemin

    private struct Platform
    {
        public float left, right, y;
        public float Width => right - left;
        public Vector2 Center => new Vector2((left + right) * 0.5f, y);
    }

    [MenuItem("Tools/FarToHell/Map1: Kontrol Noktalarini Yerlestir")]
    public static void Run()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (prefab == null) { Fail(PrefabPath + " bulunamadi. Once Tools > FarToHell > Kontrol Noktasi Ekle'yi bir kez calistir."); return; }

        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if (scene.path != MapScene)
        {
            if (!File.Exists(MapScene)) { Fail(MapScene + " bulunamadi."); return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            scene = EditorSceneManager.OpenScene(MapScene, OpenSceneMode.Single);
        }

        var player = Object.FindAnyObjectByType<PlayerMovement>();
        if (player == null) { Fail("Map1'de karakter bulunamadi."); return; }
        float k = Mathf.Abs(player.transform.lossyScale.y);
        var solid = Object.FindObjectsByType<Tilemap>(FindObjectsInactive.Exclude)
            .Where(t => t.GetComponent<TilemapCollider2D>() != null).ToArray();
        if (solid.Length == 0) { Fail("Map1'de collision'li tilemap yok."); return; }

        var platforms = FindPlatforms(solid, Height * k, MinWidth * k);
        if (platforms.Count == 0) { Fail("Kontrol noktasi koyacak duz zemin bulunamadi."); return; }

        var skeletons = Object.FindObjectsByType<SkeletonEnemy>(FindObjectsInactive.Exclude).Select(s => (Vector2)s.transform.position).ToList();
        var demons = Object.FindObjectsByType<DemonEnemy>(FindObjectsInactive.Exclude).Select(d => (Vector2)d.transform.position).ToList();
        bool Allowed(Vector2 p) => skeletons.All(s => Vector2.Distance(s, p) >= AvoidSkeleton) && demons.All(d => Vector2.Distance(d, p) >= AvoidDemon);

        var spots = new List<Vector2>();

        // 1) baslangic: karakterin oldugu zeminde, arkasinda (baktigi yonun tersine) birkac birim
        Vector2 pp = player.transform.position;
        var startPlat = platforms.OrderBy(p => Mathf.Abs(p.y - pp.y) * 2f + DistanceX(p, pp.x)).First();
        float behind = -player.FacingDirection;
        if (Mathf.Abs(behind) < 0.5f) behind = -1f;
        float sx = Mathf.Clamp(pp.x + behind * 5f * k, startPlat.left + 1f * k, startPlat.right - 1f * k);
        spots.Add(new Vector2(sx, startPlat.y));

        // 2) digerleri: secilenlere en uzak olan zemini sec (haritaya yayilsin)
        while (spots.Count < Count)
        {
            Platform best = default; float bestD = -1f; bool found = false;
            foreach (var p in platforms)
            {
                var c = p.Center;
                if (!Allowed(c)) continue;
                float d = spots.Min(s => Vector2.Distance(s, c));
                if (d < MinSpacing) continue;
                float score = d + p.Width * 0.5f;   // genis zemin biraz avantajli
                if (score > bestD) { bestD = score; best = p; found = true; }
            }
            if (!found) break;
            spots.Add(best.Center);
        }

        Undo.SetCurrentGroupName("Kontrol Noktalarini Yerlestir");
        int group = Undo.GetCurrentGroup();
        var old = GameObject.Find(RootName);
        if (old != null) Undo.DestroyObjectImmediate(old);
        var root = new GameObject(RootName);
        Undo.RegisterCreatedObjectUndo(root, RootName);

        for (int i = 0; i < spots.Count; i++)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            Undo.RegisterCreatedObjectUndo(go, "Kontrol Noktasi");
            go.name = i == 0 ? "KontrolNoktasi_1_Baslangic" : "KontrolNoktasi_" + (i + 1);
            go.transform.SetParent(root.transform, false);
            go.transform.position = new Vector3(spots[i].x, spots[i].y, 0f);
            go.transform.localScale = new Vector3(k, k, 1f);
            var cp = go.GetComponent<Checkpoint>();
            if (cp != null)
            {
                var so = new SerializedObject(cp);
                var r = so.FindProperty("interactRadius");
                if (r != null) r.floatValue = r.floatValue * k;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        Undo.CollapseUndoOperations(group);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Selection.activeGameObject = root;

        EditorUtility.DisplayDialog("Kontrol Noktalari",
            spots.Count + " kontrol noktasi Map1'e yerlestirildi ve sahne kaydedildi.\n" +
            "Hierarchy > " + RootName + " altinda; yerlerini surukleyerek degistirebilirsin.\n\n" +
            "Yaninda E: ilk seferde atesi yakar, sonra dinlenir (can + sise dolar).\n" +
            "Olunce en son yaktigin atesin yaninda dogarsin.", "Tamam");
    }

    private static float DistanceX(Platform p, float x) => x < p.left ? p.left - x : (x > p.right ? x - p.right : 0f);

    /// <summary>Ustunde 'height' kadar bos alan olan, en az 'minWidth' genisligindeki duz zeminler (ust yuzey).</summary>
    private static List<Platform> FindPlatforms(Tilemap[] maps, float height, float minWidth)
    {
        var result = new List<Platform>();
        foreach (var tm in maps)
        {
            var b = tm.cellBounds;
            var cell = tm.layoutGrid.cellSize;
            int clear = Mathf.CeilToInt(height / Mathf.Max(0.01f, cell.y));
            for (int y = b.yMin; y < b.yMax; y++)
            {
                int start = int.MinValue;
                for (int x = b.xMin; x <= b.xMax; x++)
                {
                    bool ok = x < b.xMax && IsSurface(maps, tm, new Vector3Int(x, y, 0), clear);
                    if (ok && start == int.MinValue) start = x;
                    if (!ok && start != int.MinValue)
                    {
                        Vector3 l = tm.GetCellCenterWorld(new Vector3Int(start, y, 0));
                        Vector3 r = tm.GetCellCenterWorld(new Vector3Int(x - 1, y, 0));
                        var p = new Platform { left = l.x, right = r.x, y = l.y + cell.y * 0.5f };
                        if (p.Width >= minWidth) result.Add(p);
                        start = int.MinValue;
                    }
                }
            }
        }
        return result;
    }

    private static bool IsSurface(Tilemap[] maps, Tilemap tm, Vector3Int c, int clear)
    {
        if (!tm.HasTile(c)) return false;
        for (int i = 1; i <= clear; i++)
        {
            var w = tm.GetCellCenterWorld(c + new Vector3Int(0, i, 0));
            foreach (var m in maps) if (m.HasTile(m.WorldToCell(w))) return false;
        }
        return HasCeiling(maps, tm, c, clear);   // haritanin catisinin ustu sayilmasin
    }

    /// <summary>Hucrenin ustunde (bos alanin da ustunde) bir yerde tavan var mi: yoksa burasi haritanin dis cati/disi.</summary>
    private static bool HasCeiling(Tilemap[] maps, Tilemap tm, Vector3Int c, int clear)
    {
        int top = tm.cellBounds.yMax;
        for (int y = c.y + clear + 1; y < top; y++)
        {
            var w = tm.GetCellCenterWorld(new Vector3Int(c.x, y, 0));
            foreach (var m in maps) if (m.HasTile(m.WorldToCell(w))) return true;
        }
        return false;
    }


    private static void Fail(string msg) => EditorUtility.DisplayDialog("Kontrol Noktalari", msg, "Tamam");
}
