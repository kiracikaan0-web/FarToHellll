using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Test sahnesindeki (TestSistemler) NPC'leri (Satici, YetenekUstasi) Map1 sahnesine kopyalar.
/// Oyuncunun baslangic noktasinin onune, zemine oturacak sekilde yerlestirir (sonra istedigin yere surukleyebilirsin).
/// Map1'de ayni isimde NPC varsa onu tekrar eklemez.
/// Derlemeden sonra bir kez kendiliginden calisir. Elle: Tools > FarToHell > Test NPC'lerini Map1'e Kopyala
/// </summary>
public static class CopyNpcsToMap1
{
    private const string TestScenePath = "Assets/Scenes/TestSistemler.unity";
    private const string MapScenePath = "Assets/Scenes/Map1.unity";
    private static readonly string[] NpcNames = { "Satici", "YetenekUstasi" };
    // oyuncunun baslangicindan ileri dogru uzaklik (dunya birimi): satici, yetenek ustasi
    private static readonly float[] Offsets = { 7f, 13f };
    private const string Key = "FarToHell.CopyNpcsToMap1.v1";

    [InitializeOnLoadMethod]
    private static void Auto()
    {
        EditorApplication.delayCall += () =>
        {
            if (EditorPrefs.GetBool(Key, false)) return;
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            EditorPrefs.SetBool(Key, true);   // ne olursa olsun iki kez kopyalama
            Debug.Log("[NPC] " + Copy() );
        };
    }

    [MenuItem("Tools/FarToHell/Test NPC'lerini Map1'e Kopyala")]
    public static void Menu()
    {
        EditorUtility.DisplayDialog("NPC", Copy(), "Tamam");
    }

    private static string Copy()
    {
        if (!System.IO.File.Exists(TestScenePath) || !System.IO.File.Exists(MapScenePath))
            return "Sahne bulunamadi: " + TestScenePath + " / " + MapScenePath;

        var map = EditorSceneManager.GetSceneByPath(MapScenePath);
        bool mapWasLoaded = map.IsValid() && map.isLoaded;
        if (!mapWasLoaded) map = EditorSceneManager.OpenScene(MapScenePath, OpenSceneMode.Additive);
        var test = EditorSceneManager.GetSceneByPath(TestScenePath);
        bool testWasLoaded = test.IsValid() && test.isLoaded;
        if (!testWasLoaded) test = EditorSceneManager.OpenScene(TestScenePath, OpenSceneMode.Additive);

        string result;
        try
        {
            // Map1'de oyuncunun yeri ve baktigi yon
            Vector3 start = Vector3.zero; int dir = 1;
            var pm = FindIn<PlayerMovement>(map);
            if (pm != null) { start = pm.transform.position; dir = pm.transform.localScale.x < 0f ? -1 : 1; }

            int added = 0, skipped = 0;
            for (int i = 0; i < NpcNames.Length; i++)
            {
                if (FindByName(map, NpcNames[i]) != null) { skipped++; continue; }
                var src = FindByName(test, NpcNames[i]);
                if (src == null) continue;
                var copy = Object.Instantiate(src);
                copy.name = src.name;
                SceneManager.MoveGameObjectToScene(copy, map);
                float x = start.x + dir * Offsets[i];
                copy.transform.position = new Vector3(x, GroundY(x, start.y), src.transform.position.z);
                Undo.RegisterCreatedObjectUndo(copy, "NPC'leri Map1'e kopyala");
                added++;
            }
            if (added > 0) EditorSceneManager.MarkSceneDirty(map);
            if (!mapWasLoaded && added > 0) EditorSceneManager.SaveScene(map);
            result = added + " NPC Map1'e eklendi" + (skipped > 0 ? " (" + skipped + " tanesi zaten vardi)" : "") +
                     (mapWasLoaded && added > 0 ? ". Map1 acik: kalici olmasi icin Ctrl+S ile kaydet." : ".");
        }
        finally
        {
            if (!testWasLoaded) EditorSceneManager.CloseScene(test, true);
            if (!mapWasLoaded) EditorSceneManager.CloseScene(map, true);
        }
        return result;
    }

    /// <summary>x noktasinda, baslangic yuksekliginin ustunden asagi bakip zemini bulur (bulamazsa baslangic yuksekligi).</summary>
    private static float GroundY(float x, float startY)
    {
        Physics2D.SyncTransforms();
        foreach (var hit in Physics2D.RaycastAll(new Vector2(x, startY + 6f), Vector2.down, 40f))
        {
            if (hit.collider == null || hit.collider.isTrigger) continue;
            if (hit.collider.GetComponentInParent<PlayerMovement>() != null) continue;
            if (hit.collider.GetComponentInParent<NpcBase>() != null) continue;
            if (hit.collider.GetComponentInParent<Rigidbody2D>() != null && hit.collider.GetComponentInParent<Rigidbody2D>().bodyType == RigidbodyType2D.Dynamic) continue;   // dusmanlar
            return hit.point.y;
        }
        return startY;
    }

    private static T FindIn<T>(Scene s) where T : Component
    {
        foreach (var root in s.GetRootGameObjects())
        {
            var c = root.GetComponentInChildren<T>(true);
            if (c != null) return c;
        }
        return null;
    }

    private static GameObject FindByName(Scene s, string name)
    {
        foreach (var root in s.GetRootGameObjects())
            if (root.name == name) return root;
        return null;
    }
}
