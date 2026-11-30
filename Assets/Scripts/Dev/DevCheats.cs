using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Sadece test sahnesi icin kisayollar (Test Sahnesi Kur menusu koyar, oyun sahnelerinde yok):
///  F1: +10 Altin    F2: can, stamina ve sise dolar    F3: yanina bir iskelet dogar    F4: cantayi bosalt
///  F5: yetenek agacini ve yukseltmeleri sifirla    F6: tum muskalar    F7: ruh barini doldur
/// Test sahnesi acilinca (ve olup yeniden dogunca) altin Start Gold'un altindaysa ona tamamlanir.
/// </summary>
public class DevCheats : MonoBehaviour
{
    [SerializeField] private GameObject skeletonPrefab;
    [SerializeField, Min(1)] private int goldAmount = 10;
    [Tooltip("Sahne basinda altin bu miktarin altindaysa tamamlanir (sadece test)")]
    [SerializeField, Min(0)] private int startGold = 99;

    private void Start()
    {
        int have = Inventory.Count(ItemDefinition.Gold);
        if (have < startGold) Inventory.Add(ItemDefinition.Gold, startGold - have);
    }

    private void Update()
    {
        var kb = Keyboard.current;
        if (kb == null || PauseMenu.BlocksGameplayInput) return;
        var player = FindAnyObjectByType<PlayerMovement>();

        if (kb.f1Key.wasPressedThisFrame) Inventory.Add(ItemDefinition.Gold, goldAmount);
        if (kb.f2Key.wasPressedThisFrame && player != null)
        {
            var ctx = ItemUseContext.From(player);
            if (ctx.health != null && !ctx.health.IsDead) ctx.health.Heal(ctx.health.Max);
            if (ctx.stamina != null) ctx.stamina.Refill();
            if (ctx.flask != null) ctx.flask.Refill();
        }
        if (kb.f3Key.wasPressedThisFrame && player != null && skeletonPrefab != null)
        {
            float dir = player.FacingDirection >= 0f ? 1f : -1f;
            Vector3 pos = player.transform.position + new Vector3(dir * 14f, 1f, 0f);
            var go = Instantiate(skeletonPrefab, pos, Quaternion.identity);
            var s = skeletonPrefab.transform.localScale;
            float k = Mathf.Abs(player.transform.lossyScale.y);
            go.transform.localScale = new Vector3(Mathf.Abs(s.x) * k * dir, Mathf.Abs(s.y) * k, 1f);  // oyuncuya baksin
        }
        if (kb.f4Key.wasPressedThisFrame) Inventory.Clear();
        if (kb.f5Key.wasPressedThisFrame) PlayerUpgrades.Clear();
        if (kb.f6Key.wasPressedThisFrame) foreach (var c in Charms.All) Charms.Acquire(c.id);
        if (kb.f7Key.wasPressedThisFrame && player != null)
        {
            var soul = player.GetComponent<PlayerSoul>();
            if (soul != null) for (int i = 0; i < 20; i++) soul.Gain(PlayerSoul.Source.Slash);
        }
    }

    private void OnGUI()
    {
        GUI.color = new Color(1f, 1f, 1f, 0.6f);
        GUI.Label(new Rect(Screen.width - 560, 10, 550, 22), "TEST  F1 +Altın  F2 doldur  F3 iskelet  F4 çanta  F5 yetenek sıfırla  F6 muskalar  F7 ruh");
    }
}
