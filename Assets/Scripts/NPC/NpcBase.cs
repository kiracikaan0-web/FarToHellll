using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Konusulabilen NPC'lerin ortak kismi (Satici, Yetenek Ustasi ...):
///  - Gorunum: "Appearance" bossa koddan cizilen gecici gorunum. Tasarimci gorseli gelince sprite'i Appearance'a surukle
///    (ayak noktasi altta olsun). Animasyon gelirse "Visual" objesine Animator ekle.
///  - Yanina gelince ustunde ipucu yazisi cikar, E (gamepad: Y) ile OnInteract cagrilir.
///  - Oyuncuya doner; animasyon yokken hafifce nefes alir.
/// </summary>
public abstract class NpcBase : MonoBehaviour
{
    [Header("NPC")]
    [SerializeField] protected string displayName = "NPC";
    [TextArea] [SerializeField] protected string greeting = "";

    [Header("Gorunum")]
    [Tooltip("Bos = gecici piksel gorunum. Tasarimci gorseli gelince buraya surukle.")]
    [SerializeField] protected Sprite appearance;
    [Tooltip("Gecici gorunumun boyu (dunya birimi, olcek 1 iken)")]
    [SerializeField, Min(0.5f)] protected float placeholderHeight = 4.2f;
    [SerializeField] protected bool faceThePlayer = true;
    [Tooltip("Acik: NPC oyuncuya sadece oyuncu ona dogru bakarken doner; oyuncu arkasini donmusse bakmaya devam ettigi yone bakar.")]
    [SerializeField] protected bool faceOnlyWhenLookedAt = true;

    [Header("Etkilesim")]
    [SerializeField, Min(0.5f)] protected float interactRadius = 3f;
    [SerializeField] protected InputAction interactAction = new InputAction("Interact", InputActionType.Button);
    [SerializeField] protected string promptText = "E  ·  Konuş";

    protected SpriteRenderer visual;
    protected Transform player;
    private GameObject prompt;
    private Vector3 visualBase;

    public string DisplayName => displayName;
    public string Greeting => greeting;
    protected float K => Mathf.Abs(transform.lossyScale.y);

    /// <summary>E'ye basilinca.</summary>
    protected abstract void OnInteract();
    /// <summary>Bu NPC'nin penceresi acik mi (acikken ipucu gizlenir, E tekrar acmaz).</summary>
    protected abstract bool IsWindowOpen { get; }
    /// <summary>Appearance bosken kullanilacak gecici gorunum.</summary>
    protected abstract Sprite PlaceholderSprite(float pixelsPerUnit);
    /// <summary>Gecici gorunumun piksel yuksekligi (ppu hesabi icin).</summary>
    protected virtual int PlaceholderPixelHeight => 26;

    protected virtual void Awake()
    {
        if (interactAction == null) interactAction = new InputAction("Interact", InputActionType.Button);
        if (interactAction.bindings.Count == 0)
        {
            interactAction.AddBinding("<Keyboard>/e");
            interactAction.AddBinding("<Gamepad>/buttonNorth");
        }
        BuildVisual();
        BuildPrompt();
    }

    protected virtual void OnEnable() => interactAction.Enable();
    protected virtual void OnDisable() => interactAction.Disable();

    private void BuildVisual()
    {
        var t = transform.Find("Visual");
        if (t == null)
        {
            t = new GameObject("Visual").transform;
            t.SetParent(transform, false);
        }
        visual = t.GetComponent<SpriteRenderer>();
        if (visual == null) visual = t.gameObject.AddComponent<SpriteRenderer>();
        if (appearance != null) visual.sprite = appearance;
        else if (visual.sprite == null)
            visual.sprite = PlaceholderSprite(PlaceholderPixelHeight / Mathf.Max(0.5f, placeholderHeight));
        // Sahnede Visual cocugu ana objeden ayri suruklendiyse NPC'yi gorundugu yere tasi (etkilesim ana objeden olculur)
        if (t.localPosition.sqrMagnitude > 0.0001f)
        {
            Vector3 world = t.position;
            transform.position = new Vector3(world.x, world.y, transform.position.z);
            t.localPosition = Vector3.zero;
        }
        visualBase = t.localPosition;
    }

