using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Kontrol noktasi (sunak). Oyuncu yanina gelip etkilesim tusuna basinca:
///  - Ilk sefer: ates yakilir, "ATES YAKILDI" yazisi cikar, can ve stamina dolar, dogma noktasi burasi olur.
///  - Sonraki seferler: karakter atesin onune yurur, kilicini tek eliyle yere saplayip diz coker (RestSit -> RestLoop)
///    ve sag ustte "KAMP ATESI" menusu acilir:
///      Dinlen   : ekran kararir, bolum yeniden yuklenir (dusmanlar canlanir), karakter yine atesin basinda
///                 diz cokmus halde, tam canla baslar ve menu tekrar acilir
///      Envanter : canta (Items sekmesi)      Muskalar : muska paneli
///      Kalk     : (ESC de) karakter ayaga kalkar (RestStand -> Idle)
/// Olunce de son kontrol noktasinda dogulur (DeathScreen).
/// Dinlenme animasyonu: Tools > FarToHell > Dinlenme Animasyonunu Kur (Player.controller'a RestSit/RestLoop/RestStand ekler).
///
/// Tuslar: E, gamepad Y (ust tus)
/// Kurulum: Tools > FarToHell > Kontrol Noktasi Ekle
/// </summary>
public class Checkpoint : MonoBehaviour
{
    [Header("Etkilesim")]
    [SerializeField, Min(0.5f)] private float interactRadius = 2.6f;
    [SerializeField] private InputAction interactAction = new InputAction("Interact", InputActionType.Button);
    [SerializeField] private string lightPrompt = "E  ·  Ateşi yak";
    [SerializeField] private string restPrompt = "E  ·  Dinlen";
    private const string charmPrompt = "V  ·  Muskalar";   // sahnedeki eski "C" yazisi kalmasin diye sabit
    [SerializeField] private string litBanner = "ATEŞ YAKILDI";

    [Header("Baglantilar (kurulum menusu doldurur)")]
    [Tooltip("Oyuncunun dogacagi nokta")]
    [SerializeField] private Transform spawnPoint;
    [SerializeField] private GameObject flame;
    [SerializeField] private GameObject embers;
    [SerializeField] private SpriteRenderer glow;
    [SerializeField] private GameObject prompt;
    [SerializeField] private Text promptText;

    [Header("Dinlenme")]
    [Tooltip("Karakterin diz coktugu yer: atesin merkezinden uzaklik (birim, kontrol noktasinin olcegiyle carpilir). " +
             "Kilic atesin onune saplansin diye karakterin kilic boyundan biraz uzun.")]
    [SerializeField, Min(0.5f)] private float restDistance = 3.6f;
    [SerializeField] private string restMenuTitle = "KAMP ATEŞİ";

    [Header("Alev titremesi")]
    [SerializeField, Min(0f)] private float flickerAmount = 0.06f;
    [SerializeField, Min(0f)] private float flickerSpeed = 9f;

