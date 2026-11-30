using UnityEngine;

/// <summary>
/// Haritaya konan muska: parlayarak suzulur, oyuncu yaklasinca toplanir ("MUSKA BULUNDU").
/// Muska zaten alinmissa (olup tekrar gelince) gorunmez.
/// Kurulum: Tools > FarToHell > Muska Ekle (Scene gorunumunun ortasina koyar). Charm Id'yi Inspector'dan sec:
///   ruh_emici_kafatasi, catlak_kaburga, acgozlu_dis, golge_omur, cam_kemik
/// </summary>
public class CharmPickup : MonoBehaviour
{
    [Tooltip("ruh_emici_kafatasi, catlak_kaburga, acgozlu_dis, golge_omur, cam_kemik")]
    [SerializeField] private string charmId = Charms.CrackedRib;
    [Tooltip("Dunyadaki boyu (olcek 1 iken, birim)")]
    [SerializeField, Min(0.2f)] private float size = 1.4f;
    [SerializeField, Min(0.5f)] private float pickupRadius = 2.2f;
    [SerializeField] private Color glowColor = new Color(1f, 0.85f, 0.45f, 0.55f);

    private SpriteRenderer icon, glow;
    private Transform player;
    private Vector3 basePos;
    private bool taken;

    public string CharmId => charmId;
    private float K => Mathf.Abs(transform.lossyScale.y);

    private void Start()
    {
        var def = Charms.Get(charmId);
        if (def == null) { Debug.LogWarning("[Muska] Tanimsiz muska: " + charmId, this); Destroy(gameObject); return; }
        if (Charms.Owns(charmId)) { Destroy(gameObject); return; }

        basePos = transform.position;
        glow = MakeRenderer("Parilti", PlaceholderIcons.Circle(), 39);
        glow.color = glowColor;
        icon = MakeRenderer("Ikon", def.Icon, 40);
        if (icon.sprite != null)
        {
            float h = Mathf.Max(icon.sprite.bounds.size.x, icon.sprite.bounds.size.y);
            icon.transform.localScale = Vector3.one * (size / Mathf.Max(0.01f, h));
            icon.transform.localPosition = new Vector3(0f, -icon.sprite.bounds.min.y * icon.transform.localScale.y - size * 0.5f, 0f);
        }
        glow.transform.localScale = Vector3.one * size * 1.9f;
    }

    private SpriteRenderer MakeRenderer(string name, Sprite s, int order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        var r = go.AddComponent<SpriteRenderer>();
        r.sprite = s;
        r.sortingOrder = order;
        return r;
    }

    private void Update()
    {
        if (taken || icon == null) return;
        float t = Time.time;
        transform.position = basePos + Vector3.up * (Mathf.Sin(t * 2.2f) * 0.18f * K);
        if (glow != null)
        {
            var c = glowColor;
            c.a = glowColor.a * (0.7f + 0.3f * Mathf.Sin(t * 4f));
            glow.color = c;
        }

        if (player == null)
        {
            var pm = FindAnyObjectByType<PlayerMovement>();
            if (pm == null) return;
            player = pm.transform;
        }
        Vector2 center = (Vector2)player.position + Vector2.up * (1.6f * Mathf.Abs(player.lossyScale.y));
        if (Vector2.Distance(center, transform.position) <= pickupRadius * K) Collect();
    }

    private void Collect()
    {
        taken = true;
        var def = Charms.Get(charmId);
        Charms.Acquire(charmId);
        GameFeel.PlaySound("Pickup", 1f);
        GameFeel.Burst(transform.position, 18, new Color(glowColor.r, glowColor.g, glowColor.b, 1f), 0f);
        if (DeathScreen.Instance != null && def != null)
            DeathScreen.Instance.ShowBanner("MUSKA BULUNDU · " + def.name.ToUpperInvariant());
        Destroy(gameObject);
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = new Color(1f, 0.8f, 0.3f, 0.8f);
        Gizmos.DrawWireSphere(transform.position, 0.6f * Mathf.Abs(transform.lossyScale.y));
    }
}
