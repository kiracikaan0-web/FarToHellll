using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>
/// Kirik tahtayi ekranda SOLA, yanindaki bosluga dogru 90 derece yatacak sekilde hizalar (ustunde yurunen kopru olsun diye).
///  - Tahta sahnede ters (180 derece) donmus ya da esit olmayan olcekte olsa da calisir: gorunen yeri baz alinir.
///  - Tahtanin yakinindaki zeminde, SOLUNDA bosluk olan en yakin kenar bulunur (boslugun sag kenari).
///  - Donme noktasi (tahtanin sol alt kosesi) o kenara, zeminin ustune konur; donme sifirlanir, olcek esitlenir.
///    Tahta dik durur, kirik ucu yukarida; manivela acilinca saat yonunun tersine 90 derece donup sola, boslugun ustune yatar.
///  - Tahta boslugu karsilamaya yetmiyorsa boslugu kaplayacak kadar uzatilir (karsi kenara biraz biner).
/// Derlemeden sonra bir kez kendiliginden calisir. Elle: Tools > FarToHell > Kirik Tahtayi Bosluga Hizala
/// </summary>
public static class KirikTahtaBoslugaHizala
{
    private const string MapScenePath = "Assets/Scenes/Map1.unity";
    private const string PlankName = "Kirik Tahta";
    private const string Key = "FarToHell.KirikTahtaBoslugaHizala.v2";
    private static readonly Vector2 BodySize = new Vector2(0.66f, 7.0f);   // KirikTahtaManivelaSetup ile ayni (yerel birim)
    private const int SearchCells = 40;     // kenar ararken saga/sola en fazla kac hucre bakilsin
    private const float LandOverlap = 0.6f; // tahta karsi kenara en az bu kadar (hucre) binsin

    [InitializeOnLoadMethod]
    private static void Auto()
    {
        EditorApplication.delayCall += () =>
        {
            if (EditorPrefs.GetBool(Key, false)) return;
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            EditorPrefs.SetBool(Key, true);
            Debug.Log("[Kirik Tahta] " + Align());
        };
    }

    [MenuItem("Tools/FarToHell/Kirik Tahtayi Bosluga Hizala")]
    public static void Menu() => EditorUtility.DisplayDialog("Kirik Tahta", Align(), "Tamam");

