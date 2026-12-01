using System.Linq;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Tilemaps;

/// <summary>
/// Map1'deki kirik tahtaya collider ekler ve manivelaya baglar:
///  - "Kirik Tahta"ya KirikTahta bileseni + "Govde" cocugu (Kinematic Rigidbody2D + BoxCollider2D, zemin layer'i) eklenir.
///    Govde, animasyonla birlikte sol alt kose etrafinda doner: dikken duvar, yatinca ustunde yurunen kopru.
///  - Manivelanin On Opened olayina KirikTahta.Dus baglanir: E ile manivela acilir, animasyon bitince tahta sola duser.
/// Tahta ya da manivela yoksa once onlari koyar. Tekrar calistirmak guvenli (eskiyi temizleyip bastan kurar).
/// Derlemeden sonra bir kez kendiliginden calisir. Elle: Tools > FarToHell > Kirik Tahtayi Manivelaya Bagla
/// </summary>
public static class KirikTahtaManivelaSetup
{
    private const string MapScenePath = "Assets/Scenes/Map1.unity";
    private const string SheetPath = "Assets/Sprites/Decor/KirikTahta_Dusme_Sheet.png";
    private const string PlankName = "Kirik Tahta";
    private const string BodyName = "Govde";
    private const string Key = "FarToHell.KirikTahtaManivelaSetup.v1";

    // tahtanin govdesi (sprite yerel birimi, donme noktasi = sol alt kose); kiymik uclar haric
    private static readonly Vector2 BodySize = new Vector2(0.66f, 7.0f);

    [InitializeOnLoadMethod]
    private static void Auto()
    {
        EditorApplication.delayCall += () =>
        {
            if (EditorPrefs.GetBool(Key, false)) return;
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            EditorPrefs.SetBool(Key, true);
            Debug.Log("[Kirik Tahta] " + Setup());
        };
    }

    [MenuItem("Tools/FarToHell/Kirik Tahtayi Manivelaya Bagla")]
    public static void Menu() => EditorUtility.DisplayDialog("Kirik Tahta", Setup(), "Tamam");

