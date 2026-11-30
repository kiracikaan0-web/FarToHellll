using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Yetenek agacindaki can / stamina / dokunulmazlik yukseltmelerini karaktere uygular.
/// Karakter olan her sahnede karaktere kendiliginden eklenir; elle eklemeye gerek yok.
/// Hasar, kan emme, sise ve dash bedeli dogrudan ilgili scriptlerde PlayerUpgrades'ten okunur.
/// </summary>
[DisallowMultipleComponent]
public class PlayerStatsApplier : MonoBehaviour
{
    private Health health;
    private PlayerStamina stamina;
    private int baseMaxHealth;
    private int appliedHealthBonus = -1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => SceneManager.sceneLoaded -= OnSceneLoaded;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Init()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        Attach();
    }

    private static void OnSceneLoaded(Scene s, LoadSceneMode m) => Attach();

    private static void Attach()
    {
        foreach (var p in FindObjectsByType<PlayerMovement>(FindObjectsInactive.Exclude))
            if (p.GetComponent<PlayerStatsApplier>() == null) p.gameObject.AddComponent<PlayerStatsApplier>();
    }

    private void Awake()
    {
        health = GetComponent<Health>();
        stamina = GetComponent<PlayerStamina>();
        if (health != null) baseMaxHealth = health.Max;
        if (GetComponent<PlayerSoul>() == null) gameObject.AddComponent<PlayerSoul>();     // ruh bari (Ruh Vurusu)
        if (GetComponent<CharmEffects>() == null) gameObject.AddComponent<CharmEffects>(); // muska etkileri
        if (GetComponent<GroundSlam>() == null) gameObject.AddComponent<GroundSlam>();   // yetenek: yere cakilma
    }

    private void OnEnable() { PlayerUpgrades.Changed += Apply; Apply(); }
    private void OnDisable() => PlayerUpgrades.Changed -= Apply;

    private void Apply()
    {
        if (health != null)
        {
            int bonus = PlayerUpgrades.BonusHealth;
            if (bonus != appliedHealthBonus)
            {
                bool first = appliedHealthBonus < 0;
                int gained = first ? 0 : bonus - appliedHealthBonus;
                health.SetMaxHealth(baseMaxHealth + bonus, first && !health.IsDead);   // sahne basinda tam can
                if (gained > 0 && !health.IsDead) health.Heal(gained);                 // yeni acilan can dolu gelsin
                appliedHealthBonus = bonus;
            }
            health.ExtraInvulnerability = PlayerUpgrades.ExtraInvulnerability;
        }
        if (stamina != null)
        {
            stamina.SetBonus(PlayerUpgrades.BonusStamina);
            stamina.RegenMultiplier = PlayerUpgrades.StaminaRegenMultiplier;
        }
    }
}