    // ---- Kayit (sahne yeniden yuklense de korunur; Ana Menu'den yeni oyun baslayinca silinir) ----
    private static string respawnScene;
    private static string respawnId;
    private static readonly HashSet<string> litIds = new HashSet<string>();
    /// <summary>"Dinlen" ile yeniden yuklenince bu kontrol noktasinda diz cokmus olarak basla.</summary>
    private static string restAfterLoadId;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        ClearProgress();
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    /// <summary>Yeni oyun: tum kontrol noktasi ilerlemesini sil (Ana Menu > Basla bunu cagirir).</summary>
    public static void ClearProgress()
    {
        respawnScene = null;
        respawnId = null;
        restAfterLoadId = null;
        litIds.Clear();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Init()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        PlacePlayerAtRespawn(SceneManager.GetActiveScene());
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => PlacePlayerAtRespawn(scene);

    /// <summary>Sahne yuklenince oyuncuyu son kontrol noktasina koyar (o sahnedeyse).</summary>
    private static void PlacePlayerAtRespawn(Scene scene)
    {
        if (string.IsNullOrEmpty(respawnId) || scene.name != respawnScene) return;
        var player = FindAnyObjectByType<PlayerMovement>();
        if (player == null) return;
        foreach (var cp in FindObjectsByType<Checkpoint>(FindObjectsInactive.Exclude))
        {
            if (cp.Id != respawnId) continue;
            Vector3 p = cp.spawnPoint != null ? cp.spawnPoint.position : cp.transform.position + Vector3.right * 1.5f;
            player.transform.position = new Vector3(p.x, p.y, player.transform.position.z);
            var rb = player.GetComponent<Rigidbody2D>();
            if (rb != null) { rb.position = player.transform.position; rb.linearVelocity = Vector2.zero; }
            // Kamera dogrudan oyuncuya baksin (yumusak takip bastan kaymasin)
            var cam = Camera.main;
            if (cam != null)
                cam.transform.position = new Vector3(p.x, p.y + 2f, cam.transform.position.z);
            break;
        }
    }

    // ---- Ornek ----
    private string id;
    private bool isLit;
    private Transform player;
    private Health playerHealth;
    private bool playerNear;
    private Vector3 flameBaseScale = Vector3.one;
    private float igniteStart = -10f;   // ates yakildigi an (alev buyuyerek yukselir)
    private const float IgniteTime = 0.7f;
    private float glowBaseAlpha = 1f;
    private bool busy;

    /// <summary>Sahne adi + konum: kopyalanan kontrol noktalari da farkli kimlik alir.</summary>
    public string Id => id;

    private void Awake()
    {
        id = $"{gameObject.scene.name}:{transform.position.x:F1},{transform.position.y:F1}";
        isLit = litIds.Contains(id);

        if (interactAction == null) interactAction = new InputAction("Interact", InputActionType.Button);
        if (interactAction.bindings.Count == 0)
        {
            interactAction.AddBinding("<Keyboard>/e");
            interactAction.AddBinding("<Gamepad>/buttonNorth");
        }

        if (flame != null) flameBaseScale = flame.transform.localScale;
        if (glow != null) glowBaseAlpha = glow.color.a;
        ApplyVisuals();
        if (prompt != null) prompt.SetActive(false);
    }

    private InputAction charmAction;

    private void OnEnable()
    {
        interactAction.Enable();
        if (charmAction == null)
        {
            charmAction = new InputAction("Charms", InputActionType.Button);
            charmAction.AddBinding("<Keyboard>/v");   // C artik ziplama
            charmAction.AddBinding("<Gamepad>/rightShoulder");   // RB (Select envanteri acar)
        }
        charmAction.Enable();
    }

    private void OnDisable()
    {
        interactAction.Disable();
        charmAction?.Disable();
        if (resting) EndRestImmediately();
    }

    private void Start()
    {
        // "Dinlen" sonrasi yeniden yukleme: karakter bu atesin basinda diz cokmus baslar, menu acilir
        if (restAfterLoadId != null && restAfterLoadId == id)
        {
            restAfterLoadId = null;
            StartCoroutine(RestRoutine(true));
        }
    }

    private void OnDestroy() => charmAction?.Dispose();

    private void Update()
    {
        Flicker();

        if (player == null)
        {
            var p = FindAnyObjectByType<PlayerMovement>();
            if (p == null) return;
            player = p.transform;
            playerHealth = p.GetComponent<Health>();
        }

        bool alive = playerHealth == null || !playerHealth.IsDead;
        bool near = alive && !busy && Vector2.Distance(player.position, transform.position) <= interactRadius;
        if (near != playerNear)
        {
            playerNear = near;
            if (prompt != null) prompt.SetActive(near);
        }
        bool charms = isLit;   // muska olmasa da panel acilsin (bos slotlar ve "?" kartlari gorunur)
        if (near && promptText != null) promptText.text = isLit ? (charms ? restPrompt + "      " + charmPrompt : restPrompt) : lightPrompt;

        if (!near || PauseMenu.BlocksGameplayInput) return;
        if (charms && charmAction != null && charmAction.WasPressedThisFrame()) { CharmUI.Open(); return; }   // muska takma
        if (interactAction.WasPressedThisFrame())
        {
            if (!isLit) LightFire();
            else StartCoroutine(RestRoutine(false));
        }
    }

    private void LightFire()
    {
        isLit = true;
        igniteStart = Time.time;
        if (flame != null) flame.transform.localScale = new Vector3(flameBaseScale.x * 0.1f, flameBaseScale.y * 0.1f, 1f);
        GameFeel.Burst((Vector2)transform.position + Vector2.up * 0.8f, 26, new Color(1f, 0.55f, 0.15f, 1f), 0f);   // tutusma kivilcimlari
        GameFeel.Shake(0.25f, 0.15f);
        litIds.Add(id);
        SetAsRespawn();
        RefillPlayer();
        ApplyVisuals();
        if (DeathScreen.Instance != null) DeathScreen.Instance.ShowBanner(litBanner);
    }

    // ---------------- Dinlenme ----------------
    private const string RestSitState = "RestSit", RestLoopState = "RestLoop", RestStandState = "RestStand", IdleState = "Idle";
    private bool resting;
    private PlayerMovement restingPlayer;

    /// <summary>Ates basinda diz cokme. immediate: "Dinlen" sonrasi yuklemede animasyonsuz, dogrudan diz cokmus baslar.</summary>
    private System.Collections.IEnumerator RestRoutine(bool immediate)
    {
        var pm = FindAnyObjectByType<PlayerMovement>();
        if (pm == null) yield break;
        player = pm.transform;
        playerHealth = pm.GetComponent<Health>();
        busy = true;
        resting = true;
        restingPlayer = pm;
        playerNear = false;
        if (prompt != null) prompt.SetActive(false);
        SetAsRespawn();

        pm.MovementLocked = true;
        pm.ActionLock = true;
        pm.ExternalInvulnerable = true;
        var rb = pm.GetComponent<Rigidbody2D>();
        if (rb != null) rb.linearVelocity = Vector2.zero;

        // atesin onundeki yer: karakter hangi taraftaysa o tarafta
        float k = Mathf.Abs(transform.lossyScale.y);
        int side = pm.transform.position.x >= transform.position.x ? 1 : -1;
        float targetX = transform.position.x + side * restDistance * k;

        if (immediate)
            MovePlayerTo(pm, rb, targetX);
        else if (Mathf.Abs(pm.transform.position.x - targetX) > 0.05f)
        {
            // yurume animasyonuyla yerine gec
            float startX = pm.transform.position.x;
            pm.Face(targetX > startX ? 1 : -1);
            pm.ScriptedWalk = 1f;
            float duration = Mathf.Abs(targetX - startX) / (3f * Mathf.Max(0.1f, Mathf.Abs(pm.transform.lossyScale.y)));
            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                MovePlayerTo(pm, rb, Mathf.Lerp(startX, targetX, t / duration));
                yield return null;
            }
            MovePlayerTo(pm, rb, targetX);
            pm.ScriptedWalk = 0f;
        }
        pm.Face(-side);   // atese don

        var anim = pm.GetComponent<Animator>();
        if (immediate)
        {
            RefillPlayer();
            Play(anim, RestLoopState);
        }
        else
        {
            yield return PlayAndWait(anim, RestSitState);   // kilici saplayip diz coker
            GameFeel.Shake(0.12f, 0.06f);
            Play(anim, RestLoopState);
        }

        RestMenuUI.Open(restMenuTitle, new[] { "Dinlen", "Envanter", "Muskalar", "Kalk" }, OnRestMenu);
    }

