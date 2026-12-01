using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Yetenek agaci: 3 dal (Guc, Dayaniklilik, Ceviklik), her dalda sirayla acilan 4 yetenek.
/// Bir yetenegi acmak icin ayni daldaki bir onceki yetenek acik olmali ve bedeli kadar altin gerekir.
/// Yeni yetenek eklemek / degerleri degistirmek icin asagidaki "Yetenekler" listesini duzenle.
/// </summary>
public static class SkillTree
{
    public enum Branch { Power, Vitality, Agility }

    public sealed class Node
    {
        public string id, name, description;
        public Branch branch;
        public int tier;        // daldaki sirasi (0 = ilk)
        public int cost;
        public float value;     // etkinin miktari (asagidaki Stat'a gore anlami degisir)
        public Stat stat;
    }

    public enum Stat { DamagePercent, LifeSteal, MaxHealth, FlaskHeal, Invulnerability, MaxStamina, StaminaRegenPercent, DashCostPercent }

    public static string BranchName(Branch b) => b == Branch.Power ? "GÜÇ" : b == Branch.Vitality ? "DAYANIKLILIK" : "ÇEVİKLİK";

    public static Color BranchColor(Branch b) => b == Branch.Power ? new Color(0.86f, 0.25f, 0.18f)
        : b == Branch.Vitality ? new Color(0.85f, 0.65f, 0.30f) : new Color(0.35f, 0.72f, 0.55f);

    // ---------------- Yetenekler ----------------
    public static readonly Node[] Nodes =
    {
        N("g1", Branch.Power, 0, "Keskin Kılıç I", "Kılıç hasarı +%10.", 5, Stat.DamagePercent, 10),
        N("g2", Branch.Power, 1, "Ruh Vuruşu", "Kılıç hasarı +%10. Ruh Vuruşu ve ruh barı açılır: vurdukça bar dolar; sol tıkı basılı tut, bırak (50 ruh).", 10, Stat.DamagePercent, 10),
        N("g3", Branch.Power, 2, "Kan Emme", "Düşmana her isabette 2 can kazanırsın.", 15, Stat.LifeSteal, 2),
        N("g4", Branch.Power, 3, "Keskin Kılıç III", "Kılıç hasarı +%15.", 25, Stat.DamagePercent, 15),

        N("d1", Branch.Vitality, 0, "Kemik Zırh I", "Maksimum can +20.", 5, Stat.MaxHealth, 20),
        N("d2", Branch.Vitality, 1, "Şifalı Kemik", "Kırılan kemik +15 daha fazla can doldurur.", 10, Stat.FlaskHeal, 15),
        N("d3", Branch.Vitality, 2, "Kemik Zırh II", "Maksimum can +30.", 15, Stat.MaxHealth, 30),
        N("d4", Branch.Vitality, 3, "Sarsılmaz", "Vurulunca dokunulmazlık süresi +0,3 sn.", 25, Stat.Invulnerability, 0.3f),

        N("c1", Branch.Agility, 0, "Hafif Adım I", "Maksimum stamina +15.", 5, Stat.MaxStamina, 15),
        N("c2", Branch.Agility, 1, "Derin Nefes", "Stamina %25 daha hızlı dolar.", 10, Stat.StaminaRegenPercent, 25),
        N("c3", Branch.Agility, 2, "Hafif Adım II", "Maksimum stamina +20.", 15, Stat.MaxStamina, 20),
        N("c4", Branch.Agility, 3, "Gölge Adımı", "Dash %30 az stamina harcar. Havada dash at, sonra aşağı (S): hasar almadan yere çakıl, alan hasarı ver.", 25, Stat.DashCostPercent, 30),
    };

    private static Node N(string id, Branch b, int tier, string name, string desc, int cost, Stat stat, float value) =>
        new Node { id = id, branch = b, tier = tier, name = name, description = desc, cost = cost, stat = stat, value = value };

    // ---------------- Durum ----------------
    private static readonly HashSet<string> unlocked = new HashSet<string>();

    /// <summary>Bir yetenek acilinca / agac sifirlaninca.</summary>
    public static event Action Changed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { unlocked.Clear(); Changed = null; }

    public static bool IsUnlocked(Node n) => n != null && unlocked.Contains(n.id);
    public static bool IsUnlocked(string id) => unlocked.Contains(id);

    public static Node Previous(Node n)
    {
        foreach (var o in Nodes) if (o.branch == n.branch && o.tier == n.tier - 1) return o;
        return null;
    }

