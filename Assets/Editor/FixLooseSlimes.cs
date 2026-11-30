using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Sahneye resim olarak (kodsuz) birakilan Lav Slime'lari gercek dusmana cevirir: slime karelerini kullanan ama
/// LavaSlimeEnemy'si olmayan her objenin yerine (ayni konuma) LavaSlime prefab'i konur, eski obje silinir.
/// (Resim surukleyince Unity sadece goruntu + animasyon olusturur; yercekimi, collider, hareket ve hasar olmaz.)
/// Derlemeden sonra acik sahnelerde bir kez kendiliginden calisir. Elle: Tools > FarToHell > Kodsuz Slime'lari Dusmana Cevir
/// Not: Yeni slime eklerken Project'ten Assets/Prefabs/Enemies/LavaSlime.prefab'i sahneye surukle.
/// </summary>
public static class FixLooseSlimes
{
    private const string PrefabPath = "Assets/Prefabs/Enemies/LavaSlime.prefab";
    private const string Key = "FarToHell.FixLooseSlimes.v1";

    [InitializeOnLoadMethod]
    private static void Auto()
    {
        EditorApplication.delayCall += () =>
        {
            if (EditorPrefs.GetBool(Key, false)) return;
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            EditorPrefs.SetBool(Key, true);
            Debug.Log("[Lav Slime] " + Fix());
        };
    }

    [MenuItem("Tools/FarToHell/Kodsuz Slime'lari Dusmana Cevir")]
    public static void Menu() => EditorUtility.DisplayDialog("Lav Slime", Fix(), "Tamam");

    private static bool IsSlimeSprite(Sprite s)
    {
        if (s == null) return false;
        string p = AssetDatabase.GetAssetPath(s);
        return p.Contains("LavaSlime") || p.Contains("LavSlime");
    }

    private static string Fix()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (prefab == null) return "Prefab bulunamadi: " + PrefabPath;
        int n = 0; var scenes = new List<string>();
        for (int si = 0; si < SceneManager.sceneCount; si++)
        {
            var scene = SceneManager.GetSceneAt(si);
            if (!scene.isLoaded) continue;
            var toFix = new List<GameObject>();
            foreach (var root in scene.GetRootGameObjects())
                foreach (var sr in root.GetComponentsInChildren<SpriteRenderer>(true))
                {
                    if (!IsSlimeSprite(sr.sprite)) continue;
                    if (sr.GetComponentInParent<LavaSlimeEnemy>(true) != null) continue;
                    var go = sr.gameObject;
                    while (go.transform.parent != null && go.transform.parent.GetComponents<Component>().Length <= 1) go = go.transform.parent.gameObject;
                    if (!toFix.Contains(go)) toFix.Add(go);
                }
            foreach (var go in toFix)
            {
                var pos = go.transform.position;
                var parent = go.transform.parent;
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                if (parent != null) inst.transform.SetParent(parent, true);
                inst.transform.position = new Vector3(pos.x, pos.y, 0f);
                inst.name = "LavSlime_" + go.name;
                Undo.RegisterCreatedObjectUndo(inst, "Slime'i dusmana cevir");
                Undo.DestroyObjectImmediate(go);
                n++;
            }
            if (toFix.Count > 0) { EditorSceneManager.MarkSceneDirty(scene); scenes.Add(scene.name); }
        }
        return n == 0
            ? "Kodsuz slime bulunamadi (yeni slime icin LavaSlime prefab'ini surukle)."
            : n + " kodsuz slime dusmana cevrildi (" + string.Join(", ", scenes) + "). Ctrl+S ile kaydet.";
    }
}
