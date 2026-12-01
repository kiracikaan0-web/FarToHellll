using UnityEngine;

/// <summary>
/// Kirik tahta. Dik bekler; Dus() cagrilinca (or. manivelanin On Opened olayi) sola dogru duser ve yerde kalir.
/// Collider "Govde" cocugundadir: donme noktasi tahtanin sol alt kosesi; animasyonun her karesindeki aciya gore doner.
/// Boylece dikken duvar gibi durur, duserken yolundakini iter, yatinca ustunde yurunur.
/// Kurulum: Tools > FarToHell > Kirik Tahtayi Manivelaya Bagla
/// </summary>
[RequireComponent(typeof(SpriteRenderer))]
public class KirikTahta : MonoBehaviour
{
    public const string FallTrigger = "Dus";

    [SerializeField] private Animator animator;
    [Tooltip("Collider'li cocuk (donme noktasi: tahtanin sol alt kosesi)")]
    [SerializeField] private Rigidbody2D body;
    [Tooltip("Dusme animasyonunun kareleri, sirayla")]
    [SerializeField] private Sprite[] frames;
    [Tooltip("Her karedeki dusus acisi (derece, sola). Sprite sheet ile ayni olmali.")]
    [SerializeField] private float[] angles =
        { 0f, 0.9f, 3.6f, 8.1f, 14.4f, 22.5f, 32.4f, 44.1f, 57.6f, 72.9f, 90f, 83f, 79f, 83f, 90f, 88f, 90f };

    private SpriteRenderer sr;
    private bool fallen;
    private float angle;
    private PolygonCollider2D poly;
    private Vector2[] corners;          // tahtanin dik halindeki dikdortgeni (yerel, donme noktasi = 0,0)
    private float appliedAngle = float.NaN;

    public bool HasFallen => fallen;

    private void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
        if (animator == null) animator = GetComponent<Animator>();

        // Tahta ekranda sola dussun diye donmemis ve esit olcekli olmali (Govde'nin fizik donmesi dunya acisini kullanir)
        float z = Mathf.DeltaAngle(0f, transform.eulerAngles.z);
        Vector3 s = transform.lossyScale;
        if (Mathf.Abs(z) > 1f || s.x < 0f || s.y < 0f || Mathf.Abs(s.x - s.y) > 0.01f * Mathf.Abs(s.y))
            Debug.LogWarning(name + ": kirik tahta donmus (" + z.ToString("0") + " derece) ya da esit olmayan olcekte; ekranda sola " +
                             "dogru dusmeyebilir. Tools > FarToHell > Kirik Tahtayi Bosluga Hizala ile duzelt.", this);

        SetupCollider();
    }

    /// <summary>
    /// Carpisma: Govde'deki kutu, tahtanin kendi yerel uzayinda poligona cevrilir. Boylece tahta sahnede dondurulmus
    /// (or. 180 derece) ya da esit olmayan olcekte olsa da collider tam gorunen tahtanin ustunde olur.
    /// Dusus acisi poligonun koselerini donme noktasi etrafinda dondurerek uygulanir.
    /// </summary>
    private void SetupCollider()
    {
        if (body == null)
        {
            // Govde yoksa olustur (zemin layer'inda, kinematik)
            var go = new GameObject("Govde");
            go.transform.SetParent(transform, false);
            int ground = LayerMask.NameToLayer("Ground");
            if (ground >= 0) go.layer = ground;
            body = go.AddComponent<Rigidbody2D>();
            body.bodyType = RigidbodyType2D.Kinematic;
        }
        Transform bt = body.transform;
        bt.localPosition = Vector3.zero; bt.localRotation = Quaternion.identity; bt.localScale = Vector3.one;

        Vector2 size = new Vector2(0.66f, 7f), off = size * 0.5f;
        var box = body.GetComponent<BoxCollider2D>();
        if (box != null) { size = box.size; off = box.offset; box.enabled = false; }
        Vector2 min = off - size * 0.5f, max = off + size * 0.5f;
        corners = new[] { new Vector2(min.x, min.y), new Vector2(max.x, min.y), new Vector2(max.x, max.y), new Vector2(min.x, max.y) };

        poly = body.GetComponent<PolygonCollider2D>();
        if (poly == null) poly = body.gameObject.AddComponent<PolygonCollider2D>();
        poly.isTrigger = false;
        ApplyAngle(0f);
    }

    private void ApplyAngle(float a)
    {
        if (poly == null || corners == null || a == appliedAngle) return;
        appliedAngle = a;
        float r = a * Mathf.Deg2Rad, c = Mathf.Cos(r), s = Mathf.Sin(r);
        var pts = new Vector2[corners.Length];
        for (int i = 0; i < corners.Length; i++)
            pts[i] = new Vector2(corners[i].x * c - corners[i].y * s, corners[i].x * s + corners[i].y * c);
        poly.SetPath(0, pts);
    }

    /// <summary>Tahtayi sola dusurur (bir kez).</summary>
    public void Dus()
    {
        if (fallen || animator == null) return;
        fallen = true;
        animator.SetTrigger(FallTrigger);
    }

    private void Update()
    {
        if (sr == null || frames == null) return;
        int i = System.Array.IndexOf(frames, sr.sprite);
        if (i >= 0 && i < angles.Length) angle = angles[i];
    }

    private void FixedUpdate()
    {
        // collider'i animasyondaki aciya getir (tahtanin kendi uzayinda: dondurulmus/olceklenmis tahtada da dogru yerde)
        ApplyAngle(angle);
    }
}
