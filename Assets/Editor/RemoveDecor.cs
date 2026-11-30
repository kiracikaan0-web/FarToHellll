using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Otomatik yerlestirilen susleri ("Dekor (otomatik)" objesi) acik sahnelerden kaldirir.
/// Derlemeden sonra bir kez kendiliginden calisir. Elle: Tools > FarToHell > Otomatik Dekoru Kaldir
/// </summary>
public static class RemoveDecor
{
    private const string RootName = "Dekor (otomatik)";
    private const string Key = "FarToHell.RemoveDecor.v1";

    [InitializeOnLoadMethod]
    private static void Auto()
    {
        EditorApplication.delayCall += () =>
        {
            if (EditorPrefs.GetBool(Key, false)) return;
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            EditorPrefs.SetBool(Key, true);
            Debug.Log("[Dekor] " + Remove());
        };
    }

    [MenuItem("Tools/FarToHell/Otomatik Dekoru Kaldir")]
    public static void Menu() => EditorUtility.DisplayDialog("Dekor", Remove(), "Tamam");

    private static string Remove()
    {
        int n = 0;
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            var s = SceneManager.GetSceneAt(i);
            if (!s.isLoaded) continue;
            foreach (var r in s.GetRootGameObjects())
                if (r.name == RootName) { Undo.DestroyObjectImmediate(r); n++; EditorSceneManager.MarkSceneDirty(s); }
        }
        return n > 0 ? "Otomatik dekor kaldirildi. Ctrl+S ile kaydet." : "Kaldirilacak otomatik dekor bulunamadi (sahneye kaydedilmemisti).";
    }
}
