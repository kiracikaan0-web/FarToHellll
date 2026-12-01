using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Demir hucreden iskeletlerin dusmesi. Dus() cagrilinca (manivelanin On Opened olayi):
///  hucre sarsilir, kilit kopar, alttaki kapak menteseden asagi acilir, iskeletler sirayla gercek fizikle duser.
///  Dusus siniri yoktur: nereye kadar bos ise oraya kadar duserler (cukur, alt kat...). Zemine carpinca
///  kafatasi, kaburga, leken ve kemiklerine dagilip yigin olurlar (toz, ses, sarsinti). Bos hucre sallanip durur.
/// Iskeletler ve kemikler oyuncuyu/dusmanlari itmez; sadece zeminle (ve kemikler birbiriyle) carpisir.
/// Bolum yeniden yuklenince (dinlenme / olum) hucre yine dolu baslar.
/// Kurulum: Tools > FarToHell > Map1'e Iskelet Hucresi Koy (manivelayla birlikte)
/// </summary>
public class HucreDusme : MonoBehaviour
{
    [Header("Parcalar (kurulum doldurur)")]
    [SerializeField] private Transform swingPivot;          // asma noktasi: hucre bunun etrafinda sallanir
    [SerializeField] private Transform hatch;               // alt kapak (mentese = kendi orijini)
    [SerializeField] private Transform lockPoint;           // kilidin oldugu yer (kivilcim)
    [SerializeField] private SpriteRenderer[] skeletons;    // hucredeki iskeletler
    [SerializeField] private Transform cageBottom;          // hucrenin alt kenari (iskelet bunun altina inince one gecer)

    [Header("Sprite'lar")]
    [SerializeField] private Sprite[] flailFrames;          // dusus/savrulma kareleri
    [SerializeField] private Sprite skullLit, skullDark, ribs, pelvis, armBone, legBone;

    [Header("Ayarlar")]
    [SerializeField] private LayerMask groundMask;
    [SerializeField, Min(0.1f)] private float gravityScale = 3.5f;
    [SerializeField] private int fallingOrder = -2;
    [SerializeField] private Color dustColor = new Color(0.95f, 0.85f, 0.65f, 1f);
    [Tooltip("Iskeletlerin birakilma gecikmeleri (sn, kapak acildiktan sonra). Bos = sirayla")]
    [SerializeField] private float[] releaseDelays = { 0.10f, 0.14f, 0.16f, 0.30f, 0.34f, 0.38f };

    private bool started;
    private float idleT;
    private Vector3[] homes;

    public bool Started => started;

    private void Awake()
    {
        if (groundMask.value == 0) groundMask = LayerMask.GetMask("Ground");
        homes = new Vector3[skeletons.Length];
        for (int i = 0; i < skeletons.Length; i++) if (skeletons[i] != null) homes[i] = skeletons[i].transform.localPosition;
    }

    private void Update()
    {
        if (started) return;
        // bekleme: hucre hafifce sallanir, iskeletler parmakliklarda tikirdar
        idleT += Time.deltaTime;
        if (swingPivot != null) swingPivot.localRotation = Quaternion.Euler(0, 0, 1.2f * Mathf.Sin(idleT * 1.6f));
        for (int i = 0; i < skeletons.Length; i++)
            if (skeletons[i] != null)
                skeletons[i].transform.localPosition = homes[i] + new Vector3(Mathf.Sin(idleT * 9f + i * 1.7f) * 0.02f, 0, 0);
    }

    /// <summary>Hucreyi acar, iskeletleri dusurur (bir kez). Manivelanin On Opened olayina baglanir.</summary>
    public void Dus()
    {
        if (started) return;
        started = true;
        StartCoroutine(Sequence());
    }

