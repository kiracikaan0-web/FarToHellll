using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Map1'deki arka plani (CameraFillBackground) "haritaya oturt" moduna alir: resim zemin tilemap'inin kenarlarina tam oturur.
/// Derlemeden sonra bir kez kendiliginden calisir. Elle: Tools > FarToHell > Arka Plani Haritaya Oturt
/// Geri almak icin arka plan objesinde Fit To Tilemap kutusunu kapat.
/// </summary>
public static class FitBackgroundToMap
{
    private const string MapScenePath = "Assets/Scenes/Map1.unity";
    private const string Key = "FarToHell.FitBackgroundToMap.v1";

    [InitializeOnLoadMethod]
    private static void Auto()
    {
        EditorApplication.delayCall += () =>
        {
            if (EditorPrefs.GetBool(Key, false)) return;
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            EditorPrefs.SetBool(Key, true);
            Debug.Log("[Arka Plan] " + Apply());
        };
    }

    [MenuItem("Tools/FarToHell/Arka Plani Haritaya Oturt")]
    public static void Menu() => EditorUtility.DisplayDialog("Arka Plan", Apply(), "Tamam");

    private static string Apply()
    {
        var map = EditorSceneManager.GetSceneByPath(MapScenePath);
        bool wasLoaded = map.IsValid() && map.isLoaded;
        if (!wasLoaded) map = EditorSceneManager.OpenScene(MapScenePath, OpenSceneMode.Additive);
        try
        {
            int n = 0;
            foreach (var r in map.GetRootGameObjects())
                foreach (var bg in r.GetComponentsInChildren<CameraFillBackground>(true))
                {
                    var so = new SerializedObject(bg);
                    so.FindProperty("fitToTilemap").boolValue = true;
                    so.FindProperty("keepAspect").boolValue = false;
                    so.ApplyModifiedProperties();
                    EditorUtility.SetDirty(bg);
                    n++;
                }
            if (n == 0) return "Map1'de arka plan (CameraFillBackground) bulunamadi.";
            EditorSceneManager.MarkSceneDirty(map);
            if (!wasLoaded) { EditorSceneManager.SaveScene(map); return "Arka plan haritanin kenarlarina oturtuldu ve Map1 kaydedildi."; }
            return "Arka plan haritanin kenarlarina oturtuldu. Kalici olmasi icin Ctrl+S ile kaydet.";
        }
        finally
        {
            if (!wasLoaded) EditorSceneManager.CloseScene(map, true);
        }
    }
}
