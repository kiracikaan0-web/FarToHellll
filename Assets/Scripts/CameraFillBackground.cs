using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>
/// Arka plan resmini kameraya kilitler ve ekrani kaplayacak sekilde olcekler (en-boy orani korunur, bos kenar kalmaz).
///
/// Editorde (Play kapaliyken) normal objeler gibi ayarlanir:
///  - Move araciyla (W) surukle: resim kameraya gore o kadar kayar (Offset'e yazilir)
///  - Scale araciyla (R) ya da Transform Scale ile buyut/kucult: Size'a yazilir (1 = ekrani tam kaplar)
/// Oyunda bu ayarlar korunur, resim kamerayla birlikte gider.
/// </summary>
[ExecuteAlways]
[RequireComponent(typeof(SpriteRenderer))]
public class CameraFillBackground : MonoBehaviour
{
    [Header("Haritaya oturt")]
    [Tooltip("Acik: resim kameraya kilitlenmez, dunyada sabit durur ve zemin tilemap'inin dis sinirlarini TAM kaplar (kenarlarina oturur).")]
    [SerializeField] private bool fitToTilemap = false;
    [Tooltip("Bos birakilirsa sahnedeki collider'li (zemin) tilemap kullanilir")]
    [SerializeField] private Tilemap fitTarget;
    [Tooltip("Acik: resmin en-boy orani korunur (tasan kisim kirpilmaz, hafif disari tasar). Kapali: tam kenarlara gerilir.")]
    [SerializeField] private bool keepAspect = false;
    [Tooltip("Sinirlarin disina ne kadar tassin (her kenardan, dunya birimi)")]
    [SerializeField] private float margin = 0f;

    [Header("Kameraya kilitli (haritaya oturt kapaliyken)")]
    [Tooltip("Bos birakilirsa Main Camera kullanilir")]
    [SerializeField] private Camera targetCamera;
    [Tooltip("Kameradan ne kadar geride dursun (z)")]
    [SerializeField] private float depth = 20f;
    [Tooltip("Boyut: 1 = ekrani tam kaplar, 1.5 = yarim kat buyuk. Scale araciyla surukleyince de degisir.")]
    [SerializeField, Min(1f)] private float overscan = 1.02f;
    [Tooltip("Kameranin ortasina gore kayma (dunya birimi). Move araciyla surukleyince de degisir.")]
    [SerializeField] private Vector2 offset = Vector2.zero;

    private SpriteRenderer sr;
    private Vector3 lastPos, lastScale;
    private bool placed;
    private bool compressed;

    private void OnEnable() { sr = GetComponent<SpriteRenderer>(); placed = false; Fit(); }
    private void LateUpdate() => Fit();

    /// <summary>Resmi zemin tilemap'inin dunyadaki sinirlarina oturtur. Tilemap bulunamazsa false (kamera moduna duser).</summary>
    private bool FitTilemap()
    {
        if (sr == null || sr.sprite == null) return false;
        if (fitTarget == null)
        {
            foreach (var tc in FindObjectsByType<TilemapCollider2D>(FindObjectsSortMode.None))
                if (tc.gameObject.scene == gameObject.scene) { fitTarget = tc.GetComponent<Tilemap>(); break; }
            if (fitTarget == null) return false;
        }
#if UNITY_EDITOR
        if (!Application.isPlaying && !compressed) { fitTarget.CompressBounds(); compressed = true; }   // bos hucreler sinira sayilmasin (bir kez)
#endif
        var lb = fitTarget.localBounds;
        if (lb.size.x <= 0f || lb.size.y <= 0f) return false;
        Vector3 min = fitTarget.transform.TransformPoint(lb.min), max = fitTarget.transform.TransformPoint(lb.max);
        float bw = Mathf.Abs(max.x - min.x) + margin * 2f, bh = Mathf.Abs(max.y - min.y) + margin * 2f;
        Vector2 s = sr.sprite.bounds.size;
        float kx = bw / s.x, ky = bh / s.y;
        if (keepAspect) { float k = Mathf.Max(kx, ky); kx = ky = k; }
        // sprite pivotu ortada degilse de dogru otursun
        Vector2 pivotOff = new Vector2(sr.sprite.bounds.center.x * kx, sr.sprite.bounds.center.y * ky);
        Vector3 c = (min + max) * 0.5f;
        transform.rotation = Quaternion.identity;
        transform.localScale = new Vector3(kx, ky, 1f);
        transform.position = new Vector3(c.x - pivotOff.x, c.y - pivotOff.y, transform.position.z);
        lastPos = transform.position; lastScale = transform.localScale; placed = true;
        return true;
    }

    private void Fit()
    {
        if (fitToTilemap && FitTilemap()) return;
        var cam = targetCamera != null ? targetCamera : Camera.main;
        if (cam == null || sr == null || sr.sprite == null) return;
        Vector2 s = sr.sprite.bounds.size;
        if (s.x <= 0f || s.y <= 0f) return;

        float h = cam.orthographic ? cam.orthographicSize * 2f : 2f * depth * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
        float w = h * cam.aspect;
        float cover = Mathf.Max(w / s.x, h / s.y);            // ekrani tam kaplayan olcek
        Vector3 c = cam.transform.position;

        // editorde elle tasindi / olceklendiyse onu ayar olarak al (yoksa her kare geri cekilirdi)
        if (!Application.isPlaying && placed)
        {
            bool changed = false;
            if ((transform.position - lastPos).sqrMagnitude > 1e-8f)
            { offset = new Vector2(transform.position.x - c.x, transform.position.y - c.y); changed = true; }
            if ((transform.localScale - lastScale).sqrMagnitude > 1e-8f)
            { overscan = Mathf.Max(1f, Mathf.Abs(transform.localScale.x) / cover); changed = true; }
#if UNITY_EDITOR
            if (changed) UnityEditor.EditorUtility.SetDirty(this);   // sahneyle birlikte kaydedilsin
#endif
        }

        // Not: cok kaydirirsan kenarda kamera rengi (koyu) gorunebilir; Size'i buyutursen kapanir
        float k = cover * Mathf.Max(1f, overscan);
        transform.position = new Vector3(c.x + offset.x, c.y + offset.y, c.z + depth);
        transform.rotation = Quaternion.identity;
        transform.localScale = new Vector3(k, k, 1f);
        lastPos = transform.position; lastScale = transform.localScale; placed = true;
    }
}
