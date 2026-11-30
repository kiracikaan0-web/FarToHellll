using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Map1'e eklenen arka duvar katmanini ("Arka Duvar (otomatik)") kaldirir.
/// Derlemeden sonra bir kez kendiliginden calisir. Elle: Tools > FarToHell > Arka Duvari Kaldir
/// </summary>
public static class RemoveBackWall
{
    private const string MapScenePath = "Assets/Scenes/Map1.unity";
    private const string LayerName = "Arka Duvar (otomatik)";
    private const string Key = "FarToHell.RemoveBackWall.v1";

    [InitializeOnLoadMethod]
    private static void Auto()
    {
        EditorApplication.delayCall += () =>
        {
            if (EditorPrefs.GetBool(Key, false)) return;
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            EditorPrefs.SetBool(Key, true);
            Debug.Log("[Arka Duvar] " + Remove());
        };
    }

    [MenuItem("Tools/FarToHell/Arka Duvari Kaldir")]
    public static void Menu() => EditorUtility.DisplayDialog("Arka Duvar", Remove(), "Tamam");

    private static string Remove()
    {
        var map = EditorSceneManager.GetSceneByPath(MapScenePath);
        bool wasLoaded = map.IsValid() && map.isLoaded;
        if (!wasLoaded) map = EditorSceneManager.OpenScene(MapScenePath, OpenSceneMode.Additive);
        try
        {
            int n = 0;
            foreach (var r in map.GetRootGameObjects())
                foreach (var t in r.GetComponentsInChildren<Transform>(true))
                    if (t != null && t.name == LayerName) { Undo.DestroyObjectImmediate(t.gameObject); n++; break; }
            if (n == 0) return "Arka duvar katmani bulunamadi (zaten yok).";
            EditorSceneManager.MarkSceneDirty(map);
            if (!wasLoaded) { EditorSceneManager.SaveScene(map); return "Arka duvar kaldirildi ve Map1 kaydedildi."; }
            return "Arka duvar kaldirildi. Kalici olmasi icin Ctrl+S ile kaydet.";
        }
        finally
        {
            if (!wasLoaded) EditorSceneManager.CloseScene(map, true);
        }
    }
}
