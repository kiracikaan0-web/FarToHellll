using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>
/// Manivelayi Map1'e koyar: prefab yoksa (ManivelaSetup ile) kurar, oyuncunun baslangic yerinin 3 birim sagina, zeminin ustune yerlestirir.
/// Map1'de zaten manivela varsa yenisini eklemez. Oyunda yanina gelip E'ye bas.
/// Bir sey yaptirmak icin (or. kirik tahtayi dusurmek): manivelayi sec > Inspector > On Opened > + ile bagla.
/// Derlemeden sonra bir kez kendiliginden calisir. Elle: Tools > FarToHell > Map1'e Manivela Koy
/// </summary>
public static class ManivelaPlacer
{
    private const string MapScenePath = "Assets/Scenes/Map1.unity";
    private const string PrefabPath = "Assets/Prefabs/Manivela.prefab";
    private const string Key = "FarToHell.ManivelaPlacer.v1";
    private const float RightOfPlayer = 3f;

    [InitializeOnLoadMethod]
    private static void Auto()
    {
        EditorApplication.delayCall += () =>
        {
            if (EditorPrefs.GetBool(Key, false)) return;
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            EditorPrefs.SetBool(Key, true);
            Debug.Log("[Manivela] " + Place());
        };
    }

    [MenuItem("Tools/FarToHell/Map1'e Manivela Koy")]
    public static void Menu() => EditorUtility.DisplayDialog("Manivela", Place(), "Tamam");

    private static string Place()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (prefab == null || prefab.GetComponentInChildren<Animator>() == null)
        {
            // ManivelaSetup'in kendi kurulumunu kullan (animasyon + Animator + prefab)
            var build = typeof(ManivelaSetup).GetMethod("BuildAll",
                System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
            prefab = build != null ? build.Invoke(null, null) as GameObject : null;
        }
        if (prefab == null) return "Manivela prefabi kurulamadi (Console'a bak).";

        var map = EditorSceneManager.GetSceneByPath(MapScenePath);
        bool wasLoaded = map.IsValid() && map.isLoaded;
        if (!wasLoaded) map = EditorSceneManager.OpenScene(MapScenePath, OpenSceneMode.Additive);
        try
        {
            Tilemap tm = null;
            PlayerMovement player = null;
            foreach (var r in map.GetRootGameObjects())
            {
                if (r.GetComponentInChildren<Manivela>(true) != null) return "Map1'de zaten bir manivela var, yenisi eklenmedi.";
                if (tm == null) { var tc = r.GetComponentInChildren<TilemapCollider2D>(true); if (tc != null) tm = tc.GetComponent<Tilemap>(); }
                if (player == null) player = r.GetComponentInChildren<PlayerMovement>(true);
            }
            if (tm == null) return "Map1'de zemin tilemap'i bulunamadi.";

            // yer: oyuncunun 3 birim sagi; oyuncu yoksa haritanin ortasi
            tm.CompressBounds();
            var b = tm.cellBounds;
            Vector3 start = player != null
                ? player.transform.position + new Vector3(RightOfPlayer, 0f, 0f)
                : (tm.CellToWorld(b.min) + tm.CellToWorld(b.max)) * 0.5f;

            // o sutunda, oyuncunun altindaki ilk zemin yuzeyi (oyuncu yoksa en alttaki zemin)
            var c = tm.WorldToCell(start);
            int y = player != null ? Mathf.Min(c.y, b.yMax - 1) : b.yMin;
            if (player != null)
            {
                while (y >= b.yMin && !tm.HasTile(new Vector3Int(c.x, y, 0))) y--;           // asagi in: ilk dolu karo
                if (y < b.yMin) return "Oyuncunun sagindaki sutunda zemin bulunamadi.";
            }
            else
            {
                while (y < b.yMax && !tm.HasTile(new Vector3Int(c.x, y, 0))) y++;
                if (y >= b.yMax) return "Haritanin ortasinda zemin bulunamadi.";
            }
            while (y + 1 < b.yMax && tm.HasTile(new Vector3Int(c.x, y + 1, 0))) y++;          // blogun ust yuzeyi
            float floorY = tm.CellToWorld(new Vector3Int(c.x, y + 1, 0)).y;

            var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, map);
            inst.transform.position = new Vector3(start.x, floorY, 0f);

            EditorSceneManager.MarkSceneDirty(map);
            string where = "x=" + start.x.ToString("0.0") + ", zemin y=" + floorY.ToString("0.0");
            if (!wasLoaded) { EditorSceneManager.SaveScene(map); return "Manivela Map1'e kondu ve kaydedildi (" + where + "). Oyunda yanina gelip E'ye bas."; }
            Selection.activeGameObject = inst;
            return "Manivela Map1'e kondu (" + where + "). Kalici olmasi icin Ctrl+S ile kaydet. Oyunda yanina gelip E'ye bas.";
        }
        finally
        {
            if (!wasLoaded) EditorSceneManager.CloseScene(map, true);
        }
    }
}