    private IEnumerator Sequence()
    {
        // 1) sert titreme
        for (float t = 0; t < 0.35f; t += Time.deltaTime)
        {
            if (swingPivot != null) swingPivot.localRotation = Quaternion.Euler(0, 0, 3.2f * Mathf.Sin(t * 70f));
            for (int i = 0; i < skeletons.Length; i++)
                if (skeletons[i] != null)
                    skeletons[i].transform.localPosition = homes[i] + new Vector3(Mathf.Sin(t * 45f + i) * 0.07f, Mathf.Abs(Mathf.Sin(t * 38f + i)) * 0.05f, 0);
            yield return null;
        }
        // 2) kilit kopar
        Vector2 lp = lockPoint != null ? (Vector2)lockPoint.position : (Vector2)transform.position;
        GameFeel.Burst(lp, 10, new Color(1f, 0.85f, 0.45f, 1f), 0f);
        GameFeel.PlaySound("HitEnemy", 0.6f);
        GameFeel.Shake(0.1f, 0.12f);
        StartCoroutine(HatchSwing());
        StartCoroutine(CageSwing());
        // 3) iskeletler sirayla
        float t0 = Time.time;
        var order = new List<int>();
        for (int i = 0; i < skeletons.Length; i++) order.Add(i);
        order.Sort((a, b) => Delay(a).CompareTo(Delay(b)));
        foreach (int i in order)
        {
            while (Time.time - t0 < Delay(i)) yield return null;
            if (skeletons[i] != null) Release(skeletons[i], i);
        }
    }

    private float Delay(int i) => releaseDelays != null && i < releaseDelays.Length ? releaseDelays[i] : 0.1f + i * 0.06f;

    private IEnumerator HatchSwing()
    {
        if (hatch == null) yield break;
        // menteseden asagi: once hizla 100 dereceye, sonra sonumlenerek 90'da sarkar
        for (float t = 0; t < 0.12f; t += Time.deltaTime) { float k = t / 0.12f; hatch.localRotation = Quaternion.Euler(0, 0, -100f * k * k); yield return null; }
        for (float t = 0; t < 1.6f; t += Time.deltaTime)
        {
            hatch.localRotation = Quaternion.Euler(0, 0, -(90f + 10f * Mathf.Cos(t * 18f) * Mathf.Exp(-t * 4.5f)));
            yield return null;
        }
        hatch.localRotation = Quaternion.Euler(0, 0, -90f);
    }

    private IEnumerator CageSwing()
    {
        if (swingPivot == null) yield break;
        for (float u = 0; u < 4f; u += Time.deltaTime)
        {
            swingPivot.localRotation = Quaternion.Euler(0, 0, -7f * Mathf.Sin(u * 7.5f) * Mathf.Exp(-u * 1.6f));
            yield return null;
        }
        swingPivot.localRotation = Quaternion.identity;
    }

    private void Release(SpriteRenderer s, int i)
    {
        var go = s.gameObject;
        go.transform.SetParent(null, true);
        go.layer = 2;   // Ignore Raycast: kilic/zemin kontrolu karismasin
        var rb = go.AddComponent<Rigidbody2D>();
        rb.gravityScale = gravityScale;
        rb.linearVelocity = new Vector2(Random.Range(-1.5f, 1.5f), -2f);
        rb.angularVelocity = Random.Range(-280f, 280f);
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        var col = go.AddComponent<CapsuleCollider2D>();
        col.size = new Vector2(1.3f, 3.2f);
        col.offset = new Vector2(0, 0.1f);
        col.excludeLayers = ~groundMask.value;   // dusen beden yalniz zemine carpar
        var f = go.AddComponent<DusenIskelet>();
        f.Init(this, flailFrames, cageBottom != null ? cageBottom.position.y : go.transform.position.y - 2f, fallingOrder, i);
    }

