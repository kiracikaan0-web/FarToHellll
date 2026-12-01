using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

/// <summary>
/// Demir hucre + manivela (Map1):
///  1) Hucre parcalarini ice aktarir (Assets/Sprites/Decor/Hucre/): arka, on, kapak, zincir, iskelet ve kemik kareleri
///  2) Oyuncunun baslangicinin onunde, tavani yuksek duz bir zemin bulur; hucreyi tavana asar (gerekirse zincir uzatilir)
///  3) Hucrenin oyuncunun gelecegi tarafina yeni bir manivela koyar (Manivela prefab'i) ve On Opened'i HucreDusme.Dus'a baglar.
///     Manivela acilinca hucrenin kapagi acilir, iskeletler gercek fizikle (dusus siniri olmadan) dokulur.
/// Objeler: "Iskelet Hucresi", "Manivela_Hucre". Tekrar calistirinca ikisini de silip yeniden koyar. Sonra elle tasiyabilirsin.
/// Derlemeden sonra bir kez kendiliginden calisir. Elle: Tools > FarToHell > Map1'e Iskelet Hucresi Koy
/// </summary>
public static class HucreDusmeSetup
{
    private const string Dir = "Assets/Sprites/Decor/Hucre/";
    private const string ScenePath = "Assets/Scenes/Map1.unity";
    private const string LeverPrefab = "Assets/Prefabs/Manivela.prefab";
    private const string ObjName = "Iskelet Hucresi", LeverName = "Manivela_Hucre";
    private const string Key = "FarToHell.HucreDusme.v2";
    private const float Ppu = 60f;

    // CageDrop.cs olculeri (px, asma noktasina gore, y asagi)
    private const float CL = -165, CR = 165, CB = 470, CageH = 520f;
    private static readonly float[,] Spots = { { -105, 260 }, { 0, 245 }, { 105, 262 }, { -60, 345 }, { 55, 340 }, { 0, 360 } };

    private static int tries;
    private static double nextTry;

    [InitializeOnLoadMethod]
    private static void Auto()
    {
        if (EditorPrefs.GetBool(Key, false)) return;
        tries = 0; nextTry = EditorApplication.timeSinceStartup + 2.5;
        EditorApplication.update -= Tick;
        EditorApplication.update += Tick;
    }