    private void OnRestMenu(int choice)
    {
        switch (choice)
        {
            case 0:   // Dinlen: yeniden yukle, burada diz cokmus basla
                RestMenuUI.Close();
                RefillPlayer();
                SetAsRespawn();
                restAfterLoadId = id;
                if (DeathScreen.Instance != null) DeathScreen.Instance.FadeAndRespawn();
                else SceneManager.LoadScene(gameObject.scene.buildIndex);
                break;
            case 1: InventoryUI.Open(InventoryUI.Tab.Items); break;
            case 2: CharmUI.Open(); break;
            default:  // Kalk
                RestMenuUI.Close();
                StartCoroutine(StandUpRoutine());
                break;
        }
    }

    private System.Collections.IEnumerator StandUpRoutine()
    {
        var pm = restingPlayer;
        if (pm != null)
        {
            var anim = pm.GetComponent<Animator>();
            yield return PlayAndWait(anim, RestStandState);
            Play(anim, IdleState);
        }
        EndRestImmediately();
    }

    /// <summary>Kilitleri acar ve dinlenmeyi bitirir (Kalk sonu ya da obje kapanirsa).</summary>
    private void EndRestImmediately()
    {
        if (RestMenuUI.IsOpen) RestMenuUI.Close();
        if (restingPlayer != null)
        {
            restingPlayer.ScriptedWalk = 0f;
            restingPlayer.MovementLocked = false;
            restingPlayer.ActionLock = false;
            restingPlayer.ExternalInvulnerable = false;
        }
        restingPlayer = null;
        resting = false;
        busy = false;
    }