    private static string CallPlacer(System.Type t)
    {
        var m = t.GetMethod("Place", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
        return m != null ? m.Invoke(null, null) as string : t.Name + ".Place bulunamadi";
    }

    private static string Setup()
    {
        // tahta/manivela yerlestiricilerinin otomatik calismasi bundan SONRA olursa tahtayi bastan kurup bu ayarlari silerdi: kapat
        EditorPrefs.SetBool("FarToHell.KirikTahtaPlacer.v1", true);
        EditorPrefs.SetBool("FarToHell.ManivelaPlacer.v1", true);

        var map = EditorSceneManager.GetSceneByPath(MapScenePath);
        bool wasLoaded = map.IsValid() && map.isLoaded;

        // eksikleri once koy (onlar sahneyi kendileri acip kaydeder)
        if (!HasRoot(map, wasLoaded, PlankName)) Debug.Log("[Kirik Tahta] " + CallPlacer(typeof(KirikTahtaPlacer)));
        if (!HasLever(map, wasLoaded)) Debug.Log("[Manivela] " + CallPlacer(typeof(ManivelaPlacer)));

        map = EditorSceneManager.GetSceneByPath(MapScenePath);
        wasLoaded = map.IsValid() && map.isLoaded;
        if (!wasLoaded) map = EditorSceneManager.OpenScene(MapScenePath, OpenSceneMode.Additive);
        try
        {
            GameObject plankGO = map.GetRootGameObjects().FirstOrDefault(r => r.name == PlankName);
            if (plankGO == null) return "Map1'de \"" + PlankName + "\" bulunamadi.";
            Manivela lever = null;
            int groundLayer = -1;
            foreach (var r in map.GetRootGameObjects())
            {
                if (lever == null) lever = r.GetComponentInChildren<Manivela>(true);
                if (groundLayer < 0) { var tc = r.GetComponentInChildren<TilemapCollider2D>(true); if (tc != null) groundLayer = tc.gameObject.layer; }
            }
            if (lever == null) return "Map1'de manivela bulunamadi.";

            // --- tahta: bilesen + kareler ---
            var frames = AssetDatabase.LoadAllAssetsAtPath(SheetPath).OfType<Sprite>()
                .OrderBy(s => int.Parse(s.name.Substring(s.name.LastIndexOf('_') + 1))).ToArray();
            if (frames.Length == 0) return "Dusme karelerine ulasilamadi: " + SheetPath;

            foreach (var c in plankGO.GetComponents<Collider2D>()) Object.DestroyImmediate(c);
            var old = plankGO.transform.Find(BodyName);
            if (old != null) Object.DestroyImmediate(old.gameObject);

            var plank = plankGO.GetComponent<KirikTahta>();
            if (plank == null) plank = plankGO.AddComponent<KirikTahta>();

            // --- govde: donen collider ---
            var bodyGO = new GameObject(BodyName);
            bodyGO.transform.SetParent(plankGO.transform, false);
            bodyGO.transform.localPosition = Vector3.zero;
            if (groundLayer >= 0) bodyGO.layer = groundLayer;   // oyuncu zemin gibi algilasin
            var rb = bodyGO.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Kinematic;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            var box = bodyGO.AddComponent<BoxCollider2D>();
            box.size = BodySize;
            box.offset = BodySize * 0.5f;

            var so = new SerializedObject(plank);
            so.FindProperty("animator").objectReferenceValue = plankGO.GetComponent<Animator>();
            so.FindProperty("body").objectReferenceValue = rb;
            var fp = so.FindProperty("frames");
            fp.arraySize = frames.Length;
            for (int i = 0; i < frames.Length; i++) fp.GetArrayElementAtIndex(i).objectReferenceValue = frames[i];
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(plankGO);

            // --- manivela -> tahta ---
            for (int i = lever.onOpened.GetPersistentEventCount() - 1; i >= 0; i--)
                if (lever.onOpened.GetPersistentTarget(i) is KirikTahta) UnityEventTools.RemovePersistentListener(lever.onOpened, i);
            UnityEventTools.AddPersistentListener(lever.onOpened, new UnityAction(plank.Dus));
            PrefabUtility.RecordPrefabInstancePropertyModifications(lever);
            EditorUtility.SetDirty(lever);

            EditorSceneManager.MarkSceneDirty(map);
            float dist = Mathf.Abs(lever.transform.position.x - plankGO.transform.position.x);
            string info = "Tahtaya collider eklendi ve manivelaya baglandi: manivelaya E ile bas, acilinca tahta sola duser.\n" +
                          "Manivela tahtadan " + dist.ToString("0") + " birim uzakta" + (dist > 15f ? " (istersen manivelayi tahtanin yanina tasi)." : ".");
            if (!wasLoaded) { EditorSceneManager.SaveScene(map); return info + "\nMap1 kaydedildi."; }
            return info + "\nKalici olmasi icin Ctrl+S ile kaydet.";
        }
        finally
        {
            if (!wasLoaded) EditorSceneManager.CloseScene(map, true);
        }
    }

    private static bool HasRoot(UnityEngine.SceneManagement.Scene map, bool loaded, string name)
    {
        if (!loaded) return System.IO.File.ReadAllText(MapScenePath).Contains("m_Name: " + name + "\n") ||
                            System.IO.File.ReadAllText(MapScenePath).Contains("m_Name: " + name + "\r\n");
        return map.GetRootGameObjects().Any(r => r.name == name);
    }

    private static bool HasLever(UnityEngine.SceneManagement.Scene map, bool loaded)
    {
        if (!loaded)
        {
            var guid = AssetDatabase.AssetPathToGUID("Assets/Prefabs/Manivela.prefab");
            return !string.IsNullOrEmpty(guid) && System.IO.File.ReadAllText(MapScenePath).Contains(guid);
        }
        return map.GetRootGameObjects().Any(r => r.GetComponentInChildren<Manivela>(true) != null);
    }
}