    private static void Tick()
    {
        if (EditorApplication.timeSinceStartup < nextTry) return;
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) { nextTry = EditorApplication.timeSinceStartup + 2; return; }
        tries++;
        string r = Place();
        bool ok = !r.StartsWith("!");
        if (ok || tries >= 4)
        {
            EditorApplication.update -= Tick;
            if (ok) EditorPrefs.SetBool(Key, true);
            Debug.Log("[Iskelet Hucresi] " + r.TrimStart('!'));
        }
        else nextTry = EditorApplication.timeSinceStartup + 3;
    }

    [MenuItem("Tools/FarToHell/Map1'e Iskelet Hucresi Koy")]
    public static void Menu() => EditorUtility.DisplayDialog("Iskelet Hucresi", Place().TrimStart('!'), "Tamam");

    // ---------------- ice aktarma ----------------
    private static Sprite Single(string file, Vector2 pivot, bool fullRect = false)
    {
        string path = Dir + file;
        var imp = AssetImporter.GetAtPath(path) as TextureImporter;
        if (imp == null) return null;
        imp.textureType = TextureImporterType.Sprite;
        imp.spriteImportMode = SpriteImportMode.Single;
        imp.spritePixelsPerUnit = Ppu;
        imp.alphaIsTransparency = true;
        imp.textureCompression = TextureImporterCompression.Uncompressed;
        var s = new TextureImporterSettings(); imp.ReadTextureSettings(s);
        s.spriteAlignment = (int)SpriteAlignment.Custom; s.spritePivot = pivot;
        if (fullRect) { s.spriteMeshType = SpriteMeshType.FullRect; s.wrapMode = TextureWrapMode.Repeat; }
        imp.SetTextureSettings(s);
        imp.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    private static Sprite[] Sheet(string file, int fw, int fh, int count, Vector2 pivot, string prefix)
    {
        string path = Dir + file;
        var imp = AssetImporter.GetAtPath(path) as TextureImporter;
        if (imp == null) return null;
        imp.GetSourceTextureWidthAndHeight(out int w, out int h);
#pragma warning disable 0618
        imp.textureType = TextureImporterType.Sprite;
        imp.spriteImportMode = SpriteImportMode.Multiple;
        imp.spritePixelsPerUnit = Ppu;
        imp.alphaIsTransparency = true;
        imp.textureCompression = TextureImporterCompression.Uncompressed;
        var meta = new SpriteMetaData[count];
        for (int i = 0; i < count; i++)
            meta[i] = new SpriteMetaData { name = prefix + i, rect = new Rect(i * fw, h - fh, fw, fh), alignment = (int)SpriteAlignment.Custom, pivot = pivot };
        imp.spritesheet = meta;
#pragma warning restore 0618
        imp.SaveAndReimport();
        return AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>()
            .OrderBy(x => int.Parse(x.name.Substring(x.name.LastIndexOf('_') + 1))).ToArray();
    }

    private static string Place()
    {
        AssetDatabase.Refresh();
        var back = Single("Hucre_Arka.png", new Vector2(0.5f, 1f));
        var front = Single("Hucre_On.png", new Vector2(0.5f, 1f));
        var hatchSp = Single("Hucre_Kapak.png", new Vector2(20f / 320f, 0.5f));
        var chain = Single("HucreZincir.png", new Vector2(0.5f, 0f), true);
        var sk = Sheet("Iskelet_Sheet.png", 280, 280, 5, new Vector2(0.5f, 150f / 280f), "Iskelet_");
        var bones = Sheet("Kemik_Sheet.png", 120, 120, 6, new Vector2(0.5f, 0.5f), "Kemik_");
        if (back == null || front == null || hatchSp == null || sk == null || sk.Length < 5 || bones == null || bones.Length < 6)
            return "!Hucre sprite'lari bulunamadi (" + Dir + ").";
        var leverPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(LeverPrefab);
        if (leverPrefab == null) return "!Manivela prefab'i bulunamadi: " + LeverPrefab;

        var scene = EditorSceneManager.GetSceneByPath(ScenePath);
        bool wasLoaded = scene.IsValid() && scene.isLoaded;
        if (!wasLoaded) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
        try
        {
            PlayerMovement player = null; Tilemap ground = null; Manivela sampleLever = null;
            var avoid = new List<Vector3>();
            foreach (var r in scene.GetRootGameObjects().ToArray())
            {
                if (r.name == ObjName || r.name == LeverName) { Undo.DestroyObjectImmediate(r); continue; }
                if (player == null) player = r.GetComponentInChildren<PlayerMovement>(true);
                if (ground == null) { var tc = r.GetComponentInChildren<TilemapCollider2D>(true); if (tc != null) ground = tc.GetComponent<Tilemap>(); }
                if (sampleLever == null) sampleLever = r.GetComponentInChildren<Manivela>(true);
                foreach (var s in r.GetComponentsInChildren<SkeletonEnemy>(true)) avoid.Add(s.transform.position);
                foreach (var s in r.GetComponentsInChildren<Checkpoint>(true)) avoid.Add(s.transform.position);
                foreach (var s in r.GetComponentsInChildren<NpcBase>(true)) avoid.Add(s.transform.position);
                foreach (var s in r.GetComponentsInChildren<KirikTahta>(true)) avoid.Add(s.transform.position);
                foreach (var s in r.GetComponentsInChildren<Manivela>(true)) avoid.Add(s.transform.position);
                foreach (var t in r.GetComponentsInChildren<Transform>(true)) if (t.name.StartsWith("Tabut")) avoid.Add(t.position);
            }
            if (player == null) return "!Map1'de oyuncu bulunamadi.";
            if (ground == null) return "!Map1'de zemin tilemap'i (TilemapCollider2D) bulunamadi.";

            Vector3 c0 = ground.GetCellCenterWorld(Vector3Int.zero), c1 = ground.GetCellCenterWorld(new Vector3Int(1, 1, 0));
            float cw = Mathf.Abs(c1.x - c0.x), ch = Mathf.Abs(c1.y - c0.y);
            float cageH = CageH / Ppu;
            var b = ground.cellBounds;
            int dir = player.FacingDirection >= 0 ? 1 : -1;
            float px = player.transform.position.x;
            int bestX = 0, bestY = 0, bestHead = 0; float bestScore = float.MaxValue;
            for (int x = b.xMin + 6; x < b.xMax - 6; x++)
                for (int y = b.yMin; y < b.yMax - 1; y++)
                {
                    if (!ground.HasTile(new Vector3Int(x, y, 0))) continue;
                    bool flat = true;
                    for (int dx = -2; dx <= 2 && flat; dx++)
                        flat = ground.HasTile(new Vector3Int(x + dx, y, 0)) && !ground.HasTile(new Vector3Int(x + dx, y + 1, 0)) && !ground.HasTile(new Vector3Int(x + dx, y + 2, 0));
                    if (!flat) continue;
                    int head = 0;
                    while (head < 60 && !ground.HasTile(new Vector3Int(x, y + 1 + head, 0))) head++;
                    if (head * ch < cageH + 3.5f) continue;
                    Vector3 top = ground.GetCellCenterWorld(new Vector3Int(x, y, 0));
                    float ahead = (top.x - px) * dir;
                    if (ahead < 35f) continue;
                    if (avoid.Any(a => Mathf.Abs(a.x - top.x) < 16f && Mathf.Abs(a.y - top.y) < 12f)) continue;
                    float score = ahead + (head >= 60 ? 60f : 0f) - Mathf.Min(head * ch, 30f) * 0.5f;   // yakin ve tavani yuksek olsun
                    if (score < bestScore) { bestScore = score; bestX = x; bestY = y; bestHead = head; }
                }
            if (bestScore == float.MaxValue) return "!Map1'de uygun yer bulunamadi (tavani en az " + (cageH + 3.5f).ToString("0") + " birim olan duz zemin).";

            float floorY = ground.GetCellCenterWorld(new Vector3Int(bestX, bestY, 0)).y + ch * 0.5f;
            float cx = ground.GetCellCenterWorld(new Vector3Int(bestX, bestY, 0)).x;
            float ceiling = bestHead >= 60 ? float.PositiveInfinity : floorY + bestHead * ch;
            float hangY = Mathf.Min(ceiling, floorY + 26f);   // tavan cok yuksekse hucre yine de yuksekte asili
            var psr = player.GetComponentInChildren<SpriteRenderer>(true);
            int layerId = psr != null ? psr.sortingLayerID : 0;

            // ---- hucre ----
            var root = new GameObject(ObjName);
            SceneManager.MoveGameObjectToScene(root, scene);
            root.transform.position = new Vector3(cx, hangY, 0);
            var hd = root.AddComponent<HucreDusme>();

            float chainLen = float.IsInfinity(ceiling) ? 8f : ceiling - hangY;
            if (chain != null && chainLen > 0.2f)
            {
                var c = new GameObject("Zincir"); c.transform.SetParent(root.transform, false);
                var csr = c.AddComponent<SpriteRenderer>(); csr.sprite = chain; csr.drawMode = SpriteDrawMode.Tiled;
                csr.size = new Vector2(chain.bounds.size.x, chainLen + 0.2f);
                csr.sortingLayerID = layerId; csr.sortingOrder = -7;
            }
            var pivot = new GameObject("Salinim").transform; pivot.SetParent(root.transform, false);
            AddSprite("Arka", pivot, Vector3.zero, back, layerId, -6);
            var skel = new List<SpriteRenderer>();
            var holder = new GameObject("Iskeletler").transform; holder.SetParent(pivot, false);
            for (int i = 0; i < Spots.GetLength(0); i++)
            {
                var s = AddSprite("Iskelet_" + (i + 1), holder, new Vector3(Spots[i, 0] / Ppu, -Spots[i, 1] / Ppu, 0), sk[0], layerId, i < 3 ? -5 : -4);
                s.transform.localScale = Vector3.one * (0.95f + 0.025f * (i % 3));
                skel.Add(s);
            }
            AddSprite("On", pivot, Vector3.zero, front, layerId, -3);
            var hatch = AddSprite("Kapak", pivot, new Vector3((CL + 30) / Ppu, -CB / Ppu, 0), hatchSp, layerId, -3).transform;
            var lockP = new GameObject("Kilit").transform; lockP.SetParent(pivot, false); lockP.localPosition = new Vector3((CR - 30) / Ppu, -CB / Ppu, 0);
            var bottom = new GameObject("HucreAlti").transform; bottom.SetParent(pivot, false); bottom.localPosition = new Vector3(0, -CB / Ppu - 0.2f, 0);

            var so = new SerializedObject(hd);
            so.FindProperty("swingPivot").objectReferenceValue = pivot;
            so.FindProperty("hatch").objectReferenceValue = hatch;
            so.FindProperty("lockPoint").objectReferenceValue = lockP;
            so.FindProperty("cageBottom").objectReferenceValue = bottom;
            var arr = so.FindProperty("skeletons"); arr.arraySize = skel.Count;
            for (int i = 0; i < skel.Count; i++) arr.GetArrayElementAtIndex(i).objectReferenceValue = skel[i];
            var fl = so.FindProperty("flailFrames"); fl.arraySize = 4;
            for (int i = 0; i < 4; i++) fl.GetArrayElementAtIndex(i).objectReferenceValue = sk[i + 1];
            so.FindProperty("skullLit").objectReferenceValue = bones[0];
            so.FindProperty("skullDark").objectReferenceValue = bones[1];
            so.FindProperty("ribs").objectReferenceValue = bones[2];
            so.FindProperty("pelvis").objectReferenceValue = bones[3];
            so.FindProperty("armBone").objectReferenceValue = bones[4];
            so.FindProperty("legBone").objectReferenceValue = bones[5];
            so.FindProperty("groundMask").intValue = 1 << ground.gameObject.layer;
            so.ApplyModifiedPropertiesWithoutUndo();
            Undo.RegisterCreatedObjectUndo(root, "Iskelet hucresi");

            // ---- manivela: oyuncunun gelecegi tarafta, ayni zeminde, hucreye 8-14 birim ----
            int side = -dir;
            int lx = int.MinValue;
            for (int k = Mathf.RoundToInt(8f / cw); k <= Mathf.RoundToInt(16f / cw); k++)
            {
                int x = bestX + side * k;
                if (ground.HasTile(new Vector3Int(x, bestY, 0)) && !ground.HasTile(new Vector3Int(x, bestY + 1, 0)) && !ground.HasTile(new Vector3Int(x, bestY + 2, 0)))
                { lx = x; break; }
            }
            string leverInfo;
            if (lx != int.MinValue)
            {
                var lever = (GameObject)PrefabUtility.InstantiatePrefab(leverPrefab, scene);
                lever.name = LeverName;
                lever.transform.position = new Vector3(ground.GetCellCenterWorld(new Vector3Int(lx, bestY, 0)).x, floorY, 0);
                if (sampleLever != null) lever.transform.localScale = sampleLever.transform.lossyScale;
                var m = lever.GetComponent<Manivela>();
                UnityEventTools.AddPersistentListener(m.onOpened, new UnityAction(hd.Dus));
                PrefabUtility.RecordPrefabInstancePropertyModifications(m);
                Undo.RegisterCreatedObjectUndo(lever, "Hucre manivelasi");
                leverInfo = "manivela hucreye " + Mathf.Abs(lever.transform.position.x - cx).ToString("0") + " birim uzakta";
            }
            else leverInfo = "manivela icin uygun zemin bulunamadi: Manivela prefab'ini elle koyup On Opened'a Iskelet Hucresi > HucreDusme.Dus bagla";

            EditorSceneManager.MarkSceneDirty(scene);
            string where = "x=" + cx.ToString("0.0") + ", tavan y=" + hangY.ToString("0.0") + ", zemine " + (hangY - floorY).ToString("0") + " birim; " + leverInfo;
            if (!wasLoaded) { EditorSceneManager.SaveScene(scene); return "Iskelet hucresi Map1'e kondu (" + where + ") ve kaydedildi."; }
            return "Iskelet hucresi Map1'e kondu (" + where + "). Ctrl+S ile kaydet.";
        }
        finally { if (!wasLoaded) EditorSceneManager.CloseScene(scene, true); }
    }

    private static SpriteRenderer AddSprite(string name, Transform parent, Vector3 local, Sprite sp, int layerId, int order)
    {
        var go = new GameObject(name); go.transform.SetParent(parent, false); go.transform.localPosition = local;
        var r = go.AddComponent<SpriteRenderer>(); r.sprite = sp; r.sortingLayerID = layerId; r.sortingOrder = order;
        return r;
    }
}
