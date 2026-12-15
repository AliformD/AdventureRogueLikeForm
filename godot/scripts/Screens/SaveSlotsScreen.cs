using AdventureRogueLikeForm.Logic;
using AdventureRogueLikeForm.Logic.Session;
using AdventureRogueLikeGodot.Ui;
using Godot;

namespace AdventureRogueLikeGodot.Screens;

/// <summary>Three save slots. New Game picks a slot to start in; Load Game loads one.</summary>
public partial class SaveSlotsScreen : Screen
{
    private readonly bool _forNewGame;
    private HBoxContainer _cards = null!;

    public SaveSlotsScreen(bool forNewGame) => _forNewGame = forNewGame;

    public override void Build()
    {
        AddBackdrop();
        var col = Look.Column(24, BoxContainer.AlignmentMode.Center);
        col.AddChild(Title(_forNewGame ? "New Game: Choose a Slot" : "Load Game"));
        _cards = Look.Row(30, BoxContainer.AlignmentMode.Center);
        col.AddChild(_cards);
        var back = Look.Row(0, BoxContainer.AlignmentMode.Center);
        back.AddChild(Look.Button("Back", () => Game.ShowScreen(new StartScreen())));
        col.AddChild(back);
        AddChild(Look.Centered(col));
        Refresh();
    }

    private void Refresh()
    {
        foreach (var c in _cards.GetChildren()) c.QueueFree();
        for (int slot = 1; slot <= GameSession.SlotCount; slot++)
            _cards.AddChild(SlotCard(slot));
    }

    private Control SlotCard(int slot)
    {
        var info = Session.SlotInfo(slot);
        var (panel, box) = Look.Window(12);
        panel.CustomMinimumSize = new Vector2(440, 330);
        bool active = slot == Session.ActiveSlot;
        box.AddChild(Look.Label($"Slot {slot}{(active ? "  (current)" : "")}", 30, Look.GoldLight, title: true));

        if (info.HasSave)
        {
            string progress = info.WorldBossesDefeated >= 3 ? "Final boss cleared!" : $"World Boss {info.WorldBossesDefeated}/3 defeated";
            var row = Look.Row(12);
            row.AddChild(Look.Icon(Look.ClassIcon(info.ClassName), 64, Look.ClassColor(info.ClassName)));
            row.AddChild(Look.Label($"{info.CharacterName}\n{info.ClassName}, level {info.Level}", 24, Look.Text));
            box.AddChild(row);
            box.AddChild(Look.Label(progress, 20, Look.TextDim));
            box.AddChild(Look.Label($"Last saved: {info.LastSaved.ToLocalTime():MMM d, yyyy h:mm tt}", 18, Look.TextDim));
        }
        else
        {
            box.AddChild(Look.Spacer(30));
            box.AddChild(Look.Label("Empty", 26, Look.TextDim, align: HorizontalAlignment.Center));
        }
        box.AddChild(Look.Spacer(0, expand: true));

        if (_forNewGame)
            box.AddChild(Look.Button("Start Here", () => StartHere(slot, info), 380));
        else if (info.HasSave)
            box.AddChild(Look.Button("Load", () => Load(slot), 380));
        if (info.HasSave)
            box.AddChild(Look.Button("Delete", () => Game.Confirm(
                $"Delete save slot {slot}: {info.CharacterName}, level {info.Level} {info.ClassName}?\n\nThis cannot be undone.",
                () => { Session.DeleteSlot(slot); Refresh(); }, "Delete Save"), 380, 48, 18));
        if (!_forNewGame)
        {
            var import = Look.Button("Import old save...", () => PickOldSave(slot, info), 380, 44, 17);
            import.TooltipText = "Bring a hero over from the old (WinForms) game.\nPick a file like Saves\\saveslot1.arlsave.json in the old game's folder.";
            box.AddChild(import);
        }
        return panel;
    }

    private void StartHere(int slot, SaveSlotInfo info)
    {
        if (info.HasSave)
            Game.Confirm($"Slot {slot} already has a save ({info.CharacterName}, level {info.Level} {info.ClassName}).\n\nOverwrite it with a new game?",
                () => Game.ShowScreen(new ClassSelectScreen(slot)), "Overwrite Save?");
        else
            Game.ShowScreen(new ClassSelectScreen(slot));
    }

    /// <summary>Lets the player pick a save file from the old game and copies it into this slot.</summary>
    private void PickOldSave(int slot, SaveSlotInfo info)
    {
        void Pick()
        {
            var dlg = new FileDialog
            {
                FileMode = FileDialog.FileModeEnum.OpenFile,
                Access = FileDialog.AccessEnum.Filesystem,
                Title = $"Pick an old save for slot {slot}",
                Filters = new[] { "*.arlsave.json, *.json ; Adventure Rogue-Like saves" },
                UseNativeDialog = true,
            };
            dlg.FileSelected += path =>
            {
                string? error = Session.ImportSave(path, slot);
                if (error != null) Game.Notify(error, "Import Save");
                else { Game.Notify($"Imported into slot {slot}. Press Load to play it.", "Import Save"); Refresh(); }
                dlg.QueueFree();
            };
            dlg.Canceled += dlg.QueueFree;
            AddChild(dlg);
            dlg.PopupCentered(new Vector2I(1100, 700));
        }

        if (info.HasSave)
            Game.Confirm($"Slot {slot} already has {info.CharacterName}. Replace it with the old save?", Pick, "Replace Save?");
        else Pick();
    }

    private void Load(int slot)
    {
        string? error = Session.LoadSlot(slot);
        if (error != null) { Game.Notify(error, "Load Game"); return; }
        Game.ShowScreen(new HubScreen($"Slot {slot} loaded."));
    }
}
