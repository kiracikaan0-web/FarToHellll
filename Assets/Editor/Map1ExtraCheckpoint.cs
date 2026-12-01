using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

/// <summary>
/// Map1'e boss'tan (Seytan Kiz) once bir kontrol noktasi (kamp atesi) ekler. Mevcut kontrol noktalarina dokunmaz.
/// Yer: boss'un oyuncunun geldigi tarafinda, ~45 birim uzakta (kirbac menzilinin disinda); iskeletlerin dibine konmaz,
/// zemine oturtulur ve diger kontrol noktalariyla ayni olcekte olur. "KontrolNoktalari" altina "KontrolNoktasi_Boss" olarak eklenir.
/// Derlemeden sonra bir kez kendiliginden calisir. Elle: Tools > FarToHell > Map1: Boss Oncesi Kontrol Noktasi Ekle
/// </summary>
public static class Map1ExtraCheckpoint
{
    private const string ScenePath = "Assets/Scenes/Map1.unity";
    private const string PrefabPath = "Assets/Prefabs/Checkpoint.prefab";
    private const string Name = "KontrolNoktasi_Boss";
    private const string Key = "FarToHell.Map1ExtraCheckpoint.v3";
    private static int tries;
    private static double nextTry;

    [InitializeOnLoadMethod]
    private static void Auto()
    {
        if (EditorPrefs.GetBool(Key, false)) return;
        tries = 0; nextTry = EditorApplication.timeSinceStartup + 2.0;
        EditorApplication.update -= Tick;
        EditorApplication.update += Tick;
    }

    // Unity varliklari ice aktarirken prefab bir an bulunamayabilir: basarili olana kadar birkac kez dene
    private static void Tick()
    {
        if (EditorApplication.timeSinceStartup < nextTry) return;
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) { nextTry = EditorApplication.timeSinceStartup + 2.0; return; }
        tries++;
        AssetDatabase.Refresh();
        string r = Add();
        bool ok = r.StartsWith("Boss oncesine") || r.Contains("zaten");
        if (ok || tries >= 6)
        {
            EditorApplication.update -= Tick;
            if (ok) EditorPrefs.SetBool(Key, true);
            Debug.Log("[Kontrol Noktasi] " + r + (ok ? "" : " (menuden elle dene: Tools > FarToHell > Map1: Boss Oncesi Kontrol Noktasi Ekle)"));
        }
        else nextTry = EditorApplication.timeSinceStartup + 3.0;
    }

    [MenuItem("Tools/FarToHell/Map1: Boss Oncesi Kontrol Noktasi Ekle")]
    public static void Menu() => EditorUtility.DisplayDialog("Kontrol Noktasi", Add(), "Tamam");

    private static string Add()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (prefab == null)
        {
            // Unity'nin onbellekteki kopyasi bozulmus olabilir ("File is either empty or corrupted"): zorla yeniden ice aktar
            AssetDatabase.ImportAsset(PrefabPath, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
            prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        }
        if (prefab == null) return "Checkpoint prefab'i yuklenemedi (Project'te Assets/Prefabs/Checkpoint.prefab > sag tik > Reimport).";
        var scene = EditorSceneManager.GetSceneByPath(ScenePath);
        bool wasLoaded = scene.IsValid() && scene.isLoaded;
        if (!wasLoaded) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
        try
        {
            Transform root = null, boss = null; PlayerMovement player = null; Tilemap ground = null; Checkpoint sample = null;
            var skeletons = new System.Collections.Generic.List<Vector3>();
            foreach (var r in scene.GetRootGameObjects())
            {
                if (r.name == "KontrolNoktalari") root = r.transform;
                foreach (var t in r.GetComponentsInChildren<Transform>(true)) if (t.name == Name) return "Map1'de zaten boss oncesi kontrol noktasi var.";
                if (boss == null) { var d = r.GetComponentInChildren<DemonEnemy>(true); if (d != null) boss = d.transform; }
                if (player == null) player = r.GetComponentInChildren<PlayerMovement>(true);
                if (ground == null) { var tc = r.GetComponentInChildren<TilemapCollider2D>(true); if (tc != null) ground = tc.GetComponent<Tilemap>(); }
                if (sample == null) sample = r.GetComponentInChildren<Checkpoint>(true);
                foreach (var s in r.GetComponentsInChildren<SkeletonEnemy>(true)) skeletons.Add(s.transform.position);
            }
            if (boss == null) return "Map1'de boss (Seytan Kiz) bulunamadi.";
            int mask = ground != null ? 1 << ground.gameObject.layer : ~0;
            float dir = player != null ? Mathf.Sign(player.transform.position.x - boss.position.x) : -1f; if (dir == 0) dir = -1f;

            Physics2D.SyncTransforms();
            Vector2? spot = null;
            for (float d = 45f; d <= 75f && spot == null; d += 3f)
            {
                float x = boss.position.x + dir * d;
                bool nearSkel = false; foreach (var s in skeletons) if (Mathf.Abs(s.x - x) < 9f && Mathf.Abs(s.y - boss.position.y) < 8f) nearSkel = true;
                if (nearSkel) continue;
                float y0 = boss.position.y + 3f;
                for (int i = 0; i < 30 && Physics2D.OverlapPoint(new Vector2(x, y0), mask) != null; i++) y0 += 1f;
                var hit = Physics2D.Raycast(new Vector2(x, y0), Vector2.down, 30f, mask);
                if (hit.collider == null || hit.normal.y < 0.9f) continue;
                if (Mathf.Abs(hit.point.y - boss.position.y) > 10f) continue;   // boss ile ayni katta
                spot = hit.point;
            }
            if (spot == null) return "Boss'un yakininda uygun duz zemin bulunamadi; prefab'i elle surukleyebilirsin.";

            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            if (root != null) go.transform.SetParent(root, true);
            go.name = Name;
            go.transform.position = new Vector3(spot.Value.x, spot.Value.y, 0f);
            if (sample != null) go.transform.localScale = sample.transform.lossyScale;   // digerleriyle ayni boy
            Undo.RegisterCreatedObjectUndo(go, "Kontrol noktasi ekle");
            EditorSceneManager.MarkSceneDirty(scene);
            string where = "x=" + spot.Value.x.ToString("0.0") + ", y=" + spot.Value.y.ToString("0.0") + " (boss'a " + Mathf.Abs(spot.Value.x - boss.position.x).ToString("0") + " birim)";
            if (!wasLoaded) { EditorSceneManager.SaveScene(scene); return "Boss oncesine kontrol noktasi eklendi: " + where + ". Map1 kaydedildi."; }
            return "Boss oncesine kontrol noktasi eklendi: " + where + ". Ctrl+S ile kaydet.";
        }
        finally { if (!wasLoaded) EditorSceneManager.CloseScene(scene, true); }
    }
}