    /// <summary>Onceki yetenek acik mi (ilk yetenekler her zaman acilabilir).</summary>
    public static bool RequirementMet(Node n) => n.tier == 0 || IsUnlocked(Previous(n));

    public static int UnlockedCount => unlocked.Count;

    /// <summary>Altin ve sira uygunsa acar, altini duser. Basarisizsa nedenini dondurur.</summary>
    public static bool TryUnlock(Node n, out string reason)
    {
        reason = null;
        if (n == null) { reason = "Geçersiz yetenek."; return false; }
        if (IsUnlocked(n)) { reason = "Zaten açık."; return false; }
        if (!RequirementMet(n)) { reason = "Önce " + Previous(n).name + " açılmalı."; return false; }
        if (Inventory.Count(ItemDefinition.Gold) < n.cost) { reason = "Yeterli altının yok."; return false; }
        Inventory.Remove(ItemDefinition.Gold, n.cost);
        unlocked.Add(n.id);
        Changed?.Invoke();
        return true;
    }

    public static Node Find(string id)
    {
        foreach (var n in Nodes) if (n.id == id) return n;
        return null;
    }

    /// <summary>
    /// Altin harcamadan ve sira sartina bakmadan acar (gelistirici konsolu: DevConsole).
    /// Sadece o yetenek acilir, oncekiler kilitli kalir. Zaten aciksa ya da yoksa false.
    /// </summary>
    public static bool ForceUnlock(string id)
    {
        if (Find(id) == null || unlocked.Contains(id)) return false;
        unlocked.Add(id);
        Changed?.Invoke();
        return true;
    }

    public static void Clear()
    {
        unlocked.Clear();
        Changed?.Invoke();
    }

    public static float Total(Stat s)
    {
        float t = 0f;
        foreach (var n in Nodes) if (n.stat == s && unlocked.Contains(n.id)) t += n.value;
        return t;
    }
}

/// <summary>
/// Kalici yukseltmelerin oyuncuya etkisi (yetenek agaci + saticidan alinan Sise Parcasi).
/// Olunce / sahne yeniden yuklenince korunur, ana menuden "BASLA" denince sifirlanir.
/// Degerleri PlayerStatsApplier karaktere uygular; PlayerCombat / PlayerMovement buradan okur.
/// </summary>
public static class PlayerUpgrades
{
    /// <summary>Siseye eklenen fazladan kullanim hakki (Sise Parcasi).</summary>
    public static int ExtraFlaskCharges { get; private set; }

    /// <summary>Herhangi bir yukseltme degisince (sise parcasi ya da yetenek).</summary>
    public static event Action Changed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { ExtraFlaskCharges = 0; Changed = null; hooked = false; }

    private static bool hooked;
    private static void Hook()
    {
        if (hooked) return;
        hooked = true;
        SkillTree.Changed += () => Changed?.Invoke();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Init() => Hook();

    public static void AddFlaskCharge()
    {
        ExtraFlaskCharges++;
        Changed?.Invoke();
    }

    public static void Clear()
    {
        ExtraFlaskCharges = 0;
        SkillTree.Clear();
        Changed?.Invoke();
    }

    // ---- yetenek agacindan gelen degerler ----
    public static float DamageMultiplier => (1f + SkillTree.Total(SkillTree.Stat.DamagePercent) / 100f) * Charms.DamageMultiplier;
    public static int LifeSteal => Mathf.RoundToInt(SkillTree.Total(SkillTree.Stat.LifeSteal));
    public static int BonusHealth => Mathf.RoundToInt(SkillTree.Total(SkillTree.Stat.MaxHealth));
    public static int FlaskHealBonus => Mathf.RoundToInt(SkillTree.Total(SkillTree.Stat.FlaskHeal));
    public static float ExtraInvulnerability => SkillTree.Total(SkillTree.Stat.Invulnerability);
    public static float BonusStamina => SkillTree.Total(SkillTree.Stat.MaxStamina);
    public static float StaminaRegenMultiplier => 1f + SkillTree.Total(SkillTree.Stat.StaminaRegenPercent) / 100f;
    /// <summary>Agir saldiri / Ruh Vurusu (Guc II) acik mi.</summary>
    public static bool HasSpiritStrike => SkillTree.IsUnlocked("g2");
    /// <summary>Yere cakilma (Ceviklik IV: Golge Adimi) acik mi.</summary>
    public static bool HasGroundSlam => SkillTree.IsUnlocked("c4");
    public static float DashCostMultiplier => Mathf.Max(0f, 1f - SkillTree.Total(SkillTree.Stat.DashCostPercent) / 100f);
}
