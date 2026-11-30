using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Sahneye sprite olarak (kodsuz) birakilan ucan kafatasi / yarasa resimlerini gercek dusmana cevirir:
/// FlyingSkull karelerini ya da UcanYaratik resmini kullanan ama FlyingSkullEnemy'si olmayan her objenin yerine
/// FlyingSkull prefab'i konur (ayni konumda), eski obje silinir.
/// Derlemeden sonra acik sahnelerde bir kez kendiliginden calisir. Elle: Tools > FarToHell > Kodsuz Yarasalari Dusmana Cevir
/// Not: Yeni yarasa eklerken Project'ten Assets/Prefabs/Enemies/FlyingSkull.prefab'i sahneye surukle.
/// </summary>
public static class FixLooseFlyingSkulls
{
    private const string PrefabPath = "Assets/Prefabs/Enemies/FlyingSkull.prefab";
    private const string Key = "FarToHell.FixLooseFlyingSkulls.v1";

    [InitializeOnLoadMethod]
    private static void Auto()
    {
        EditorApplication.delayCall += () =>
        {
            if (EditorPrefs.GetBool(Key, false)) return;
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            EditorPrefs.SetBool(Key, true);
            Debug.Log("[Ucan Kafatasi] " + Fix());
        };
    }

    [MenuItem("Tools/FarToHell/Kodsuz Yarasalari Dusmana Cevir")]
    public static void Menu() => EditorUtility.DisplayDialog("Ucan Kafatasi", Fix(), "Tamam");

    private static bool IsBatSprite(Sprite s)
    {
        if (s == null) return false;
        string p = AssetDatabase.GetAssetPath(s);
        return p.Contains("FlyingSkull") || p.Contains("UcanYaratik");
    }

    private static string Fix()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (prefab == null) return "Prefab bulunamadi: " + PrefabPath;
        int fixedCount = 0;
        var scenes = new List<string>();
        for (int si = 0; si < SceneManager.sceneCount; si++)
        {
            var scene = SceneManager.GetSceneAt(si);
            if (!scene.isLoaded) continue;
            var toFix = new List<GameObject>();
            foreach (var root in scene.GetRootGameObjects())
                foreach (var sr in root.GetComponentsInChildren<SpriteRenderer>(true))
                {
                    if (!IsBatSprite(sr.sprite)) continue;
                    if (sr.GetComponentInParent<FlyingSkullEnemy>(true) != null) continue;   // zaten dusman
                    // kodsuz obje: en ustteki, baska bilesen tasimayan ebeveyni (ya da kendisi)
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
                inst.name = "UcanKafatasi_" + go.name;
                Undo.RegisterCreatedObjectUndo(inst, "Yarasayi dusmana cevir");
                Undo.DestroyObjectImmediate(go);
                fixedCount++;
            }
            if (toFix.Count > 0) { EditorSceneManager.MarkSceneDirty(scene); scenes.Add(scene.name); }
        }
        return fixedCount == 0
            ? "Kodsuz yarasa bulunamadi (yeni yarasa icin FlyingSkull prefab'ini surukle)."
            : fixedCount + " kodsuz yarasa dusmana cevrildi (" + string.Join(", ", scenes) + "). Ctrl+S ile kaydet.";
    }
}
