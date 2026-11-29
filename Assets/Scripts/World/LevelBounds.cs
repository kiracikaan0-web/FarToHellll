using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

/// <summary>
/// Haritanin sinirlari: collision'li tilemap'lerin kapladigi alan.
///  - Karakter haritanin altina dusunce olur (Fall Margin kadar asagida). Dusen dusmanlar yok olur.
///  - Kamera (CameraFollow) haritanin disini gostermez.
/// Karakter olan her sahneye oyun basinda kendiliginden eklenir. Elle ayarlamak istersen sahnede bir objeye
/// bu component'i ekle: Auto kapaliysa asagidaki Manual Bounds kullanilir. Sahnede secince sari kutu = harita, kirmizi cizgi = olum siniri.
/// </summary>
public class LevelBounds : MonoBehaviour
{
    [Tooltip("Acik: sinirlar tilemap'lerden otomatik hesaplanir")]
    [SerializeField] private bool auto = true;
    [Tooltip("Auto kapaliyken kullanilan sinirlar (dunya birimi)")]
    [SerializeField] private Rect manualBounds = new Rect(-50f, -50f, 100f, 100f);

    [Header("Dusme")]
    [Tooltip("Karakter haritanin alt kenarinin bu kadar altina dusunce olur")]
    [SerializeField, Min(0f)] private float fallMargin = 12f;

    [Header("Kamera")]
    [Tooltip("Kameranin harita kenarlarindan disari tasabilecegi pay (sol, sag, alt, ust)")]
    [SerializeField] private Vector4 cameraPadding = new Vector4(0f, 0f, 0f, 0f);

    private static LevelBounds instance;
    private Rect bounds;
    private bool valid;
    private Health playerHealth;
    private Transform player;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { instance = null; SceneManager.sceneLoaded -= OnSceneLoaded; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void InitAutoSpawn()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        SpawnIfNeeded();
    }

    private static void OnSceneLoaded(Scene s, LoadSceneMode m) => SpawnIfNeeded();

    private static void SpawnIfNeeded()
    {
        if (FindAnyObjectByType<LevelBounds>() != null) return;
        if (FindAnyObjectByType<PlayerMovement>() == null) return;
        new GameObject("LevelBounds (otomatik)").AddComponent<LevelBounds>();
    }

    /// <summary>Kameranin kalabilecegi alan (pay dahil). Harita yoksa false.</summary>
    public static bool TryGetCameraRect(out Rect r)
    {
        r = default;
        if (instance == null || !instance.valid) return false;
        var b = instance.bounds;
        var p = instance.cameraPadding;
        r = Rect.MinMaxRect(b.xMin - p.x, b.yMin - p.z, b.xMax + p.y, b.yMax + p.w);
        return true;
    }

    public static bool TryGetBounds(out Rect r)
    {
        r = instance != null && instance.valid ? instance.bounds : default;
        return instance != null && instance.valid;
    }

    private void OnEnable() { instance = this; Recalculate(); }
    private void OnDisable() { if (instance == this) instance = null; }

    public void Recalculate()
    {
        if (!auto) { bounds = manualBounds; valid = true; return; }
        valid = false;
        foreach (var tm in FindObjectsByType<Tilemap>(FindObjectsInactive.Exclude))
        {
            if (tm.GetComponent<TilemapCollider2D>() == null) continue;
            tm.CompressBounds();
            if (tm.cellBounds.size.x <= 0 || tm.cellBounds.size.y <= 0) continue;
            var lb = tm.localBounds;
            Vector3 a = tm.transform.TransformPoint(lb.min), c = tm.transform.TransformPoint(lb.max);
            var r = Rect.MinMaxRect(Mathf.Min(a.x, c.x), Mathf.Min(a.y, c.y), Mathf.Max(a.x, c.x), Mathf.Max(a.y, c.y));
            bounds = valid ? Rect.MinMaxRect(Mathf.Min(bounds.xMin, r.xMin), Mathf.Min(bounds.yMin, r.yMin),
                                             Mathf.Max(bounds.xMax, r.xMax), Mathf.Max(bounds.yMax, r.yMax)) : r;
            valid = true;
        }
    }

    private float KillY => bounds.yMin - fallMargin;

    private void Update()
    {
        if (!valid) return;
        if (player == null)
        {
            var pm = FindAnyObjectByType<PlayerMovement>();
            if (pm == null) return;
            player = pm.transform;
            playerHealth = pm.GetComponent<Health>();
        }

        if (player.position.y < KillY && playerHealth != null && !playerHealth.IsDead)
            playerHealth.Kill(player.position);

        // dusen dusmanlar: altin dusurmeden yok olsun
        var bodies = EnemyBody.All;
        for (int i = bodies.Count - 1; i >= 0; i--)
        {
            var e = bodies[i];
            if (e != null && e.transform.position.y < KillY) Destroy(e.gameObject);
        }
    }

    private void OnDrawGizmosSelected()
    {
        Rect b = auto && Application.isPlaying ? bounds : manualBounds;
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireCube(b.center, b.size);
        Gizmos.color = Color.red;
        Gizmos.DrawLine(new Vector3(b.xMin - 20f, b.yMin - fallMargin), new Vector3(b.xMax + 20f, b.yMin - fallMargin));
    }
}
