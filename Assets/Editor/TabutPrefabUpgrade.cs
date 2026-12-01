using System.Reflection;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Tabut.prefab eski tek katmanli surumdeyse (Gorsel/Kapak yok) TabutSetup'in yeniden kurma islemini bir kez calistirir:
/// prefab "Ic" + "Kapak" + maske katmanlariyla yeniden kurulur, Tabut.cs bunlari kullanir (kapak karakterin onune kapanir).
/// Sahnedeki tabutlar prefab'a bagli oldugu icin onlar da guncellenir (konum ve boyutlari korunur).
/// </summary>
public static class TabutPrefabUpgrade
{
    private const string PrefabPath = "Assets/Prefabs/Tabut.prefab";
    private const string Key = "FarToHell.TabutPrefabUpgrade.v1";

    [InitializeOnLoadMethod]
    private static void Auto()
    {
        EditorApplication.delayCall += () =>
        {
            if (EditorPrefs.GetBool(Key, false)) return;
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (prefab == null) return;
            EditorPrefs.SetBool(Key, true);
            if (prefab.transform.Find("Gorsel/Kapak") != null) { Debug.Log("[Tabut] Prefab zaten iki katmanli."); return; }
            var m = typeof(TabutSetup).GetMethod("BuildAll", BindingFlags.NonPublic | BindingFlags.Static);
            if (m == null) { Debug.LogWarning("[Tabut] TabutSetup.BuildAll bulunamadi; Tools > FarToHell > Tabut Animasyonunu Yeniden Kur'u calistir."); return; }
            var result = m.Invoke(null, null) as GameObject;
            Debug.Log(result != null
                ? "[Tabut] Prefab iki katmanli olarak yeniden kuruldu (Ic + Kapak + maske). Acik sahneyi Ctrl+S ile kaydet."
                : "[Tabut] Prefab yeniden kurulamadi, Console'daki uyarilara bak.");
        };
    }
}
