using System.Collections;
using UnityEngine;

/// <summary>
/// Ucan Kafatasi (kanatli, boynuzlu kafatasi) dusmani:
///  - Baslangic noktasi etrafinda havada suzulerek devriye gezer (yukari asagi hafif salinir).
///  - Oyuncuyu 360 derece (45 birimden) fark edince dogrudan ona ucar; yakinlasinca kisa bir hazirlikla ustune atilip carpar,
///    geri seker ve hemen tekrar carpar (surekli carparak hasar verir). Dalis sirasinda ve govdesine degince oyuncu hasar alir (EnemyBody temas hasari + dalis hasari).
///  - Duvarlarin/zeminin icinden gecmez (fizik collider'i var), yercekimi yoktur.
///  - Vurulunca kisa sersemler ve geri savrulur; olunce yere duser ve soner.
///
/// Yapi: kok obje (Rigidbody2D, CircleCollider2D govde, CapsuleCollider2D kanatlari da saran hasar alani (trigger),
/// Health, EnemyBody, EnemyHealthBar, bu script) + "Visual" alt objesi (SpriteRenderer, Animator: "Fly").
/// Kurulum: Tools > FarToHell > Dusman Ekle: Ucan Kafatasi
/// Sahnede secince: sari = gorme mesafesi, yesil = devriye alani.
/// </summary>
[RequireComponent(typeof(Rigidbody2D), typeof(Health))]
public class FlyingSkullEnemy : MonoBehaviour
{
    private enum State { Patrol, Chase, WindUp, Dive, Recover, Stagger, Dead }

    [Header("Ucus")]
    [SerializeField, Min(0f)] private float patrolSpeed = 2f;
    [Tooltip("Baslangic noktasinin iki yanina kac birim devriye gezsin")]
    [SerializeField, Min(0f)] private float patrolDistance = 4f;
    [SerializeField, Min(0f)] private float chaseSpeed = 9f;
    [Tooltip("Hizlanma (birim/sn^2): yumusak donusler icin")]
    [SerializeField, Min(0.1f)] private float acceleration = 20f;
    [Tooltip("Havada yukari asagi salinma miktari ve hizi")]
    [SerializeField, Min(0f)] private float bobAmount = 0.35f;
    [SerializeField, Min(0f)] private float bobSpeed = 2.6f;
    [SerializeField] private LayerMask groundLayer = 1 << 6;

    [Header("Algilama")]
    [Tooltip("Oyuncuyu her yonde bu mesafeden fark eder (arada duvar yoksa)")]
    [SerializeField, Min(0f)] private float sightRange = 45f;
    [Tooltip("Oyuncu bundan uzaklasirsa bir sure sonra devriyeye doner")]
    [SerializeField, Min(0f)] private float loseRange = 55f;
    [SerializeField, Min(0f)] private float loseTime = 3f;

    [Header("Dalis saldirisi")]
    [Tooltip("Oyuncu bu kadar yakindaysa (ve arada duvar yoksa) uzerine carpmak icin atilir")]
    [SerializeField, Min(0f)] private float ramRange = 14f;
    [Tooltip("Carptiktan sonra geri sekme hizi")]
    [SerializeField, Min(0f)] private float bounceSpeed = 7f;
    [SerializeField, Min(0f)] private float windUpTime = 0.2f;
    [SerializeField, Min(0f)] private float diveSpeed = 20f;
    [SerializeField, Min(0.1f)] private float diveMaxTime = 0.7f;
    [SerializeField, Min(0f)] private float recoverTime = 0.35f;
    [SerializeField, Min(0f)] private float diveCooldown = 0.35f;
    [SerializeField, Min(0)] private int diveDamage = 14;
    [SerializeField, Min(0f)] private float diveKnockback = 8f;

    [Header("Vurulunca")]
    [SerializeField, Min(0f)] private float staggerDuration = 0.3f;
    [SerializeField, Min(0f)] private float knockbackMultiplier = 1.2f;

    [Header("Olum")]
    [SerializeField, Min(0f)] private float deathFadeTime = 1.2f;

    private Rigidbody2D rb;
    private Health health;
    private Animator animator;
    private SpriteRenderer sr;
    private Transform visual;
    private Transform player;
    private Health playerHealth;
    private Collider2D playerCol;

    private State state = State.Patrol;
    private Vector2 home;
    private int patrolDir = 1;
    private float lastSeen = -100f;
    private float stateStart, nextDiveTime;
    private Vector2 desiredVel;
    private Vector2 diveDir;
    private bool diveHit;
    private float staggerEnd;
    private float bobPhase;
    private Vector3 visualBase;

