using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

/// <summary>
/// "boss 1 maps" sahnesine kamp atesi (kontrol noktasi) koyar:
///  1) oyuncunun baslangicinin hemen arkasi
///  2) sahnede boss (Seytan Kiz) varsa: arenanin girisi (boss'a ~28 birim, oyuncunun geldigi tarafta)
/// Zemine oturtulur, oyuncunun boyuna gore olceklenir. Hepsi "KontrolNoktalari" altinda; tekrar calistirinca yeniden koyar.
/// Sahne Unity'de aciksa o (kaydedilmemis hali dahil) kullanilir. Elle: Tools > FarToHell > Boss Haritasina Kamp Atesi Koy
/// </summary>
public static class BossCampfirePlacer
{
    private const string ScenePath = "Assets/Scenes/boss 1 maps.unity";
    private const string PrefabPath = "Assets/Prefabs/Checkpoint.prefab";
    private const string RootName = "KontrolNoktalari";
    private const string Key = "FarToHell.BossCampfire.v1";

    [InitializeOnLoadMethod]
    private static void Auto()
    {
        // boss sahnesi sonradan acilirsa da bir kez calissin
        EditorSceneManager.sceneOpened -= OnOpened;
        EditorSceneManager.sceneOpened += OnOpened;
        EditorApplication.delayCall += () =>
        {
            if (EditorPrefs.GetBool(Key, false)) return;
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            var s = EditorSceneManager.GetSceneByPath(ScenePath);
            if (!(s.IsValid() && s.isLoaded)) return;   // sadece sahne acikken (icerigi kaydedilmemis olabilir)
            string r = Place();
            if (!r.StartsWith("!")) EditorPrefs.SetBool(Key, true);
            Debug.Log("[Kamp Atesi] " + r.TrimStart('!'));
        };
    }

    private static void OnOpened(Scene s, OpenSceneMode mode)
    {
        if (s.path != ScenePath || EditorPrefs.GetBool(Key, false)) return;
        EditorApplication.delayCall += () =>
        {
            if (EditorPrefs.GetBool(Key, false) || EditorApplication.isPlayingOrWillChangePlaymode) return;
            string r = Place();
            if (!r.StartsWith("!")) EditorPrefs.SetBool(Key, true);
            Debug.Log("[Kamp Atesi] " + r.TrimStart('!'));
        };
    }

    [MenuItem("Tools/FarToHell/Boss Haritasina Kamp Atesi Koy")]
    public static void Menu() => EditorUtility.DisplayDialog("Kamp Atesi", Place().TrimStart('!'), "Tamam");

    private static string Place()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (prefab == null) return "!Checkpoint prefab'i bulunamadi.";
        var scene = EditorSceneManager.GetSceneByPath(ScenePath);
        bool wasLoaded = scene.IsValid() && scene.isLoaded;
        if (!wasLoaded) { if (!System.IO.File.Exists(ScenePath)) return "!Sahne bulunamadi: " + ScenePath; scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive); }
        try
        {
            PlayerMovement player = null; Tilemap ground = null; Transform boss = null;
            foreach (var r in scene.GetRootGameObjects())
            {
                if (player == null) player = r.GetComponentInChildren<PlayerMovement>(true);
                if (ground == null) { var tc = r.GetComponentInChildren<TilemapCollider2D>(true); if (tc != null) ground = tc.GetComponent<Tilemap>(); }
                if (boss == null) { var d = r.GetComponentInChildren<DemonEnemy>(true); if (d != null) boss = d.transform; }
            }
            if (player == null) return "!'boss 1 maps' sahnesinde oyuncu yok. Once haritayi ve oyuncuyu kur (sahne acikken menuden tekrar calistir).";
            int mask = ground != null ? 1 << ground.gameObject.layer : ~0;
            float k = Mathf.Abs(player.transform.lossyScale.y);

            foreach (var r in scene.GetRootGameObjects()) if (r.name == RootName) Undo.DestroyObjectImmediate(r);
            var root = new GameObject(RootName);
            SceneManager.MoveGameObjectToScene(root, scene);
            Undo.RegisterCreatedObjectUndo(root, "Kamp atesi");

            Physics2D.SyncTransforms();
            var spots = new List<Vector2>();
            int back = player.FacingDirection >= 0 ? -1 : 1;
            var p0 = Ground(new Vector2(player.transform.position.x + back * 4f * k, player.transform.position.y), mask);
            if (p0.HasValue) spots.Add(p0.Value);
            if (boss != null)
            {
                float dir = Mathf.Sign(player.transform.position.x - boss.position.x); if (dir == 0) dir = -1;
                var p1 = Ground(new Vector2(boss.position.x + dir * 28f, boss.position.y), mask);
                if (p1.HasValue && (spots.Count == 0 || Mathf.Abs(p1.Value.x - spots[0].x) > 15f)) spots.Add(p1.Value);
            }
            if (spots.Count == 0) { Undo.DestroyObjectImmediate(root); return "!Zemin bulunamadi; kamp atesi konamadi (zemin tilemap'inde collider olmali)."; }

            int n = 0;
            foreach (var s in spots)
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                go.transform.SetParent(root.transform, true);
                go.name = "KontrolNoktasi_Boss_" + (++n) + (n == 1 ? "_Baslangic" : "_Arena");
                go.transform.position = new Vector3(s.x, s.y, 0f);
                go.transform.localScale = new Vector3(k, k, 1f);
            }
            EditorSceneManager.MarkSceneDirty(scene);
            if (!wasLoaded) { EditorSceneManager.SaveScene(scene); return n + " kamp atesi 'boss 1 maps' sahnesine kondu ve kaydedildi."; }
            return n + " kamp atesi 'boss 1 maps' sahnesine kondu" + (boss == null ? " (sahnede boss bulunamadi, sadece baslangica)" : "") + ". Ctrl+S ile kaydet.";
        }
        finally { if (!wasLoaded) EditorSceneManager.CloseScene(scene, true); }
    }

    /// <summary>Verilen x'te, verilen yuksekligin ustunden asagi bakip zemini bulur.</summary>
    private static Vector2? Ground(Vector2 around, int mask)
    {
        float y0 = around.y + 3f;
        for (int i = 0; i < 30 && Physics2D.OverlapPoint(new Vector2(around.x, y0), mask) != null; i++) y0 += 1f;
        var hit = Physics2D.Raycast(new Vector2(around.x, y0), Vector2.down, 60f, mask);
        if (hit.collider == null) return null;
        return hit.point;
    }
}
