using System.Collections;
using UnityEngine;

/// <summary>
/// Lav Slime dusmani: yerde surunur.
///  - Devriye: baslangic noktasinin iki yaninda yavasca surunur; ucuruma ya da duvara gelince doner
///  - Oyuncuyu gorunce (ayni katta, arada duvar yoksa) ona dogru daha hizli surunur
///  - Degince oyuncu hasar alir (EnemyBody temas hasari); govdesi sicak oldugu icin dokunmak yakar
///  - Vurulunca kisa sersemler; olunce yayilip soner
/// Surunme animasyonunun hizi gercek hareket hizina gore ayarlanir (yerinde kaymaz).
/// Yapi: kok (Rigidbody2D, govde CapsuleCollider2D, tum govdeyi saran hasar alani (trigger), Health, EnemyBody, can bari, bu script)
///       + "Visual" (SpriteRenderer, Animator: "Crawl"). Sprite saga bakacak sekilde cizildi (kafasi sagdaki yuksek kisim).
/// Kurulum: Tools > FarToHell > Dusman Ekle: Lav Slime
/// </summary>
[RequireComponent(typeof(Rigidbody2D), typeof(Health))]
public class LavaSlimeEnemy : MonoBehaviour
{
    private enum State { Patrol, Chase, Stagger, Dead }

    [Header("Hareket")]
    [SerializeField, Min(0f)] private float patrolSpeed = 1.6f;
    [SerializeField, Min(0f)] private float chaseSpeed = 3.4f;
    [Tooltip("Baslangic noktasinin iki yanina kac birim devriye gezsin")]
    [SerializeField, Min(0f)] private float patrolDistance = 6f;
    [SerializeField, Min(0f)] private float patrolWait = 0.8f;
    [SerializeField] private LayerMask groundLayer = 1 << 6;
    [Tooltip("Animasyonun normal hizda oynadigi yurume hizi (birim/sn). Daha hizli giderken animasyon da hizlanir.")]
    [SerializeField, Min(0.1f)] private float animReferenceSpeed = 2f;

    [Header("Algilama")]
    [SerializeField, Min(0f)] private float sightRange = 16f;
    [Tooltip("Oyuncu bundan yuksekte/alcakta ise kovalamaz (ayni kat)")]
    [SerializeField, Min(0f)] private float verticalSight = 4f;
    [SerializeField, Min(0f)] private float loseRange = 24f;
    [SerializeField, Min(0f)] private float loseTime = 2f;

    [Header("Vurulunca")]
    [SerializeField, Min(0f)] private float staggerDuration = 0.3f;
    [SerializeField, Min(0f)] private float knockbackMultiplier = 0.8f;

    [Header("Olum")]
    [SerializeField, Min(0f)] private float deathFadeTime = 1f;

    private Rigidbody2D rb;
    private Health health;
    private Animator animator;
    private SpriteRenderer sr;
    private Transform player;
    private Health playerHealth;

    private State state = State.Patrol;
    private float startX;
    private int dir = 1;           // 1 sag (sprite'in baktigi yon)
    private float waitUntil, lastSeen = -100f, staggerEnd;
    private float moveX;