    private static string Align()
    {
        var map = EditorSceneManager.GetSceneByPath(MapScenePath);
        bool wasLoaded = map.IsValid() && map.isLoaded;
        if (!wasLoaded) map = EditorSceneManager.OpenScene(MapScenePath, OpenSceneMode.Additive);
        bool wasDirty = wasLoaded && map.isDirty;
        try
        {
            var plank = map.GetRootGameObjects().FirstOrDefault(r => r.name == PlankName);
            if (plank == null) return "Map1'de \"" + PlankName + "\" bulunamadi.";
            Tilemap tm = null;
            foreach (var r in map.GetRootGameObjects())
            {
                var tc = r.GetComponentInChildren<TilemapCollider2D>(true);
                if (tc != null) { tm = tc.GetComponent<Tilemap>(); break; }
            }
            if (tm == null) return "Map1'de zemin tilemap'i bulunamadi.";

            // tahtanin su an GORUNDUGU yer (donmus/ters olsa da): govde dikdortgeninin dunyadaki merkezi
            var t = plank.transform;
            Vector3[] corners =
            {
                t.TransformPoint(new Vector3(0f, 0f)), t.TransformPoint(new Vector3(BodySize.x, 0f)),
                t.TransformPoint(new Vector3(0f, BodySize.y)), t.TransformPoint(new Vector3(BodySize.x, BodySize.y))
            };
            Vector3 center = new Vector3(corners.Average(c => c.x), corners.Average(c => c.y), 0f);
            var b = tm.cellBounds;
            var c0 = tm.WorldToCell(center);

            bool Tile(int x, int y) => tm.HasTile(new Vector3Int(x, y, 0));

            // bir sutunda, merkezin hizasindan asagi inerek ilk zemin yuzeyi (ustu bos dolu hucre)
            int SurfaceRow(int x)
            {
                int y = Mathf.Min(c0.y, b.yMax - 1);
                while (y >= b.yMin && Tile(x, y)) y++;            // merkez bir blogun icindeyse ustune cik
                while (y >= b.yMin && !Tile(x, y)) y--;
                return y >= b.yMin ? y : int.MinValue;
            }

            // en yakin "boslugun sag kenari": zemin hucresi, solu (ve sol ustu) bos
            int edgeCol = int.MinValue, edgeRow = 0;
            for (int d = 0; d <= SearchCells && edgeCol == int.MinValue; d++)
                foreach (int x in d == 0 ? new[] { c0.x } : new[] { c0.x + d, c0.x - d })
                {
                    if (x <= b.xMin || x >= b.xMax) continue;
                    int row = SurfaceRow(x);
                    if (row == int.MinValue) continue;
                    if (!Tile(x - 1, row) && !Tile(x - 1, row + 1) && !Tile(x - 2, row))
                    { edgeCol = x; edgeRow = row; break; }
                }
            if (edgeCol == int.MinValue)
                return "Tahtanin yakininda solunda bosluk olan bir zemin kenari bulunamadi. " +
                       "Tahtayi, sola dogru acilacagi boslugun sag kenarina yakin bir yere surukleyip tekrar calistir.";

            float edgeX = tm.CellToWorld(new Vector3Int(edgeCol, edgeRow, 0)).x;
            float floorY = tm.CellToWorld(new Vector3Int(edgeCol, edgeRow + 1, 0)).y;
            float cell = Mathf.Abs(tm.CellToWorld(new Vector3Int(1, 0, 0)).x - tm.CellToWorld(Vector3Int.zero).x);

            // boslugun genisligi: soldaki karsi kenara kadar (ayni yukseklikte ya da biraz alcakta zemin)
            float gap = -1f;
            for (int x = edgeCol - 1; x > b.xMin && x >= edgeCol - 200; x--)
                if (Tile(x, edgeRow) || Tile(x, edgeRow - 1))
                {
                    gap = edgeX - tm.CellToWorld(new Vector3Int(x + 1, edgeRow, 0)).x;
                    break;
                }

            // olcek: tahtanin boyu korunur (y olcegi), bosluga yetmiyorsa uzatilir
            float k = Mathf.Abs(t.lossyScale.y);
            if (k < 0.01f) k = 1f;
            bool stretched = false;
            if (gap > 0f && BodySize.y * k < gap + LandOverlap * cell)
            {
                k = (gap + LandOverlap * cell) / BodySize.y;
                stretched = true;
            }

            Undo.RecordObject(t, "Kirik Tahtayi Hizala");
            t.rotation = Quaternion.identity;
            t.localScale = new Vector3(k, k, 1f);
            t.position = new Vector3(edgeX, floorY, t.position.z);
            var body = t.Find("Govde");
            if (body != null)
            {
                Undo.RecordObject(body, "Kirik Tahtayi Hizala");
                body.localPosition = Vector3.zero; body.localRotation = Quaternion.identity; body.localScale = Vector3.one;
                var rb = body.GetComponent<Rigidbody2D>();
                if (rb != null) rb.rotation = 0f;
            }
            var sr = plank.GetComponent<SpriteRenderer>();
            if (sr != null) { Undo.RecordObject(sr, "Kirik Tahtayi Hizala"); sr.flipX = false; sr.flipY = false; }
            EditorUtility.SetDirty(plank);
            EditorSceneManager.MarkSceneDirty(map);

            float len = BodySize.y * k;
            string info = "Kirik tahta duzeltildi: donme 0, olcek esit (" + k.ToString("0.00") + "), boslugun sag kenarinda dik duruyor " +
                          "(x=" + edgeX.ToString("0.0") + ", zemin y=" + floorY.ToString("0.0") + ", boy " + len.ToString("0.0") + ").\n" +
                          "Manivela acilinca ekranda SOLA, boslugun ustune 90 derece yatar; ustunde yurunur.";
            if (gap > 0f)
                info += stretched
                    ? "\nBosluk " + gap.ToString("0.0") + " birim oldugu icin tahta karsi kenara binecek kadar uzatildi."
                    : "\nBosluk " + gap.ToString("0.0") + " birim, tahta " + len.ToString("0.0") + " birim: boslugu kapliyor.";
            else info += "\nSoldaki karsi kenar bulunamadi; tahtanin boyunu kontrol et.";

            if (!wasLoaded || !wasDirty) { EditorSceneManager.SaveScene(map); return info + "\nMap1 kaydedildi."; }
            return info + "\nMap1'de kaydedilmemis baska degisikliklerin vardi; hepsi icin Ctrl+S ile kaydet.";
        }
        finally
        {
            if (!wasLoaded) EditorSceneManager.CloseScene(map, true);
        }
    }
}