    private void BuildPrompt()
    {
        var canvasGo = new GameObject("Prompt", typeof(RectTransform));
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.sortingOrder = 50;
        var rt = (RectTransform)canvasGo.transform;
        rt.sizeDelta = new Vector2(1000f, 140f);
        rt.localScale = Vector3.one * 0.01f;   // 100 piksel = 1 birim (olcekle birlikte buyur)
        float top = visual != null && visual.sprite != null ? visual.sprite.bounds.max.y : placeholderHeight;
        rt.localPosition = new Vector3(0f, top + 0.9f, 0f);

        var textGo = new GameObject("Text", typeof(RectTransform));
        textGo.transform.SetParent(rt, false);
        var trt = (RectTransform)textGo.transform;
        trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one; trt.offsetMin = trt.offsetMax = Vector2.zero;
        var text = textGo.AddComponent<Text>();
        var theme = UITheme.Default;
        text.font = theme != null && theme.buttonFont != null ? theme.buttonFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.fontSize = 80;
        text.alignment = TextAnchor.MiddleCenter;
        text.color = theme != null ? theme.buttonSelected : Color.white;
        text.text = promptText;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        var sh = textGo.AddComponent<Shadow>();
        sh.effectColor = new Color(0f, 0f, 0f, 0.9f);
        sh.effectDistance = new Vector2(3f, -3f);
        prompt = canvasGo;
        prompt.SetActive(false);
    }

    protected virtual void Update()
    {
        if (player == null)
        {
            var pm = FindAnyObjectByType<PlayerMovement>();
            if (pm != null) player = pm.transform;
        }

        // hafif nefes alma (animasyon yokken gecici hareket)
        if (visual != null && visual.GetComponent<Animator>() == null)
            visual.transform.localPosition = visualBase + Vector3.up * (Mathf.Sin(Time.time * 2.2f + transform.position.x) * 0.04f);

        bool near = IsPlayerNear();
        bool open = IsWindowOpen;
        if (prompt != null) prompt.SetActive(near && !open);

        // gorseller sola bakacak sekilde cizildi: oyuncu sagdaysa cevir
        if (near && faceThePlayer && visual != null && (!faceOnlyWhenLookedAt || PlayerLooksAtMe()))
            visual.flipX = player.position.x > transform.position.x;

        bool pressed = InteractPressed();
        if (!near || open || PauseMenu.BlocksGameplayInput) return;
        var pmv = player.GetComponent<PlayerMovement>();
        if (pmv != null && (pmv.IsDead || pmv.ControlsLocked)) return;
        if (pressed) OnInteract();
    }

    /// <summary>E (gamepad: Y) bu karede basildi mi. Action bir sebeple tetiklenmezse tusu dogrudan da okur.</summary>
    private bool InteractPressed()
    {
        if (interactAction != null && interactAction.WasPressedThisFrame()) return true;
        if (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame) return true;
        return Gamepad.current != null && Gamepad.current.buttonNorth.wasPressedThisFrame;
    }

    protected virtual void Start()
    {
        SnapToGround();
    }

    /// <summary>Sahnede havada ya da zeminin icinde kaldiysa ayaklarini altindaki zemine oturtur.</summary>
    private void SnapToGround()
    {
        float k = Mathf.Max(0.1f, K);
        Vector2 from = (Vector2)transform.position + Vector2.up * (2f * k);
        foreach (var hit in Physics2D.RaycastAll(from, Vector2.down, 60f * k))
        {
            if (hit.collider == null || hit.collider.isTrigger || hit.distance <= 0f) continue;
            if (hit.collider.transform.IsChildOf(transform)) continue;
            if (hit.collider.GetComponentInParent<PlayerMovement>() != null) continue;
            if (hit.collider.GetComponentInParent<NpcBase>() != null) continue;
            var rb = hit.collider.attachedRigidbody;
            if (rb != null && rb.bodyType == RigidbodyType2D.Dynamic) continue;   // dusmanlar
            transform.position = new Vector3(transform.position.x, hit.point.y, transform.position.z);
            visualBase = visual != null ? visual.transform.localPosition : visualBase;
            return;
        }
    }

    /// <summary>Oyuncu yakinda mi: yatayda interactRadius, dikeyde NPC boyu kadar tolerans (oyuncunun ayak noktasi farkli olabilir).</summary>
    private bool IsPlayerNear()
    {
        if (player == null) return false;
        Vector2 p = player.position;
        var col = player.GetComponent<Collider2D>();
        if (col != null) p = col.bounds.center;
        float k = K;
        float dx = Mathf.Abs(p.x - transform.position.x);
        float dy = p.y - transform.position.y;
        float height = (visual != null && visual.sprite != null ? visual.bounds.size.y : placeholderHeight * k);
        return dx <= interactRadius * k && dy >= -1.5f * k && dy <= height + 1.5f * k;
    }

    /// <summary>Oyuncu yuzunu bu NPC'ye donmus mu (NPC oyuncunun baktigi tarafta mi).</summary>
    private bool PlayerLooksAtMe()
    {
        if (player == null) return false;
        var pm = player.GetComponent<PlayerMovement>();
        if (pm == null) return true;
        float dx = transform.position.x - player.position.x;
        if (Mathf.Abs(dx) < 0.05f) return true;
        return Mathf.Sign(dx) == Mathf.Sign(pm.FacingDirection);
    }

    protected virtual void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.8f, 0.3f, 0.6f);
        Gizmos.DrawWireSphere(transform.position, interactRadius * Mathf.Abs(transform.lossyScale.y));
    }
}
