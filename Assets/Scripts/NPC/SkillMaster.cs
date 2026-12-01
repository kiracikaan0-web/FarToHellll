using UnityEngine;

/// <summary>
/// Yetenek ustasi NPC (GDD: yetenek agaci karakteri). Yanina gelip E ile yetenek agacini (SkillTreeUI) acar;
/// altin harcayarak hasar, can, stamina gibi kalici yukseltmeler alinir. Yetenekler: SkillTree (PlayerUpgrades.cs).
/// Gorunum / ipucu / etkilesim: NpcBase (Appearance alanina tasarimci gorselini surukle).
/// </summary>
public class SkillMaster : NpcBase, ISkillTrainer
{
    private void Reset()
    {
        displayName = "Yetenek Ustası";
        greeting = "Bildiklerim sana güç verir... altınının karşılığında.";
        promptText = "E  ·  Yetenekler";
    }

    protected override void OnInteract() => SkillTreeUI.Open(this);
    protected override bool IsWindowOpen => SkillTreeUI.IsOpenFor(this);
    protected override Sprite PlaceholderSprite(float ppu) => PlaceholderIcons.SkillMaster(ppu);
}