    // DusenIskelet zemine carpinca cagirir
    internal void Shatter(DusenIskelet body, Vector2 velocity)
    {
        var src = body.GetComponent<SpriteRenderer>();
        Vector3 at = body.transform.position;
        float rot = body.transform.eulerAngles.z;
        float sc = Mathf.Abs(body.transform.lossyScale.x);
        GameFeel.Burst(at, 14, dustColor, 0f);
        float camDist = Camera.main != null ? Mathf.Abs(Camera.main.transform.position.x - at.x) : 0f;
        if (camDist < 30f)
        {
            GameFeel.PlaySound("EnemyDeath", 0.5f);
            GameFeel.Shake(0.12f, 0.1f);
        }

        // parcalar: (sprite, yerel konum) - iskelet karesindeki yerleri (gogus orijinli, birim)
        var list = new (Sprite sp, Vector2 off, bool skull)[] {
            (skullLit, new Vector2(-0.07f, 1.1f), true), (ribs, Vector2.zero, false), (pelvis, new Vector2(0, -0.73f), false),
            (armBone, new Vector2(-0.6f, 0.2f), false), (armBone, new Vector2(0.6f, 0.2f), false),
            (legBone, new Vector2(-0.3f, -1.3f), false), (legBone, new Vector2(0.3f, -1.3f), false) };
        var mat = new PhysicsMaterial2D("Kemik") { friction = 0.7f, bounciness = 0.25f };
        int boneLayerMask = groundMask.value | (1 << 2);
        foreach (var p in list)
        {
            if (p.sp == null) continue;
            var go = new GameObject(p.skull ? "Kafatasi" : "Kemik");
            go.layer = 2;
            go.transform.position = at + Quaternion.Euler(0, 0, rot) * (Vector3)(p.off * sc);
            go.transform.rotation = Quaternion.Euler(0, 0, rot + Random.Range(-20f, 20f));
            go.transform.localScale = Vector3.one * sc;
            var r = go.AddComponent<SpriteRenderer>();
            r.sprite = p.sp; r.sortingLayerID = src.sortingLayerID; r.sortingOrder = fallingOrder;
            var rb = go.AddComponent<Rigidbody2D>();
            rb.gravityScale = gravityScale;
            rb.sharedMaterial = mat;
            rb.linearVelocity = new Vector2(velocity.x * 0.3f + Random.Range(-5f, 5f), Random.Range(4f, p.skull ? 11f : 9f));
            rb.angularVelocity = Random.Range(-720f, 720f);
            Collider2D c;
            if (p.skull) { var cc = go.AddComponent<CircleCollider2D>(); cc.radius = 0.6f; c = cc; }
            else c = go.AddComponent<BoxCollider2D>();   // sprite boyutuna kendiliginden oturur
            c.sharedMaterial = mat;
            c.excludeLayers = ~boneLayerMask;   // zemin + diger kemikler; oyuncu ve dusmanlar haric
            if (p.skull && skullDark != null) go.AddComponent<KemikKafatasi>().Init(skullDark, 1.4f);
        }
        Destroy(body.gameObject);
    }
}

/// <summary>Hucreden dusen butun iskelet: kollarini savurur, zemine carpinca HucreDusme.Shatter ile dagilir.</summary>
public class DusenIskelet : MonoBehaviour
{
    private HucreDusme owner; private Sprite[] frames; private SpriteRenderer sr; private Rigidbody2D rb;
    private float cageBottomY, start, startY; private int order, seed; private bool front, done;

    public void Init(HucreDusme o, Sprite[] f, float bottomY, int fallingOrder, int s)
    {
        owner = o; frames = f; cageBottomY = bottomY; order = fallingOrder; seed = s;
        sr = GetComponent<SpriteRenderer>(); rb = GetComponent<Rigidbody2D>(); start = Time.time; startY = transform.position.y;
    }

    private void Update()
    {
        if (done) return;
        if (frames != null && frames.Length > 0)
            sr.sprite = frames[(int)((Time.time - start) * 14f + seed) % frames.Length];
        // hucrenin icindeyken parmakliklarin arkasinda; altina inince one gecer
        if (!front && transform.position.y < cageBottomY) { front = true; sr.sortingOrder = order; }
        if (transform.position.y < startY - 400f) Destroy(gameObject);   // dipsiz bosluk
    }

    private void OnCollisionEnter2D(Collision2D c)
    {
        if (done || Time.time - start < 0.05f) return;
        done = true;
        owner.Shatter(this, c.relativeVelocity);
    }
}

/// <summary>Kafatasinin gozlerindeki kirmizi isik bir sure sonra soner.</summary>
public class KemikKafatasi : MonoBehaviour
{
    private Sprite dark; private float at;
    public void Init(Sprite d, float after) { dark = d; at = Time.time + after; }
    private void Update()
    {
        if (Time.time < at) return;
        var r = GetComponent<SpriteRenderer>(); if (r != null && dark != null) r.sprite = dark;
        Destroy(this);
    }
}
