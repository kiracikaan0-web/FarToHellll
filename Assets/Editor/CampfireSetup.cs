using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Kontrol noktalarini (sunak) kamp atesine cevirir. Checkpoint kodu ve isleyisi ayni; sadece gorseller:
///  - Altar  : sonuk kamp atesi (tas halka + komurlesmis odunlar + kafatasi/kemik)
///  - Glow   : altinda "KorluOdunlar" (yanarken odun catlaklarinda kor parlar) - Glow ates yaninca acilir
///  - Flame  : 12 karelik titreyen alev (GrassSway kare oynatici ile), odunlarin ARKASINDA
///  - Embers : sonukken icin icin yanan kozler
/// Checkpoint.prefab guncellenir; sahnedeki kontrol noktalari prefab'a bagli oldugu icin onlar da degisir.
/// Derlemeden sonra bir kez kendiliginden calisir. Elle: Tools > FarToHell > Kontrol Noktalarini Kamp Atesi Yap
/// </summary>
public static class CampfireSetup
{
    private const string Dir = "Assets/Sprites/Checkpoint/";
    private const string PrefabPath = "Assets/Prefabs/Checkpoint.prefab";
    private const int FlameFrames = 12, FlameW = 240, FlameH = 320;
    private const string Key = "FarToHell.Campfire.v1";

    [InitializeOnLoadMethod]
    private static void Auto()
    {
        EditorApplication.delayCall += () =>
        {
            if (EditorPrefs.GetBool(Key, false)) return;
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            EditorPrefs.SetBool(Key, true);
            Debug.Log("[Kamp Atesi] " + Build());
        };
    }

    [MenuItem("Tools/FarToHell/Kontrol Noktalarini Kamp Atesi Yap")]
    public static void Menu() => EditorUtility.DisplayDialog("Kamp Atesi", Build(), "Tamam");

    private static Sprite Single(string file, float ppu, Vector2 pivot)
    {
        string path = Dir + file;
        var imp = AssetImporter.GetAtPath(path) as TextureImporter;
        if (imp == null) return null;
        imp.textureType = TextureImporterType.Sprite;
        imp.spriteImportMode = SpriteImportMode.Single;
        imp.spritePixelsPerUnit = ppu;
        imp.mipmapEnabled = false;
        imp.alphaIsTransparency = true;
        var s = new TextureImporterSettings(); imp.ReadTextureSettings(s);
        s.spriteAlignment = (int)SpriteAlignment.Custom; s.spritePivot = pivot; imp.SetTextureSettings(s);
        imp.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    private static Sprite[] FlameSheet()
    {
        string path = Dir + "CheckpointFlame_Anim.png";
        var imp = AssetImporter.GetAtPath(path) as TextureImporter;
        if (imp == null) return null;
#pragma warning disable 0618
        imp.textureType = TextureImporterType.Sprite;
        imp.spriteImportMode = SpriteImportMode.Multiple;
        imp.spritePixelsPerUnit = 140;
        imp.mipmapEnabled = false;
        imp.alphaIsTransparency = true;
        imp.maxTextureSize = 4096;
        var meta = new SpriteMetaData[FlameFrames];
        for (int i = 0; i < FlameFrames; i++)
            meta[i] = new SpriteMetaData { name = "KampAtesi_" + i, rect = new Rect(i * FlameW, 0, FlameW, FlameH), alignment = (int)SpriteAlignment.Custom, pivot = new Vector2(0.5f, 0.04f) };
        imp.spritesheet = meta;
#pragma warning restore 0618
        imp.SaveAndReimport();
        return AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().OrderBy(s => int.Parse(s.name.Substring(s.name.LastIndexOf('_') + 1))).ToArray();
    }

    private static string Build()
    {
        AssetDatabase.Refresh();
        var baseUnlit = Single("CheckpointAltar.png", 140f, new Vector2(0.5f, 0f));
        var baseLit = Single("CheckpointAltar_Yanan.png", 140f, new Vector2(0.5f, 0f));
        var embers = Single("CheckpointEmbers.png", 140f, new Vector2(0.5f, 0.1f));
        var flames = FlameSheet();
        if (baseUnlit == null || baseLit == null || embers == null || flames == null || flames.Length < FlameFrames) return "Kamp atesi resimleri bulunamadi: " + Dir;

        var root = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            Transform T(string n) => root.transform.Find(n);
            var altar = T("Altar"); var flame = T("Flame"); var emb = T("Embers"); var glow = T("Glow"); var prompt = T("Prompt");
            if (altar == null || flame == null || emb == null || glow == null) return "Checkpoint prefab'inda beklenen parcalar yok (Altar/Flame/Embers/Glow).";

            var asr = altar.GetComponent<SpriteRenderer>(); asr.sprite = baseUnlit; asr.sortingOrder = -2;

            // alev: odunlarin arkasinda, dibi odunlarin arasinda
            flame.localPosition = new Vector3(0f, 0.3f, 0f); flame.localScale = Vector3.one;
            var fsr = flame.GetComponent<SpriteRenderer>(); fsr.sprite = flames[0]; fsr.sortingOrder = -3;
            var sway = flame.GetComponent<GrassSway>(); if (sway == null) sway = flame.gameObject.AddComponent<GrassSway>();
            sway.Setup(flames, 12f, 0f);

            emb.localPosition = new Vector3(0f, 0.32f, 0f);
            var esr = emb.GetComponent<SpriteRenderer>(); esr.sprite = embers; esr.sortingOrder = -1;

            glow.localPosition = new Vector3(0f, 1.3f, 0f); glow.localScale = new Vector3(1.2f, 1.2f, 1f);
            var gsr = glow.GetComponent<SpriteRenderer>(); if (gsr != null) gsr.sortingOrder = -4;
            // yanarken kor catlakli odunlar: Glow ile birlikte acilir; olcegi ve konumu geri alinir (altar ile ayni yerde)
            var lit = glow.Find("KorluOdunlar");
            if (lit == null) { lit = new GameObject("KorluOdunlar").transform; lit.SetParent(glow, false); }
            lit.localScale = new Vector3(1f / glow.localScale.x, 1f / glow.localScale.y, 1f);
            lit.localPosition = new Vector3(0f, -glow.localPosition.y / glow.localScale.y, 0f);
            var lsr = lit.GetComponent<SpriteRenderer>(); if (lsr == null) lsr = lit.gameObject.AddComponent<SpriteRenderer>();
            lsr.sprite = baseLit; lsr.sortingOrder = -1;   // sonuk odunlarin ustune

            if (prompt != null) prompt.localPosition = new Vector3(prompt.localPosition.x, 3.4f, prompt.localPosition.z);

            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        return "Kontrol noktalari kamp atesi oldu (Checkpoint.prefab). Sahnedekiler prefab'a bagli; acik sahneyi Ctrl+S ile kaydet.";
    }
}
