/// <summary>
/// Yetenek agacini (SkillTreeUI) acabilen her sey: Yetenek Ustasi NPC'si, Tabut ...
/// Pencerenin basligi DisplayName, altindaki soz Greeting olur.
/// </summary>
public interface ISkillTrainer
{
    string DisplayName { get; }
    string Greeting { get; }
}