    private float K => Mathf.Abs(transform.lossyScale.y);

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        rb.freezeRotation = true;
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;
        health = GetComponent<Health>();
        animator = GetComponentInChildren<Animator>();
        sr = GetComponentInChildren<SpriteRenderer>();
        if (GetComponent<EnemyBody>() == null) gameObject.AddComponent<EnemyBody>();
        startX = transform.position.x;
    }

    private void OnEnable() { health.Damaged += OnDamaged; health.Died += OnDied; }
    private void OnDisable() { health.Damaged -= OnDamaged; health.Died -= OnDied; }

    private void Start() => FindPlayer();

    private void FindPlayer()
    {
        var p = FindAnyObjectByType<PlayerMovement>();
        if (p == null) return;
        player = p.transform;
        playerHealth = p.GetComponent<Health>();
    }

    private void Update()
    {
        if (state == State.Dead) return;
        if (player == null) FindPlayer();
        bool alive = player != null && (playerHealth == null || !playerHealth.IsDead);
        moveX = 0f;

        switch (state)
        {
            case State.Patrol:
                if (alive && CanSee()) { state = State.Chase; lastSeen = Time.time; break; }
                Patrol();
                break;
            case State.Chase:
                if (!alive) { state = State.Patrol; break; }
                if (CanSee()) lastSeen = Time.time;
                float dx = player.position.x - transform.position.x;
                if (Mathf.Abs(dx) > loseRange * K && Time.time - lastSeen > loseTime) { state = State.Patrol; startX = transform.position.x; break; }
                int want = dx > 0 ? 1 : -1;
                dir = want;
                if (Mathf.Abs(dx) > 0.4f * K && !Blocked(dir)) moveX = dir * chaseSpeed * K;
                break;
            case State.Stagger:
                if (Time.time >= staggerEnd) state = alive ? State.Chase : State.Patrol;
                break;
        }

        // sprite SAGA bakiyor (kafasi sagdaki yuksek kisim): sola giderken TUM obje cevrilir (collider'lar da sekle uygun doner)
        var ls = transform.localScale;
        float wantX = Mathf.Abs(ls.x) * (dir > 0 ? 1f : -1f);
        if (!Mathf.Approximately(ls.x, wantX)) transform.localScale = new Vector3(wantX, ls.y, ls.z);
        // surunme animasyonu hareket hizina gore (dururken cok yavas nefes alir gibi)
        if (animator != null)
        {
            float v = Mathf.Abs(rb.linearVelocity.x) / Mathf.Max(0.01f, K);
            animator.speed = Mathf.Max(0.35f, v / animReferenceSpeed);
        }
    }

    private void FixedUpdate()
    {
        if (state == State.Dead || state == State.Stagger) return;
        rb.linearVelocity = new Vector2(moveX, rb.linearVelocity.y);
    }

    private void Patrol()
    {
        if (Time.time < waitUntil) return;
        float target = startX + dir * patrolDistance * K;
        bool reached = dir > 0 ? transform.position.x >= target : transform.position.x <= target;
        if (reached || Blocked(dir)) { dir = -dir; waitUntil = Time.time + patrolWait; return; }
        moveX = dir * patrolSpeed * K;
    }

    /// <summary>Onunde duvar ya da ucurum var mi.</summary>
    private bool Blocked(int d)
    {
        Vector2 p = transform.position;
        float k = K;
        if (Physics2D.Raycast(p + Vector2.up * 0.6f * k, new Vector2(d, 0f), 1.9f * k, groundLayer).collider != null) return true;
        var floor = Physics2D.Raycast(p + new Vector2(d * 1.7f * k, 0.3f * k), Vector2.down, 1.2f * k, groundLayer);
        return floor.collider == null;
    }

    private bool CanSee()
    {
        if (player == null) return false;
        Vector2 to = player.position - transform.position;
        if (Mathf.Abs(to.x) > sightRange * K || Mathf.Abs(to.y) > verticalSight * K) return false;
        Vector2 eye = (Vector2)transform.position + Vector2.up * 1.2f * K;
        return Physics2D.Linecast(eye, (Vector2)player.position + Vector2.up * 1.5f, groundLayer).collider == null;
    }

    private void OnDamaged(DamageInfo info)
    {
        if (state == State.Dead) return;
        state = State.Stagger;
        staggerEnd = Time.time + staggerDuration;
        if (info.knockback > 0f)
        {
            float d = Mathf.Sign(transform.position.x - info.sourcePosition.x);
            rb.linearVelocity = new Vector2(d * info.knockback * knockbackMultiplier, rb.linearVelocity.y + 1f);
        }
        if (player != null) { lastSeen = Time.time; dir = player.position.x > transform.position.x ? 1 : -1; }
    }

    private void OnDied()
    {
        state = State.Dead;
        if (animator != null) animator.speed = 0f;
        foreach (var c in GetComponents<Collider2D>()) if (c.isTrigger) c.enabled = false;
        rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
        StartCoroutine(DeathRoutine());
    }

    private IEnumerator DeathRoutine()
    {
        // eriyip yayilir ve soner
        float t = 0f;
        Color start = sr != null ? sr.color : Color.white;
        Vector3 s0 = sr != null ? sr.transform.localScale : Vector3.one;
        while (t < deathFadeTime)
        {
            t += Time.deltaTime;
            float k = t / deathFadeTime;
            if (sr != null)
            {
                sr.transform.localScale = new Vector3(s0.x * (1f + 0.5f * k), s0.y * (1f - 0.7f * k), s0.z);
                sr.color = new Color(start.r, start.g * (1f - 0.5f * k), start.b * (1f - 0.5f * k), 1f - k);
            }
            yield return null;
        }
        Destroy(gameObject);
    }

    private void OnDrawGizmosSelected()
    {
        float k = Mathf.Abs(transform.lossyScale.y);
        Gizmos.color = new Color(1f, 0.85f, 0.2f, 0.5f);
        Gizmos.DrawWireCube(transform.position + Vector3.up * 1.5f * k, new Vector3(sightRange * 2f * k, verticalSight * 2f * k, 0f));
        Gizmos.color = new Color(0.3f, 1f, 0.4f, 0.6f);
        float cx = Application.isPlaying ? startX : transform.position.x;
        Gizmos.DrawLine(new Vector3(cx - patrolDistance * k, transform.position.y), new Vector3(cx + patrolDistance * k, transform.position.y));
    }
}