    private static void MovePlayerTo(PlayerMovement pm, Rigidbody2D rb, float x)
    {
        var p = new Vector3(x, pm.transform.position.y, pm.transform.position.z);
        pm.transform.position = p;
        if (rb != null) { rb.position = p; rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y); }
    }

    private static bool HasState(Animator anim, string state) =>
        anim != null && anim.runtimeAnimatorController != null && anim.HasState(0, Animator.StringToHash(state));

    private static void Play(Animator anim, string state)
    {
        if (HasState(anim, state)) anim.Play(state, 0, 0f);
    }

    /// <summary>Durumu oynatir ve bitene kadar bekler (durum yoksa beklemez: animasyon kurulmamis).</summary>
    private static System.Collections.IEnumerator PlayAndWait(Animator anim, string state)
    {
        if (!HasState(anim, state)) yield break;
        anim.Play(state, 0, 0f);
        yield return null;
        for (float t = 0f; t < 3f; t += Time.deltaTime)
        {
            var info = anim.GetCurrentAnimatorStateInfo(0);
            if (!info.IsName(state) || info.normalizedTime >= 1f) yield break;
            yield return null;
        }
    }

    private void SetAsRespawn()
    {
        respawnScene = gameObject.scene.name;
        respawnId = id;
    }

    private void RefillPlayer()
    {
        if (player == null) return;
        var h = player.GetComponent<Health>();
        if (h != null) h.ResetHealth();
        var s = player.GetComponent<PlayerStamina>();
        if (s != null) s.Refill();
        var f = player.GetComponent<PlayerFlask>();
        if (f != null) f.Refill();
    }

    private void ApplyVisuals()
    {
        if (flame != null) flame.SetActive(isLit);
        if (embers != null) embers.SetActive(!isLit);
        if (glow != null) glow.gameObject.SetActive(isLit);
    }

    private void Flicker()
    {
        if (!isLit || flame == null) return;
        float t = Time.time * flickerSpeed;
        float n = Mathf.PerlinNoise(t, 0.37f) * 2f - 1f;
        float n2 = Mathf.PerlinNoise(0.71f, t * 1.3f) * 2f - 1f;
        // yakilinca: alev kozlerden kucukten buyuyerek yukselir, bir an parlar (asar) ve yerine oturur
        float ig = Mathf.Clamp01((Time.time - igniteStart) / IgniteTime);
        float grow = ig >= 1f ? 1f : (ig < 0.7f ? Mathf.SmoothStep(0.1f, 1.25f, ig / 0.7f) : Mathf.Lerp(1.25f, 1f, (ig - 0.7f) / 0.3f));
        flame.transform.localScale = new Vector3(
            flameBaseScale.x * (1f - n2 * flickerAmount * 0.6f) * grow,
            flameBaseScale.y * (1f + n * flickerAmount) * grow, 1f);
        if (glow != null)
        {
            var c = glow.color;
            c.a = glowBaseAlpha * (0.85f + 0.15f * n);
            glow.color = c;
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.6f, 0.2f, 0.7f);
        Gizmos.DrawWireSphere(transform.position + Vector3.up, interactRadius);
        if (spawnPoint != null)
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(spawnPoint.position, 0.3f);
        }
    }
}
