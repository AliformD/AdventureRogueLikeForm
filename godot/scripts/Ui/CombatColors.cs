using AdventureRogueLikeForm.Logic;
using Godot;

namespace AdventureRogueLikeGodot.Ui;

/// <summary>Colours for combat: resources, log lines, enemy frames.</summary>
public static class CombatColors
{
    public static Color Resource(ResourceType? type) => type switch
    {
        ResourceType.Anger => Look.RageRed,
        ResourceType.Energy => Look.EnergyYellow,
        ResourceType.Focus => Look.HpOrange,
        _ => Look.ManaBlue,
    };

    /// <summary>The colour of a combat log line (same idea as the WinForms log).</summary>
    public static Color Log(LogLevel level) => level switch
    {
        LogLevel.Header => Look.GoldLight,
        LogLevel.Damage => Look.Text,
        LogLevel.DamageCrit => Look.WowYellow,
        LogLevel.Heal or LogLevel.HealCrit => Look.HpGreen,
        LogLevel.DoT => Look.Rgb(200, 120, 255),
        LogLevel.CC => Look.Rgb(120, 200, 255),
        LogLevel.Miss or LogLevel.Dodge or LogLevel.Parry => Look.TextDim.Lightened(0.2f),
        LogLevel.EnemyAttack => Look.RedLight,
        LogLevel.Gold => Look.WowYellow,
        LogLevel.Mana or LogLevel.Resource => Look.ManaBlue.Lightened(0.2f),
        LogLevel.Debug => Look.Rgb(120, 120, 120),
        LogLevel.Dim => Look.TextDim,
        _ => Look.Text,
    };

    public static Color FromRgb(Rgb rgb) => rgb.IsEmpty ? Colors.Transparent : Color.Color8(rgb.R, rgb.G, rgb.B);

    /// <summary>The icon for an enemy card: its own type if there is one, else its family's.</summary>
    public static string EnemyIcon(Enemy enemy)
    {
        var type = (enemy.Type ?? "").Trim().ToLowerInvariant();
        if (ResourceLoader.Exists($"res://assets/Icons/{type}.png")) return type;
        return EnemyFrame.FamilyOf(enemy.Type) switch
        {
            "Undead" => "skeleton",
            "Dragonkin" => "dragon",
            "Demon" => "imp",
            "Construct" => "golem",
            "Elemental" => "flame",
            "Arcane" => "bolt",
            "Ooze" => "slime",
            "Sea" => "shark",
            "Vermin" => "scorpion",
            "Beast" => "wolf",
            _ => Look.ClassIcon(enemy.Class),
        };
    }
}
