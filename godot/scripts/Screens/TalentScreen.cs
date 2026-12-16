using System;
using System.Linq;
using AdventureRogueLikeForm.Logic;
using AdventureRogueLikeGodot.Ui;
using Godot;

namespace AdventureRogueLikeGodot.Screens;

/// <summary>
/// Talents (today's simple talents, same as the WinForms game): spend Talent Points on ranks.
/// Lower rows open after enough points are spent. The deeper talent trees from Design come later.
/// </summary>
public partial class TalentScreen : Screen
{
    private readonly Func<Screen> _back;
    public TalentScreen(Func<Screen> back) => _back = back;

    public override void Build()
    {
        AddBackdrop();
        var run = Session.Run;
        if (run == null) { Game.ShowScreen(new StartScreen()); return; }
        var p = run.Player;

        var (panel, box) = Look.Window(10, 28);
        panel.CustomMinimumSize = new Vector2(1300, 920);
        box.AddChild(Title("Talents"));
        box.AddChild(Look.Label($"Talent Points: {p.TalentPoints}   (spent: {TalentLibrary.PointsSpent(p)})", 24, Look.WowYellow, align: HorizontalAlignment.Center));
        bool relics = run.WorldBossesDefeated > 0;

        var (scroll, list) = ListRows.Scroll();
        box.AddChild(scroll);
        var trees = TalentLibrary.GetTrees(p.ClassType);
        if (trees.Count == 0) list.AddChild(Look.Label("This class has no talents yet.", 20, Look.TextDim));
        foreach (var tree in trees)
        {
            ListRows.Header(list, $"{tree.Name}  ({TalentLibrary.PointsInTree(p, tree)} points)  {tree.Description}");
            foreach (var talent in tree.Talents.OrderBy(t => t.Row).ThenBy(t => t.Column))
            {
                int rank = TalentLibrary.GetRank(p, talent.Id);
                var row = ListRows.Row(list, $"{talent.Name}\n{talent.Description}");
                ListRows.Cell(row, $"Row {talent.Row}  {talent.Name}   {rank}/{talent.MaxRank}", 420, rank > 0 ? Look.GoldLight : Look.Text);
                ListRows.Cell(row, talent.Description, 0, Look.TextDim, 18);
                string? why = TalentLibrary.WhyCannotSpend(p, talent, relics);
                if (why == null)
                    ListRows.Button(row, "+ Rank", () =>
                    {
                        TalentLibrary.TrySpend(p, talent.Id, relics);
                        Platform.GameAudio.Instance?.Play(SoundRole.EquipGear);
                        Game.ShowScreen(new TalentScreen(_back));
                    }, 150);
                else
                    ListRows.Cell(row, why, 300, Look.TextDim, 16);
            }
        }

        var bottom = Look.Row(0, BoxContainer.AlignmentMode.Center);
        bottom.AddChild(Look.Button("Done", () => Game.ShowScreen(_back()), 300, 56));
        box.AddChild(bottom);
        AddChild(Look.Centered(panel));
    }
}