    private float K => Mathf.Abs(transform.lossyScale.y);
    public bool IsAggro => state != State.Patrol && state != State.Dead;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        rb.gravityScale = 0f;
        rb.freezeRotation = true;
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;
        health = GetComponent<Health>();
        animator = GetComponentInChildren<Animator>();
        sr = GetComponentInChildren<SpriteRenderer>();
        visual = sr != null ? sr.transform : null;
        if (visual != null) visualBase = visual.localPosition;
        if (GetComponent<EnemyBody>() == null) gameObject.AddComponent<EnemyBody>();
        home = transform.position;
        bobPhase = Random.value * 10f;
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
        playerCol = p.GetComponent<Collider2D>();
    }

    private Vector2 PlayerCenter => playerCol != null ? (Vector2)playerCol.bounds.center : (Vector2)player.position + Vector2.up * 1.5f;

    // ---------------- Karar ----------------
    private void Update()
    {
        if (state == State.Dead) return;
        if (player == null) FindPlayer();
        bool alive = player != null && (playerHealth == null || !playerHealth.IsDead);
        desiredVel = Vector2.zero;

        switch (state)
        {
            case State.Patrol:
                Patrol();
                if (alive && CanSee()) { state = State.Chase; lastSeen = Time.time; nextDiveTime = Mathf.Max(nextDiveTime, Time.time + 0.6f); }
                break;
            case State.Chase: Chase(alive); break;
            case State.WindUp:
                // hazirlik: hafif geri cekilip titrer
                desiredVel = -diveDir * 1.5f * K;
                if (Time.time - stateStart >= windUpTime) BeginDive();
                break;
            case State.Dive:
                desiredVel = diveDir * diveSpeed * K;
                if (!diveHit) TryDiveHit();
                if (Time.time - stateStart >= diveMaxTime) Enter(State.Recover);
                break;
            case State.Recover:
                // carptiktan / iskaladiktan sonra geri sek ve hemen tekrar saldir
                desiredVel = Vector2.zero;
                if (Time.time - stateStart >= recoverTime) Enter(alive ? State.Chase : State.Patrol);
                break;
            case State.Stagger:
                if (Time.time >= staggerEnd) Enter(alive ? State.Chase : State.Patrol);
                break;
        }

        // yone don (dalista dalis yonune, digerlerinde gidis yonune / oyuncuya)
        float lookX = state == State.Dive || state == State.WindUp ? diveDir.x
                    : (IsAggro && player != null ? player.position.x - transform.position.x : desiredVel.x);
        if (Mathf.Abs(lookX) > 0.05f) Face(lookX > 0f ? 1 : -1);

        // kanat cirpma hizi: dalista hizli
        if (animator != null) animator.speed = state == State.Dive ? 1.7f : state == State.WindUp ? 1.4f : 1f;

        // gorsel salinma (fizikten bagimsiz)
        if (visual != null && state != State.Dive)
            visual.localPosition = visualBase + Vector3.up * (Mathf.Sin((Time.time + bobPhase) * bobSpeed) * bobAmount / Mathf.Max(0.01f, K) * 0.5f);
    }

    private void FixedUpdate()
    {
        if (state == State.Dead) return;
        if (state == State.Stagger) { rb.linearVelocity = Vector2.MoveTowards(rb.linearVelocity, Vector2.zero, acceleration * 0.5f * Time.fixedDeltaTime); return; }
        float acc = state == State.Dive ? acceleration * 4f : acceleration;
        rb.linearVelocity = Vector2.MoveTowards(rb.linearVelocity, desiredVel, acc * K * Time.fixedDeltaTime);
    }

    private void Enter(State s) { state = s; stateStart = Time.time; }

    private void Patrol()
    {
        float target = home.x + patrolDir * patrolDistance * K;
        if (Mathf.Abs(transform.position.x - target) < 0.3f * K || Blocked(new Vector2(patrolDir, 0f))) patrolDir = -patrolDir;
        float y = home.y + Mathf.Sin((Time.time + bobPhase) * bobSpeed * 0.5f) * bobAmount * 2f * K;
        desiredVel = new Vector2(patrolDir * patrolSpeed * K, (y - transform.position.y) * 2f);
    }

    private void Chase(bool alive)
    {
        if (!alive) { Enter(State.Patrol); return; }
        Vector2 me = transform.position;
        Vector2 pc = PlayerCenter;
        float dist = Vector2.Distance(me, pc);
        if (CanSee()) lastSeen = Time.time;
        if (dist > loseRange && Time.time - lastSeen > loseTime) { home = me; Enter(State.Patrol); return; }

        // dogrudan oyuncuya uc (biraz ustunu hedefle ki zemine surtunmesin)
        Vector2 to = (pc + Vector2.up * 0.6f * K) - me;
        desiredVel = to.magnitude > 0.1f ? to.normalized * chaseSpeed * K : Vector2.zero;

        // yeterince yakin ve arada duvar yoksa ustune carpmak icin atil
        if (Time.time >= nextDiveTime && dist <= ramRange * K && HasLineOfSight(pc))
        {
            diveDir = (pc - me).normalized;
            Enter(State.WindUp);
        }
    }

    private void BeginDive()
    {
        diveHit = false;
        if (player != null) diveDir = (PlayerCenter - (Vector2)transform.position).normalized;
        nextDiveTime = Time.time + diveCooldown;
        Enter(State.Dive);
    }

    private void TryDiveHit()
    {
        if (playerCol == null || playerHealth == null || playerHealth.IsDead) return;
        foreach (var c in GetComponents<Collider2D>())
        {
            if (!c.enabled || !c.IsTouching(playerCol) && c.Distance(playerCol).distance > 0.05f) continue;
            // carpti: hasar ver (oyuncu hasarsizlik suresindeyse Health reddeder), geri sek ve tekrar saldir
            playerHealth.TakeDamage(new DamageInfo(diveDamage, transform.position, diveKnockback));
            diveHit = true;
            Enter(State.Recover);
            Vector2 away = ((Vector2)transform.position - PlayerCenter).normalized;
            rb.linearVelocity = (away + Vector2.up * 0.8f).normalized * bounceSpeed * K;
            return;
        }
    }

    private void OnCollisionEnter2D(Collision2D c)
    {
        // dalisla duvara/zemine carparsa geri cekil
        if (state == State.Dive && ((1 << c.collider.gameObject.layer) & groundLayer.value) != 0) Enter(State.Recover);
    }

    // ---------------- Hasar ----------------
    private void OnDamaged(DamageInfo info)
    {
        if (state == State.Dead) return;
        Enter(State.Stagger);
        staggerEnd = Time.time + staggerDuration;
        if (info.knockback > 0f)
        {
            Vector2 away = ((Vector2)transform.position - info.sourcePosition).normalized;
            if (away.sqrMagnitude < 0.01f) away = Vector2.up;
            rb.linearVelocity = (away + Vector2.up * 0.3f).normalized * info.knockback * knockbackMultiplier;
        }
        nextDiveTime = Mathf.Max(nextDiveTime, Time.time + 0.6f);
        if (player != null) lastSeen = Time.time;
    }

    private void OnDied()
    {
        state = State.Dead;
        if (animator != null) animator.speed = 0f;
        foreach (var c in GetComponents<Collider2D>()) if (c.isTrigger) c.enabled = false;   // govde zemine carpsin diye kalir
        rb.gravityScale = 3f;
        rb.freezeRotation = false;
        rb.angularVelocity = Random.Range(-200f, 200f);
        if (playerCol != null) foreach (var c in GetComponents<Collider2D>()) Physics2D.IgnoreCollision(c, playerCol, true);   // oyuncuya carpmasin
        StartCoroutine(DeathRoutine());
    }

    private IEnumerator DeathRoutine()
    {
        float t = 0f;
        Color start = sr != null ? sr.color : Color.white;
        Color end = new Color(0.3f, 0.05f, 0.05f, 0f);
        yield return new WaitForSeconds(0.4f);
        while (t < deathFadeTime)
        {
            t += Time.deltaTime;
            if (sr != null) sr.color = Color.Lerp(start, end, t / deathFadeTime);
            yield return null;
        }
        Destroy(gameObject);
    }

    // ---------------- Yardimcilar ----------------
    private bool CanSee()
    {
        if (player == null) return false;
        Vector2 pc = PlayerCenter;
        return Vector2.Distance(transform.position, pc) <= sightRange && HasLineOfSight(pc);   // dunya birimi, olcekten bagimsiz
    }

    private bool HasLineOfSight(Vector2 target)
    {
        Vector2 from = transform.position;
        var hit = Physics2D.Linecast(from, target, groundLayer);
        return hit.collider == null;
    }

    private bool Blocked(Vector2 dir)
    {
        var hit = Physics2D.Raycast(transform.position, dir, 1.6f * K, groundLayer);
        return hit.collider != null;
    }

    /// <summary>Sprite sola bakacak sekilde cizildi kabul edilir: saga bakarken gorsel aynalanir.</summary>
    private void Face(int dir)
    {
        if (sr != null) sr.flipX = dir > 0;
    }

    private void OnDrawGizmosSelected()
    {
        float k = Mathf.Abs(transform.lossyScale.y);
        Gizmos.color = new Color(1f, 0.85f, 0.2f, 0.5f);
        Gizmos.DrawWireSphere(transform.position, sightRange);
        Gizmos.color = new Color(0.3f, 1f, 0.4f, 0.6f);
        Vector3 c = Application.isPlaying ? (Vector3)home : transform.position;
        Gizmos.DrawLine(c + Vector3.left * patrolDistance * k, c + Vector3.right * patrolDistance * k);
    }
}
