using AdventureRogueLikeForm.Logic;
using AdventureRogueLikeGodot.Ui;
using Godot;

namespace AdventureRogueLikeGodot.Screens;

/// <summary>Create Hero: two random classes from the unlocked pool, a name box and a seed box.</summary>
public partial class ClassSelectScreen : Screen
{
    private const int MaxSeedLength = 24;
    private readonly int _slot;
    private LineEdit _name = null!, _seed = null!;

    public ClassSelectScreen(int slot) => _slot = slot;

    public override void Build()
    {
        AddBackdrop();
        var (panel, box) = Look.Window(18, 32);
        panel.CustomMinimumSize = new Vector2(1500, 0);
        box.AddChild(Title("Create Your Hero"));
        box.AddChild(Look.Label("Two classes have answered the call. Choose one and give your hero a name.", 22, Look.TextDim, align: HorizontalAlignment.Center));

        var form = new GridContainer { Columns = 2 };
        form.AddThemeConstantOverride("h_separation", 16);
        form.AddThemeConstantOverride("v_separation", 10);
        form.AddChild(Look.Label("Name", 24, Look.WowYellow, align: HorizontalAlignment.Right));
        _name = new LineEdit { PlaceholderText = "Leave empty for a random name", CustomMinimumSize = new Vector2(560, 48), MaxLength = 20 };
        form.AddChild(_name);
        form.AddChild(Look.Label("Seed", 24, Look.WowYellow, align: HorizontalAlignment.Right));
        _seed = new LineEdit { PlaceholderText = "Optional: type a seed to replay a run", CustomMinimumSize = new Vector2(560, 48), MaxLength = MaxSeedLength };
        form.AddChild(_seed);
        var formRow = Look.Row(0, BoxContainer.AlignmentMode.Center);
        formRow.AddChild(form);
        box.AddChild(formRow);

        var cards = Look.Row(40, BoxContainer.AlignmentMode.Center);
        foreach (var cls in Session.RollClassChoices())
            cards.AddChild(ClassCard(cls));
        box.AddChild(cards);

        var back = Look.Row(0, BoxContainer.AlignmentMode.Center);
        back.AddChild(Look.Button("Back", () => Game.ShowScreen(new SaveSlotsScreen(forNewGame: true))));
        box.AddChild(back);
        AddChild(Look.Centered(panel));
        _name.GrabFocus();
    }

    private Control ClassCard(string cls)
    {
        var color = Look.ClassColor(cls);
        var (panel, box) = Look.Window(12, 20);
        var style = Look.Box(Look.Panel2.Darkened(0.2f), color, 3, 10, 20);
        panel.AddThemeStyleboxOverride("panel", style);
        panel.CustomMinimumSize = new Vector2(560, 470);

        var iconRow = Look.Row(0, BoxContainer.AlignmentMode.Center);
        iconRow.AddChild(Look.Icon(Look.ClassIcon(cls), 128, color));
        box.AddChild(iconRow);
        box.AddChild(Look.Label(cls, 40, color, title: true, align: HorizontalAlignment.Center));
        box.AddChild(Look.Label(GameRun.ClassDescription(cls), 20, Look.Text, align: HorizontalAlignment.Center, wrap: true));
        box.AddChild(Look.Spacer(0, expand: true));
        box.AddChild(Look.Button($"Play {cls}", () => Pick(cls), 480, 62, 24));
        return panel;
    }

    private void Pick(string cls)
    {
        Session.StartNewRun(_slot, cls, _name.Text, _seed.Text);
        Game.ShowScreen(new HubScreen($"A new adventure begins. Seed: {Session.Run!.RunSeed}"));
    }
}
