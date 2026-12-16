using AdventureRogueLikeGodot.Ui;
using Godot;

namespace AdventureRogueLikeGodot.Screens;

/// <summary>
/// Camp. Campfires and fresh maps always heal; camp from town heals only after 3 wins.
/// You heal when you leave (40% health and resource, like the WinForms game).
/// Spell Book, Inventory, Talents and Craft open from camp, like the WinForms game.
/// </summary>
public partial class CampScreen : Screen
{
    private readonly bool _heals, _backToMap;
    public CampScreen(bool heals, bool backToMap) { _heals = heals; _backToMap = backToMap; }

    public override void Build()
    {
        AddBackdrop();
        Platform.GameAudio.Instance?.Play(AdventureRogueLikeForm.Logic.SoundRole.EnterRestMenu);
        var (panel, box) = Look.Window(18, 36);
        panel.CustomMinimumSize = new Vector2(760, 0);
        var flameRow = Look.Row(0, BoxContainer.AlignmentMode.Center);
        flameRow.AddChild(Look.Icon("flame", 110, Look.HpOrange));
        box.AddChild(flameRow);
        box.AddChild(Title("Camp"));
        box.AddChild(Look.Label(_heals
            ? "The fire is warm. You will rest and heal when you leave camp."
            : "You can't rest yet. Win more fights since your last rest to heal at camp.",
            22, _heals ? Look.HpGreen : Look.TextDim, align: HorizontalAlignment.Center, wrap: true));
        var tools = Look.Row(12, BoxContainer.AlignmentMode.Center);
        tools.AddChild(Look.Button("Spell Book", () => Game.ShowScreen(new SpellBookScreen(() => new CampScreen(_heals, _backToMap))), 260, 52, 20));
        tools.AddChild(Look.Button("Inventory", () => Game.ShowScreen(new CharacterScreen(() => new CampScreen(_heals, _backToMap), bag: true)), 260, 52, 20));
        var tools2 = Look.Row(12, BoxContainer.AlignmentMode.Center);
        tools2.AddChild(Look.Button(TalentButtonText(), () => Game.ShowScreen(new TalentScreen(() => new CampScreen(_heals, _backToMap))), 260, 52, 20));
        tools2.AddChild(Look.Button("Craft", () => Game.ShowScreen(new CraftScreen(() => new CampScreen(_heals, _backToMap))), 260, 52, 20));
        box.AddChild(tools);
        box.AddChild(tools2);
        var row = Look.Row(0, BoxContainer.AlignmentMode.Center);
        row.AddChild(Look.Button("Leave Camp", Leave, 420, 64, 26));
        box.AddChild(row);
        AddChild(Look.Centered(panel));
    }

    private void Leave()
    {
        Platform.GameAudio.Instance?.Play(AdventureRogueLikeForm.Logic.SoundRole.LeaveRestMenu);
        int? healed = Session.LeaveCamp(_heals);
        string? msg = healed is > 0 ? $"You rest and feel better (+{healed} HP)." : healed == 0 ? "You rest by the fire. You were already at full health." : null;
        if (_backToMap) Game.ShowScreen(new MapScreen(msg));
        else Game.ShowScreen(new HubScreen(msg));
    }
}
