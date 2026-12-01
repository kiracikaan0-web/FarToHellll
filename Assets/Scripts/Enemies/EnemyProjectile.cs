using UnityEngine;

/// <summary>
/// Dusman mermisi (Skeleton2'nin kemigi): duz bir cizgide gider, donerek ucar.
/// Oyuncuya carpinca hasar verir ve kaybolur; zemine/duvara carpinca kaybolur.
/// Oyuncu dash atiyorsa (i-frame) icinden gecer.
///
/// Isabet kontrolu her karede kemigin gidecegi yol boyunca yapilir (CircleCast). Sadece trigger olayina guvenilmez:
/// kemik pozisyonu dogrudan degistirilerek hareket ettigi icin fizik motoru onu "duruyor" sayar; oyuncu kipirdamadan
/// dururken onun Rigidbody'si uyur ve trigger hic tetiklenmez (kemik oyuncunun icinden gecerdi).
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class EnemyProjectile : MonoBehaviour
{
    [SerializeField, Min(0.1f)] private float lifetime = 3f;
    [Tooltip("Saniyede donme acisi")]
    [SerializeField] private float spinSpeed = 720f;
    [SerializeField, Min(0f)] private float knockback = 6f;
    [Tooltip("Bu katmanlara carpinca kaybolur (zemin/duvar)")]
    [SerializeField] private LayerMask blockLayers = 1 << 6;
    [Tooltip("Duvar kontrolu yaricapi")]
    [SerializeField, Min(0.01f)] private float radius = 0.3f;

    private Vector2 velocity;
    private int damage;
    private GameObject owner;
    private float dieAt;
    private bool launched;
    private float hitRadius;
    private readonly RaycastHit2D[] hits = new RaycastHit2D[16];

    public void Launch(Vector2 direction, float speed, int dmg, GameObject source)
    {
        velocity = direction.normalized * speed;
        damage = dmg;
        owner = source;
        dieAt = Time.time + lifetime;
        launched = true;
        if (direction.x > 0f) spinSpeed = -Mathf.Abs(spinSpeed); // gittigi yone dogru donsun

        // Oyuncuya isabet yaricapi: kemigin collider'i (olcekle birlikte)
        // (bounds yerine kendi degeri x olcek: olusturulduğu karede bounds henuz yeni olcegi gostermeyebilir)
        Vector3 s = transform.lossyScale;
        float k = Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.y));
        var circle = GetComponent<CircleCollider2D>();
        var box = GetComponent<BoxCollider2D>();
        hitRadius = circle != null ? circle.radius * k
                  : box != null ? Mathf.Max(box.size.x, box.size.y) * 0.5f * k
                  : radius * k;
        // Yedek trigger olayi icin de uyumasin
        var rb = GetComponent<Rigidbody2D>();
        if (rb != null) rb.sleepMode = RigidbodySleepMode2D.NeverSleep;
    }

    private void Update()
    {
        if (!launched) return;
        Vector2 pos = transform.position;
        Vector2 step = velocity * Time.deltaTime;
        float dist = step.magnitude;
        Vector2 dir = dist > 0f ? step / dist : Vector2.right;

        // 1) Oyuncuya isabet: bu karede gidecegi yol boyunca (hizliyken icinden gecmesin)
        int n = Physics2D.CircleCastNonAlloc(pos, hitRadius, dir, hits, dist);
        for (int i = 0; i < n; i++)
            if (TryHit(hits[i].collider)) return;

        // 2) Duvar/zemin kontrolu
        var wall = Physics2D.CircleCast(pos, radius, dir, dist, blockLayers);
        if (wall.collider != null && (owner == null || !wall.collider.transform.IsChildOf(owner.transform)))
        {
            Destroy(gameObject);
            return;
        }

        transform.position = pos + step;
        transform.Rotate(0f, 0f, spinSpeed * Time.deltaTime);
        if (Time.time >= dieAt) Destroy(gameObject);
    }

    // Yedek: fizik motoru trigger bildirirse de ayni isabet
    private void OnTriggerEnter2D(Collider2D other) => TryHit(other);

    /// <summary>Carpilan sey oyuncuysa hasar verir ve kemik kaybolur. Dash ile kacildiysa (hasar engellendiyse) yoluna devam eder.</summary>
    private bool TryHit(Collider2D other)
    {
        if (!launched || other == null || other.isTrigger) return false;
        if (owner != null && other.transform.IsChildOf(owner.transform)) return false;
        var player = other.GetComponentInParent<PlayerMovement>();
        if (player == null) return false;
        var h = player.GetComponent<Health>();
        if (h != null && h.TakeDamage(new DamageInfo(damage, transform.position, knockback)))
        {
            launched = false;
            Destroy(gameObject);
            return true;
        }
        return false;
    }
}
