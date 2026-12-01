using System.Collections;
using UnityEngine;

/// <summary>
/// Kirilabilir sus (kaburga vb.): kilicla vurulunca kirilir.
/// Kirilma animasyonu: sarsilip ezilir, devrilerek soner; etrafa donerek dusen kemik parcalari ve kemik tozu sacilir.
/// Kilic vurusu (PlayerCombat) Health bulamayinca SendMessage("TakeDamage") cagirir; bu script onu yakalar.
/// Health kullanmaz: can calma vb. dusman etkileri tetiklenmez. Bolum yeniden yuklenince (dinlenme / olum) geri gelir.
/// Carpismaz (trigger): oyuncuyu engellemez.
/// </summary>
[RequireComponent(typeof(SpriteRenderer))]
public class BreakableProp : MonoBehaviour
{
    [Tooltip("Kac vurusta kirilsin")]
    [SerializeField, Min(1)] private int hitsToBreak = 1;
    [Tooltip("Etrafa sacilan kemik parcalari (bos = kendi sprite'inin kucultulmus kopyalari)")]
    [SerializeField] private Sprite[] shardSprites;
    [SerializeField, Min(0)] private int shardCount = 6;
    [SerializeField] private Color dustColor = new Color(0.92f, 0.86f, 0.72f, 1f);

    private SpriteRenderer sr;
    private int hits;
    private bool broken;

    private void Awake() => sr = GetComponent<SpriteRenderer>();

    public void Setup(Sprite[] shards) => shardSprites = shards;

    // PlayerCombat: col.SendMessageUpwards("TakeDamage", dmg)
    public void TakeDamage(int amount)
    {
        if (broken) return;
        hits++;
        if (hits < hitsToBreak) { StartCoroutine(Wobble()); return; }
        Break();
    }

    private void Break()
    {
        broken = true;
        foreach (var c in GetComponents<Collider2D>()) c.enabled = false;
        float k = Mathf.Abs(transform.lossyScale.y);
        Vector2 center = sr != null ? (Vector2)sr.bounds.center : (Vector2)transform.position;
        GameFeel.Burst(center, 18, dustColor, 0f);
        GameFeel.PlaySound("HitEnemy", 0.7f);
        GameFeel.Shake(0.12f, 0.08f);
        for (int i = 0; i < shardCount; i++) SpawnShard(center, k, i);
        StartCoroutine(Collapse());
    }

    private void SpawnShard(Vector2 at, float k, int i)
    {
        var go = new GameObject("KemikParcasi");
        go.transform.position = at + Random.insideUnitCircle * 0.4f * k;
        var s = go.AddComponent<SpriteRenderer>();
        bool own = shardSprites == null || shardSprites.Length == 0;
        s.sprite = own ? sr.sprite : shardSprites[i % shardSprites.Length];
        s.sortingLayerID = sr.sortingLayerID;
        s.sortingOrder = sr.sortingOrder + 1;
        s.color = sr.color;
        float sc = own ? Random.Range(0.18f, 0.3f) : Random.Range(0.55f, 0.85f);
        go.transform.localScale = Vector3.one * sc * Mathf.Abs(transform.lossyScale.x);
        go.transform.rotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
        var f = go.AddComponent<ShardFly>();
        f.Init(new Vector2(Random.Range(-3.5f, 3.5f), Random.Range(3f, 7f)) * Mathf.Max(0.5f, k * 0.5f), Random.Range(-540f, 540f), Random.Range(0.7f, 1.1f), 14f * Mathf.Max(0.5f, k * 0.5f));
    }

    /// <summary>Ana parca: kisa sarsinti + ezilme, sonra yana devrilip soner.</summary>
    private IEnumerator Collapse()
    {
        Vector3 s0 = transform.localScale, p0 = transform.position; Quaternion r0 = transform.rotation;
        Color c0 = sr != null ? sr.color : Color.white;
        float side = Random.value < 0.5f ? -1f : 1f;
        const float shake = 0.08f, fall = 0.4f;
        for (float t = 0f; t < shake; t += Time.deltaTime)
        {
            transform.position = p0 + (Vector3)(Random.insideUnitCircle * 0.06f);
            transform.localScale = new Vector3(s0.x * 1.08f, s0.y * 0.9f, s0.z);
            yield return null;
        }
        transform.position = p0;
        for (float t = 0f; t < fall; t += Time.deltaTime)
        {
            float k = t / fall;
            transform.localScale = new Vector3(s0.x * (1.08f + 0.1f * k), s0.y * (0.9f - 0.45f * k), s0.z);
            transform.rotation = r0 * Quaternion.Euler(0f, 0f, side * 25f * k);
            if (sr != null) sr.color = new Color(c0.r, c0.g, c0.b, c0.a * (1f - k));
            yield return null;
        }
        gameObject.SetActive(false);
    }

    private IEnumerator Wobble()
    {
        Vector3 p0 = transform.position;
        for (float t = 0f; t < 0.12f; t += Time.deltaTime) { transform.position = p0 + (Vector3)(Random.insideUnitCircle * 0.05f); yield return null; }
        transform.position = p0;
    }
}

/// <summary>Kirilan susten sacilan parca: yercekimiyle ucar, doner, soner.</summary>
internal class ShardFly : MonoBehaviour
{
    private Vector2 vel; private float spin, life, start, gravity; private SpriteRenderer s; private Color c;
    public void Init(Vector2 v, float spinDeg, float lifeSec, float g) { vel = v; spin = spinDeg; life = lifeSec; gravity = g; start = Time.time; s = GetComponent<SpriteRenderer>(); c = s.color; }
    private void Update()
    {
        float t = (Time.time - start) / life;
        if (t >= 1f) { Destroy(gameObject); return; }
        vel.y -= gravity * Time.deltaTime;
        transform.position += (Vector3)(vel * Time.deltaTime);
        transform.Rotate(0f, 0f, spin * Time.deltaTime);
        if (s != null) s.color = new Color(c.r, c.g, c.b, c.a * (1f - t * t));
    }
}
