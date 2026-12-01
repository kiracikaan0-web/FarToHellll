using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Gezgin Satici'nin onune tezgah koyar (Map1 ve TestSistemler): her Vendor'a "Tezgah" alt objesi (SpriteRenderer, collider yok).
/// Tezgah saticinin boyunun ~%40'i kadar (belden asagisini kapatir); satici ve tezgah oyuncunun/dusmanlarin arkasinda cizilir.
/// Derlemeden sonra bir kez kendiliginden calisir. Elle: Tools > FarToHell > Saticiya Tezgah Koy
/// </summary>
public static class VendorCounterSetup
{
    private const string SpritePath = "Assets/Sprites/NPC/Satici_Tezgah.png";
    private static readonly string[] Scenes = { "Assets/Scenes/Map1.unity", "Assets/Scenes/TestSistemler.unity" };
    private const float PPU = 224f;               // saticiyla (150 PPU) oranli: ~%67 olcek
    private const int VendorOrder = -3, CounterOrder = -2;   // oyuncu (0) ve dusmanlarin (-1) arkasinda
    private const string Key = "FarToHell.VendorCounter.v1";

    [InitializeOnLoadMethod]
    private static void Auto()
    {
        EditorApplication.delayCall += () =>
        {
            if (EditorPrefs.GetBool(Key, false)) return;
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            EditorPrefs.SetBool(Key, true);
            Debug.Log("[Satici] " + Build());
        };
    }

    [MenuItem("Tools/FarToHell/Saticiya Tezgah Koy")]
    public static void Menu() => EditorUtility.DisplayDialog("Satici", Build(), "Tamam");

    private static string Build()
    {
        AssetDatabase.Refresh();
        var imp = AssetImporter.GetAtPath(SpritePath) as TextureImporter;
        if (imp == null) return "Tezgah resmi bulunamadi: " + SpritePath;
        imp.textureType = TextureImporterType.Sprite;
        imp.spriteImportMode = SpriteImportMode.Single;
        imp.spritePixelsPerUnit = PPU;
        imp.mipmapEnabled = false;
        imp.alphaIsTransparency = true;
        imp.textureCompression = TextureImporterCompression.Uncompressed;
        var s = new TextureImporterSettings(); imp.ReadTextureSettings(s);
        s.spriteAlignment = (int)SpriteAlignment.Custom; s.spritePivot = new Vector2(0.5f, 0.02f);
        imp.SetTextureSettings(s);
        imp.SaveAndReimport();
        var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(SpritePath);
        if (sprite == null) return "Tezgah sprite'i yuklenemedi.";

        int total = 0;
        foreach (var path in Scenes)
        {
            if (!System.IO.File.Exists(path)) continue;
            var scene = EditorSceneManager.GetSceneByPath(path);
            bool wasLoaded = scene.IsValid() && scene.isLoaded;
            if (!wasLoaded) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                int n = 0;
                foreach (var r in scene.GetRootGameObjects())
                    foreach (var v in r.GetComponentsInChildren<Vendor>(true))
                    {
                        var vis = v.transform.Find("Visual");
                        if (vis != null) { var vsr = vis.GetComponent<SpriteRenderer>(); if (vsr != null) { vsr.sortingOrder = VendorOrder; EditorUtility.SetDirty(vsr); } }
                        // tezgah saticinin gorunumune (Visual) bagli: satici nereye giderse (sahnede kaydirilmis olsa da) birlikte gider
                        var parent = vis != null ? vis : v.transform;
                        var old = v.transform.Find("Tezgah"); if (old != null && old.parent != parent) Undo.DestroyObjectImmediate(old.gameObject);
                        var t = parent.Find("Tezgah");
                        if (t == null) { t = new GameObject("Tezgah").transform; t.SetParent(parent, false); Undo.RegisterCreatedObjectUndo(t.gameObject, "Tezgah"); }
                        t.localPosition = Vector3.zero;
                        t.localRotation = Quaternion.identity; t.localScale = Vector3.one;
                        var sr = t.GetComponent<SpriteRenderer>(); if (sr == null) sr = t.gameObject.AddComponent<SpriteRenderer>();
                        sr.sprite = sprite; sr.sortingOrder = CounterOrder;
                        EditorUtility.SetDirty(sr);
                        n++;
                    }
                if (n > 0) { EditorSceneManager.MarkSceneDirty(scene); if (!wasLoaded) EditorSceneManager.SaveScene(scene); total += n; }
            }
            finally { if (!wasLoaded) EditorSceneManager.CloseScene(scene, true); }
        }
        return total + " saticinin onune tezgah kondu. Acik sahneleri Ctrl+S ile kaydet.";
    }
}
