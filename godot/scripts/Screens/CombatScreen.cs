using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using AdventureRogueLikeForm.Logic;
using AdventureRogueLikeGodot.Combat;
using AdventureRogueLikeGodot.Combat.Qte;
using AdventureRogueLikeGodot.Ui;
using Godot;

namespace AdventureRogueLikeGodot.Screens;

/// <summary>
/// A fight. Pokémon-style rounds: pick a move (keys 1-6 cast, W wait, I item, F flee), then the rules code
/// works out the round and this screen plays it back beat by beat: the narration line, the bars sliding,
/// floating numbers, a shake on crits. Hold Space to play a round faster.
/// </summary>
public partial class CombatScreen : Screen
{
    private readonly Enemy _enemy;
    private readonly bool _isElite, _isBoss;
    private CombatEngine _engine = null!;

    private UnitCard _hero = null!, _foe = null!;
    private EnemyPortrait _foeArt = null!;
    private Label _narration = null!, _turnOrder = null!;
    private RichTextLabel _log = null!;
    private readonly List<Button> _spellButtons = new();
    private Button _wait = null!, _item = null!, _flee = null!, _speed = null!, _qteButton = null!;
    private readonly QteBridge _qte = new();
    private readonly QteDeck _qteDeck = new(new System.Random());   // which prompt type to show (never a recent one); not the fight's dice
    private QteHost _ring = null!;

    /// <summary>
    /// For testing: start Godot with <c>-- --test-qte=Rune</c> (any QtePrompt name, or several joined by commas)
    /// and only those prompts show up, in turn.
    /// </summary>
    private static readonly QtePrompt[] ForcedQte = OS.GetCmdlineUserArgs()
        .Where(a => a.StartsWith("--test-qte="))
        .SelectMany(a => a["--test-qte=".Length..].Split(','))
        .Select(n => System.Enum.TryParse<QtePrompt>(n.Trim(), true, out var p) ? (QtePrompt?)p : null)
        .Where(p => p != null).Select(p => p!.Value).ToArray();
    private int _forcedAt;

    /// <summary>The next --test-qte prompt that fits this reaction (null when testing is off or none fits).</summary>
    private QtePrompt? NextForced(ReactionKind kind)
    {
        for (int i = 0; i < ForcedQte.Length; i++)
        {
            var p = ForcedQte[_forcedAt++ % ForcedQte.Length];
            if (QteCatalog.Info(p).Fits(kind)) return p;
        }
        return null;
    }
    private CombatSnapshot _shown = null!;
    private int _played;
    private PopupMenu _itemMenu = null!;
    private List<ConsumableItem> _itemChoices = new();
    private bool _busy;
    private readonly StringBuilder _plainLog = new();
    private PanelContainer _spellInfo = null!;
    private Label _spellInfoText = null!;
    private readonly string[] _spellTips = new string[6];
    private readonly Dictionary<Button, string> _buttonTips = new();

    public CombatScreen(Enemy enemy, bool isElite, bool isBoss)
    {
        _enemy = enemy;
        _isElite = isElite;
        _isBoss = isBoss;
    }

    public override void Build()
    {
        AddBackdrop();
        _engine = Session.StartFight(_enemy);
        var audio = Platform.GameAudio.Instance;
        if (_isBoss) audio?.PlayMusic(SoundRole.BossBattleTheme);
        else if (_enemy.Name.StartsWith("Legendary ", System.StringComparison.OrdinalIgnoreCase)) audio?.PlayMusic(SoundRole.LegendaryEnemyEnters);
        else if (_isElite) audio?.PlayMusic(SoundRole.EliteEnemyEnters);
        var player = _engine.Player;

        var root = new MarginContainer();
        root.SetAnchorsPreset(LayoutPreset.FullRect);
        foreach (var side in new[] { "left", "right", "top", "bottom" }) root.AddThemeConstantOverride($"margin_{side}", 28);
        AddChild(root);

        var columns = Look.Row(24);
        root.AddChild(columns);

        // ── Left: the stage (enemy top-right, hero bottom-left) and the move buttons ──
        var stage = Look.Column(16);
        stage.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        columns.AddChild(stage);

        // Pokémon-style: the creature's picture stands next to its card.
        var foeRow = Look.Row(20, BoxContainer.AlignmentMode.End);
        _foeArt = new EnemyPortrait(300);
        foeRow.AddChild(_foeArt);
        _foe = new UnitCard(enemyCard: true);
        _foe.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        foeRow.AddChild(_foe);
        stage.AddChild(foeRow);

        _narration = Look.Label("", 30, Look.Text, align: HorizontalAlignment.Center, wrap: true);
        _narration.CustomMinimumSize = new Vector2(0, 110);
        _narration.VerticalAlignment = VerticalAlignment.Center;
        _narration.SizeFlagsVertical = SizeFlags.ExpandFill;
        stage.AddChild(_narration);

        var heroRow = Look.Row(0);
        _hero = new UnitCard(enemyCard: false);
        heroRow.AddChild(_hero);
        stage.AddChild(heroRow);

        _turnOrder = Look.Label("", 19, Look.TextDim, align: HorizontalAlignment.Center, wrap: true);
        stage.AddChild(_turnOrder);

        var (movesPanel, moves) = Look.Window(10, 16);
        var grid = new GridContainer { Columns = 3 };
        grid.AddThemeConstantOverride("h_separation", 10);
        grid.AddThemeConstantOverride("v_separation", 10);
        for (int i = 0; i < 6; i++)
        {
            int slot = i;
            var b = Look.Button("", () => Act(PlayerAction.Cast(slot)), 330, 74, 19);
            b.ClipText = true;
            // Spell details show in a small box over the combat log (see ShowSpellInfo), not as a tooltip by the
            // mouse: a tooltip there sat right on top of the hero's quick-time ring.
            b.MouseEntered += () => ShowSpellInfo(slot);
            b.MouseExited += HideSpellInfo;
            _spellButtons.Add(b);
            grid.AddChild(b);
        }
        moves.AddChild(grid);
        var actions = Look.Row(10, BoxContainer.AlignmentMode.Center);
        _wait = Look.Button("Wait (W)", () => Act(PlayerAction.Wait()), 205, 54, 19);
        _wait.TooltipText = "Skip your move and regain some resource.";
        _item = Look.Button("Item (I)", OpenItems, 205, 54, 19);
        _flee = Look.Button("Flee (F)", () => Act(PlayerAction.Flee()), 205, 54, 19);
        actions.AddChild(_wait); actions.AddChild(_item); actions.AddChild(_flee);
        _speed = Look.Button(SpeedText(), CycleSpeed, 230, 54, 15);
        _speed.TooltipText = "How fast rounds play back (S). Hold Space to go faster for one round; click to skip a step.";
        actions.AddChild(_speed);
        _qteButton = Look.Button(QteText(), CycleQte, 230, 54, 15);
        _qteButton.TooltipText = $"Quick-time prompts (Q). {QteCatalog.All.Count} kinds turn up at random: keys, timing, mashing, clicking, dragging, drawing... "
            + "Each one tells you what to do.\n"
            + "Perfect = a lot more damage or healing, or a lot less damage taken. Bigger prompts pay more. Missing never hurts.\n"
            + "Assist = more time and only one-button prompts, Hard = less time, Off = no prompts.";
        actions.AddChild(_qteButton);
        // Keys drive the fight (1-6, W, I, F, Space to speed up), so buttons never take keyboard focus:
        // otherwise holding Space would "press" the last clicked spell again.
        foreach (var b in _spellButtons.Append(_wait).Append(_item).Append(_flee).Append(_speed).Append(_qteButton)) b.FocusMode = FocusModeEnum.None;
        foreach (var b in new[] { _wait, _speed, _qteButton }) { b.TooltipText = Look.WrapTip(b.TooltipText); _buttonTips[b] = b.TooltipText; }
        moves.AddChild(actions);
        stage.AddChild(movesPanel);

        // ── Right: the combat log ──
        var (logPanel, logBox) = Look.Window(8, 14);
        logPanel.CustomMinimumSize = new Vector2(520, 0);
        stage.CustomMinimumSize = new Vector2(1280, 0);
        logBox.AddChild(Look.Label("Combat Log", 24, Look.GoldLight, title: true));
        _log = new RichTextLabel { BbcodeEnabled = true, ScrollFollowing = true, SizeFlagsVertical = SizeFlags.ExpandFill, SelectionEnabled = true };
        logBox.AddChild(_log);
        columns.AddChild(logPanel);

        _spellInfo = new PanelContainer { Visible = false, MouseFilter = MouseFilterEnum.Ignore, ZIndex = 15 };
        var infoStyle = Look.Box(Look.Bg, Look.Gold, 2, 6, 14);
        infoStyle.ShadowColor = new Color(0, 0, 0, 0.7f);
        infoStyle.ShadowSize = 10;
        _spellInfo.AddThemeStyleboxOverride("panel", infoStyle);
        _spellInfo.SetAnchorsPreset(LayoutPreset.BottomRight);
        _spellInfo.GrowHorizontal = GrowDirection.Begin;
        _spellInfo.GrowVertical = GrowDirection.Begin;
        _spellInfo.OffsetLeft = _spellInfo.OffsetRight = -46;
        _spellInfo.OffsetTop = _spellInfo.OffsetBottom = -46;
        _spellInfoText = Look.Label("", 17, Look.Text, wrap: true);
        _spellInfoText.CustomMinimumSize = new Vector2(452, 0);
        _spellInfo.AddChild(_spellInfoText);
        AddChild(_spellInfo);

        _itemMenu = new PopupMenu();
        _itemMenu.IndexPressed += i => { if (i < _itemChoices.Count) Act(PlayerAction.UseItem(_itemChoices[(int)i])); };
        AddChild(_itemMenu);
        _ring = new QteHost();
        AddChild(_ring);
        ApplyQteMode();

        // ── Start ──
        _hero.Show(player.Name, $"Level {player.Level} {player.ClassType}", Look.ClassIcon(player.ClassType), Look.ClassColor(player.ClassType), "", Colors.Transparent);
        var frame = EnemyFrame.For(_enemy);
        _foe.Show(_enemy.Name, $"Level {_enemy.Level} {_enemy.Class}  ·  {frame.Family}", _enemy.UsesScript ? "skull" : Look.ClassIcon(_enemy.Class),
            CombatColors.FromRgb(frame.Color), frame.TierLabel, CombatColors.FromRgb(frame.TierColor));
        _foeArt.Show(_enemy, CombatColors.FromRgb(frame.Color));
        var snap = _engine.TakeSnapshot();
        SetBars(snap, animate: false);

        AddLog($"[color=#{Look.Gold.ToHtml(false)}]━━━━━━━━  BATTLE START  ━━━━━━━━[/color]", "BATTLE START");
        AddLog($"{player.Name} ({player.ClassType} Lv.{player.Level}) vs {_enemy.Name} (Lv.{_enemy.Level})", null);
        if (_enemy.IsElite) AddLog($"[color=#{Look.GoldLight.ToHtml(false)}]ELITE ENEMY![/color]", "ELITE ENEMY!");
        string speedLine = _engine.PlayerIsFaster ? "You are faster: you act first each round."
            : $"{_enemy.Name} is faster: it acts first unless you use a priority move.";
        AddLog(speedLine, null);
        _narration.Text = (_isBoss ? $"{_enemy.Name} blocks your path!" : $"A wild {_enemy.Name} appears!") + $"\nWhat will {player.Name} do?";
        RefreshControls();
    }

    // ── Input ───────────────────────────────────────────────────────

    public override void _UnhandledInput(InputEvent e)
    {
        if (e is not InputEventKey { Pressed: true, Echo: false } key) return;
        if (key.Keycode == Key.S) { CycleSpeed(); GetViewport().SetInputAsHandled(); return; }
        if (key.Keycode == Key.Q && !_busy) { CycleQte(); GetViewport().SetInputAsHandled(); return; }
        if (_busy) return;
        switch (key.Keycode)
        {
            case >= Key.Key1 and <= Key.Key6:
                int slot = (int)(key.Keycode - Key.Key1);
                if (slot < _spellButtons.Count && !_spellButtons[slot].Disabled) Act(PlayerAction.Cast(slot));
                break;
            case Key.W: Act(PlayerAction.Wait()); break;
            case Key.F: Act(PlayerAction.Flee()); break;
            case Key.I: OpenItems(); break;
            default: return;
        }
        GetViewport().SetInputAsHandled();
    }

    private static string SpeedText() => $"Speed: {Speed} (S)";

    private void CycleSpeed()
    {
        GameplaySettingsStore.Current.TextSpeed = BeatTiming.Next(Speed);
        GameplaySettingsStore.Save();
        _speed.Text = SpeedText();
    }

    private static QteMode Qte => GameplaySettingsStore.Current.Qte;
    private static string QteText() => $"QTE: {Qte} (Q)";

    private void CycleQte()
    {
        if (_busy) return;
        GameplaySettingsStore.Current.Qte = QteTiming.Next(Qte);
        GameplaySettingsStore.Save();
        _qteButton.Text = QteText();
        ApplyQteMode();
    }

    /// <summary>QTEs off = nobody answers the rules code, so every number is exactly as before.</summary>
    private void ApplyQteMode()
    {
        _engine.Reactions = Qte == QteMode.Off ? null : _qte;
        if (ForcedQte.Length > 0) _qte.Chance = 1;   // testing a prompt: show it on every hit
    }

    public override void _ExitTree() => _qte.Close();

    private void OpenItems()
    {
        if (_busy) return;
        _itemChoices = _engine.Player.Bag.OfType<ConsumableItem>().ToList();
        _itemMenu.Clear();
        if (_itemChoices.Count == 0) { _narration.Text = "You have no items to use."; return; }
        foreach (var item in _itemChoices)
            _itemMenu.AddItem($"{item.ItemName}  x{item.StackCount}  ({item.Description})");
        _itemMenu.Position = (Vector2I)_item.GlobalPosition + new Vector2I(0, -40 * _itemChoices.Count - 20);
        _itemMenu.Popup();
    }

    // ── A round ─────────────────────────────────────────────────────

    /// <summary>Plays one round. An error inside is written to crash_log.txt and the fight carries on.</summary>
    private async void Act(PlayerAction action)
    {
        try { await PlayRound(action); }
        catch (System.Exception ex)
        {
            Platform.CrashLog.Write(ex, "combat round");
            if (!IsInstanceValid(this)) return;
            _busy = false;
            _narration.Text = "Something went wrong in that round (saved to crash_log.txt). Pick your next move.";
            RefreshControls();
        }
    }

    private async Task PlayRound(PlayerAction action)
    {
        if (_busy || !_engine.CombatActive) return;
        _busy = true;
        HideSpellInfo();
        RefreshControls();

        _shown = _engine.TakeSnapshot();
        _played = 0;
        var result = _engine.Reactions == null ? _engine.ExecuteRound(action) : await RunRoundWithQtes(action);
        if (!IsInstanceValid(this)) return;
        if (action.Kind == PlayerActionKind.UseConsumable && !result.NotEnoughResource)
            Platform.GameAudio.Instance?.Play(SoundRole.UseConsumable);
        if (result.NotEnoughResource)
        {
            FlushLog(result.Log);
            Platform.GameAudio.Instance?.Play(SoundRole.SpellButtonUnavailable);
            _narration.Text = result.Log.LastOrDefault()?.Text.Trim().TrimStart('✗').Trim() ?? "You can't do that now.";
            _busy = false;
            RefreshControls();
            return;
        }

        await PlayBeats(result);
        if (!IsInstanceValid(this)) return;

        _busy = false;
        _skipBeat = false;   // a click on the last beat must not also skip the win / flee message
        if (result.Fled) { Platform.GameAudio.Instance?.StopMusic(); Session.FightFled(); await Pause(0.8f); if (IsInstanceValid(this)) LeaveAfterFlee(); return; }
        if (result.CombatEnded) { await EndFight(result.Victory); return; }

        _narration.Text = $"What will {_engine.Player.Name} do?";
        RefreshControls();
    }

    /// <summary>
    /// Works the round out on a helper thread so it can stop for QTEs (see QteBridge). At each stop:
    /// play what already happened, show the ring, send the result back.
    /// </summary>
    private async Task<CombatActionResult> RunRoundWithQtes(PlayerAction action)
    {
        var round = Task.Run(() => _engine.ExecuteRound(action));
        while (!round.IsCompleted)
        {
            if (_qte.TryTake(out var pending))
            {
                var result = ReactionResult.None;
                try { result = await RunQte(pending.Request); }
                finally { pending.Answer(result); }
                if (!IsInstanceValid(this)) return await round;
            }
            else await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
        return await round;
    }

    private async Task<ReactionResult> RunQte(ReactionRequest request)
    {
        // First catch up: play the finished beats, then show the lines of the moment in progress ("You cast Frostbolt!").
        if (request.RoundSoFar is { } soFar)
        {
            await PlayBeats(soFar, finalPart: false);
            if (!IsInstanceValid(this)) return ReactionResult.None;
            int start = soFar.Beats.Count == 0 ? 0 : soFar.Beats[^1].LogStart + soFar.Beats[^1].LogCount;
            var now = Narration.LinesFor(soFar.Log.Skip(start)).Take(2).ToList();
            if (now.Count > 0) _narration.Text = string.Join("\n", now);
        }

        bool defense = request.Kind == ReactionKind.Defense;
        var center = (defense || request.Kind == ReactionKind.Heal ? _hero.IconCenter : _foeArt.Center) - GlobalPosition;
        var mode = Qte;
        var type = NextForced(request.Kind) ?? _qteDeck.Next(request.Kind, mode);
        request.Size = QteCatalog.Info(type).Size;   // big prompts pay out more
        string action = request.Kind switch
        {
            ReactionKind.Defense when request.IsBigHit => $"BRACE!  {ReactionRules.DefenseName(_engine.Player.ClassType)}!",
            ReactionKind.Defense => $"{ReactionRules.DefenseName(_engine.Player.ClassType)}!",
            ReactionKind.Heal => "Heal!",
            _ => "Strike!",
        };
        var color = defense ? (request.IsBigHit ? Look.RedLight : Look.Rgb(130, 200, 255)) : request.Kind == ReactionKind.Heal ? Look.HpGreen : Look.GoldLight;
        var audio = Platform.GameAudio.Instance;
        audio?.Play(SoundRole.TooltipHover);   // wind-up cue

        // Prompts that need room go beside the hero frame (it sits at the screen edge), or on the enemy picture.
        var heroFrame = _hero.GetGlobalRect();
        var stage = defense || request.Kind == ReactionKind.Heal
            ? new Vector2(heroFrame.End.X + 340, heroFrame.GetCenter().Y) - GlobalPosition
            : center;
        var result = await _ring.Run(type, request.Kind, request.IsBigHit, mode, center, stage, action, color);
        if (!IsInstanceValid(this)) return ReactionResult.None;
        audio?.Play(result switch
        {
            ReactionResult.Perfect => SoundRole.ConditionalSpellReady,   // chime
            ReactionResult.Good => SoundRole.ButtonHover,
            _ => SoundRole.SpellButtonUnavailable,                        // thud
        });
        await _ring.ShowResult(result);
        return result;
    }

    /// <summary>Plays the beats not shown yet. finalPart = the round is over (also refresh the auras).</summary>
    private async Task PlayBeats(CombatActionResult result, bool finalPart = true)
    {
        var beats = result.Beats.Count > 0 || !finalPart ? result.Beats.ToList()
            : new List<CombatBeat> { new() { LogStart = 0, LogCount = result.Log.Count, Snapshot = _engine.TakeSnapshot(), Kind = BeatKind.PlayerAction } };
        var shown = _shown;

        for (; _played < beats.Count; _played++)
        {
            var beat = beats[_played];
            _skipBeat = false;
            var entries = result.Log.GetRange(beat.LogStart, beat.LogCount);
            FlushLog(entries);
            var lines = BeatTiming.LinesToShow(entries);
            if (lines.Count > 0) _narration.Text = string.Join("\n", lines);

            // Animation, sound and bars all at the start of the beat, then a short read.
            var effects = BeatEffects.For(shown, beat.Snapshot, entries);
            HitKind? hit = HitSounds.FromLog(entries, _engine.Player, _engine.PlayerLoadout, _enemy);
            if (effects.Count > 0) PlayStepSound(effects[0], hit);
            int onHero = 0, onFoe = 0;
            string? cast = HitSounds.CastName(entries, _enemy);
            foreach (var fx in effects)
                Float(fx, hit, fx.OnPlayer ? onHero++ : onFoe++, cast);
            SetBars(beat.Snapshot, animate: true);
            shown = _shown = beat.Snapshot;

            await Pause((float)BeatTiming.Seconds(beat.Kind, lines.Count, Speed));
            if (!IsInstanceValid(this)) return;
        }
        if (finalPart) RefreshAuras();
    }

    private static TextSpeed Speed => GameplaySettingsStore.Current.TextSpeed;

    /// <summary>One sound per beat, in time with what you see: the hit's own sound (fire, sword...), a crit on top.</summary>
    private static void PlayStepSound(BeatFx fx, HitKind? hit)
    {
        var audio = Platform.GameAudio.Instance;
        if (audio == null) return;
        if (fx.Kind == FxKind.Damage && hit.HasValue)
        {
            var role = HitSounds.SoundFor(hit.Value);
            audio.Play(audio.HasSound(role) ? role : SoundFor(fx));
            if (fx.Crit) audio.Play(fx.OnPlayer ? SoundRole.PlayerHitByCrit : SoundRole.PlayerCrit);
            return;
        }
        audio.Play(SoundFor(fx));
    }

    private static SoundRole SoundFor(BeatFx fx) => fx.Kind switch
    {
        FxKind.Heal => SoundRole.PlayerHealed,
        FxKind.Miss => fx.Text == "Dodge" ? SoundRole.PlayerDodge : fx.Text == "Parry" ? SoundRole.PlayerParry : SoundRole.PlayerMiss,
        _ when fx.OnPlayer => fx.Crit ? SoundRole.PlayerHitByCrit : SoundRole.EnemyHitsPlayer,
        _ => fx.Crit ? SoundRole.PlayerCrit : SoundRole.PlayerHit,
    };

    /// <summary>Floating damage numbers take the colour of the school that hit (red for physical).</summary>
    private static Color DamageColor(HitKind? hit) => hit switch
    {
        HitKind.Fire => Look.Rgb(255, 130, 40),
        HitKind.Frost or HitKind.Water => Look.Rgb(110, 190, 255),
        HitKind.Nature => Look.Rgb(120, 220, 80),
        HitKind.Poison => Look.Rgb(150, 230, 60),
        HitKind.Lightning => Look.Rgb(140, 200, 255),
        HitKind.Shadow or HitKind.Curse => Look.Rgb(180, 110, 240),
        HitKind.Holy => Look.Rgb(255, 240, 140),
        HitKind.Arcane => Look.Rgb(240, 120, 240),
        _ => Look.Rgb(255, 90, 80),
    };

    /// <summary>Waits, but goes 4x faster while Space is held, and ends at once on a click (skip this beat).</summary>
    private async Task Pause(float seconds)
    {
        // Count real time passed (not the timer's asked-for time), so a slow frame rate can't stretch rounds.
        float left = seconds;
        ulong last = Time.GetTicksMsec();
        while (left > 0 && IsInstanceValid(this) && !_skipBeat)
        {
            await ToSignal(GetTree().CreateTimer(Mathf.Min(0.03f, left)), SceneTreeTimer.SignalName.Timeout);
            ulong now = Time.GetTicksMsec();
            float passed = (now - last) / 1000f;
            last = now;
            left -= Input.IsKeyPressed(Key.Space) ? passed * 4 : passed;
        }
    }

    private bool _skipBeat;
    private bool _pressDuringRound;


    public override void _Input(InputEvent e)
    {
        // Quick-time input (Space, a click, arrow keys or WASD) goes to the prompt while one is showing.
        if (_ring != null && _ring.Active && _ring.HandleInput(e))
        {
            if (e is InputEventMouseButton) _pressDuringRound = true;
            GetViewport().SetInputAsHandled();
            return;
        }
        // A left click anywhere while a round plays skips the rest of the current beat.
        // Buttons act when the mouse is let go, so both the press and the release are swallowed here:
        // otherwise a press held through the round would cast a spell on release.
        if (e is not InputEventMouseButton { ButtonIndex: MouseButton.Left } mb) return;
        if (_busy)
        {
            if (mb.Pressed) { _skipBeat = true; _pressDuringRound = true; }
            GetViewport().SetInputAsHandled();
        }
        else if (!mb.Pressed && _pressDuringRound)
        {
            _pressDuringRound = false;
            GetViewport().SetInputAsHandled();
        }
        else if (mb.Pressed) _pressDuringRound = false;
    }

    private async Task EndFight(bool victory)
    {
        AddLog(victory
            ? $"[color=#{Look.Gold.ToHtml(false)}]VICTORY! {_enemy.Name} has been slain![/color]"
            : $"[color=#{Look.RedLight.ToHtml(false)}]You have been defeated...[/color]",
            victory ? $"VICTORY! {_enemy.Name} has been slain!" : "You have been defeated...");
        _narration.Text = victory ? $"{_enemy.Name} was defeated! You win!" : "You have been defeated...";
        if (victory) Platform.GameAudio.Instance?.Play(SoundRole.EnemyDefeated);
        RefreshControls();
        await Pause(1.4f);
        if (!IsInstanceValid(this)) return;

        if (victory)
        {
            var reward = Session.FightWon(_enemy);
            if (reward.RunWon) Game.ShowScreen(new RunEndScreen(victory: true, reward.NewlyUnlockedClass));
            else Game.ShowScreen(new VictoryScreen(reward, _plainLog.ToString(), backToMap: !_isBoss));
        }
        else
        {
            Session.FightLost();
            Game.ShowScreen(new RunEndScreen(victory: false, null));
        }
    }

    private void LeaveAfterFlee()
    {
        if (_isBoss) Game.ShowScreen(new HubScreen("You got away from the boss."));
        else Game.ShowScreen(new MapScreen("You got away. Pick a stop when you are ready."));
    }

    // ── Drawing helpers ─────────────────────────────────────────────

    private void SetBars(CombatSnapshot s, bool animate)
    {
        var p = _engine.Player;
        _hero.SetBars(s.PlayerHp, s.PlayerMaxHp, s.PlayerResource, s.PlayerMaxResource, s.PlayerResourceType.ToString(), CombatColors.Resource(s.PlayerResourceType), animate);
        _foe.SetBars(s.EnemyHp, s.EnemyMaxHp, s.EnemyResource, 100, _enemy.ResourceName, CombatColors.Resource(_enemy.ResourceType), animate);
    }

    private void RefreshAuras()
    {
        _hero.SetAuras(_engine.PlayerEffects);
        _foe.SetAuras(_engine.EnemyEffects);
    }

    private void RefreshControls()
    {
        var p = _engine.Player;
        bool canAct = !_busy && _engine.CombatActive;
        _qteButton.Disabled = _busy;
        // No tooltips while a round plays: they would pop up over the quick-time rings.
        foreach (var (button, tip) in _buttonTips) button.TooltipText = _busy ? "" : tip;
        for (int i = 0; i < _spellButtons.Count; i++)
        {
            var b = _spellButtons[i];
            if (i >= _engine.PlayerLoadout.Count) { b.Text = $"{i + 1}  (empty)"; b.Disabled = true; _spellTips[i] = ""; continue; }
            var spell = _engine.PlayerLoadout[i];
            int cd = i < _engine.SpellCooldowns.Length ? _engine.SpellCooldowns[i] : 0;
            bool afford = _engine.CanAffordSpell(spell);
            bool conditions = _engine.AreConditionsMet(spell, true);
            string? ccBlock = _engine.CombatActive ? _engine.PlayerCcBlockReason(spell) : null;
            string cost = _engine.SpellCostText(spell);
            string state = cd > 0 ? $"  ·  {cd} round{(cd == 1 ? "" : "s")}" : ccBlock != null ? "  ·  blocked" : !afford ? "  ·  not enough" : "";
            b.Text = $"{i + 1}  {spell.SpellName}\n{cost}{state}";
            b.Disabled = !canAct || cd > 0 || !afford || !conditions || ccBlock != null;
            _spellTips[i] = (ccBlock != null ? ccBlock + "\n\n" : "") + CombatInfo.DescribeSpell(spell, p.ResourceName);
        }
        _wait.Disabled = _item.Disabled = _flee.Disabled = !canAct;
        _turnOrder.Text = _engine.CombatActive ? CombatInfo.DescribeTurnOrder(_engine) : "";
        RefreshAuras();
        // The mouse may still rest on a spell when the round ends: show its details again.
        int hovered = _spellButtons.FindIndex(b => b.IsHovered());
        if (canAct && hovered >= 0) ShowSpellInfo(hovered);
    }

    /// <summary>Shows a spell's details in the box over the bottom of the combat log, far from both QTE rings.</summary>
    private void ShowSpellInfo(int slot)
    {
        if (_busy || (_ring?.Active ?? false) || slot >= _spellTips.Length || string.IsNullOrEmpty(_spellTips[slot])) return;
        _spellInfoText.Text = _spellTips[slot];
        _spellInfo.ResetSize();
        _spellInfo.Visible = true;
    }

    private void HideSpellInfo() => _spellInfo.Visible = false;

    private void FlushLog(List<LogEntry> entries)
    {
        foreach (var e in entries)
        {
            if (e.Level == LogLevel.Debug && !Session.DevMode) continue;
            string text = e.Text.TrimEnd();
            if (text.Length == 0) continue;
            var color = CombatColors.Log(e.Level).ToHtml(false);
            AddLog($"[color=#{color}]{EscapeBb(text)}[/color]", text);
        }
    }

    private void AddLog(string bbcode, string? plain)
    {
        _log.AppendText(bbcode + "\n");
        _plainLog.AppendLine(plain ?? bbcode);
    }

    private static string EscapeBb(string s) => s.Replace("[", "[lb]");

    /// <summary>A floating number over a card ("-41!", "+20", "Dodge") that rises and fades.</summary>
    private void Float(BeatFx fx, HitKind? hit, int stack, string? cast)
    {
        // The spell effect: one look per kind of damage (see SpellFx), flying from the attacker when it's a thrown spell.
        if (fx.Kind is FxKind.Damage or FxKind.Heal && stack == 0)
        {
            var heroAt = _hero.IconCenter;
            var foeAt = _foeArt.Center;
            SpellFx.Play(this, hit, fx.Kind == FxKind.Heal, fx.Crit, fx.OnPlayer ? foeAt : heroAt, fx.OnPlayer ? heroAt : foeAt, cast);
        }
        var card = fx.OnPlayer ? _hero : _foe;
        var color = fx.Kind switch { FxKind.Heal => Look.HpGreen, FxKind.Miss => Look.TextDim.Lightened(0.3f), _ => fx.Crit ? Look.WowYellow : DamageColor(hit) };
        var label = Look.Label(fx.Crit && fx.Kind == FxKind.Damage ? $"CRITICAL! {fx.Text}" : fx.Text, fx.Crit ? 46 : 36, color, title: true);
        label.AddThemeColorOverride("font_outline_color", Colors.Black);
        label.AddThemeConstantOverride("outline_size", 8);
        label.ZIndex = 10;
        AddChild(label);
        label.GlobalPosition = card.GlobalPosition + new Vector2(card.Size.X * 0.42f + stack * 40, card.Size.Y * 0.62f - stack * 46);
        var t = label.CreateTween().SetParallel();
        t.TweenProperty(label, "position:y", label.Position.Y - 50, 0.9f).SetEase(Tween.EaseType.Out);
        t.TweenProperty(label, "modulate:a", 0f, 0.9f).SetDelay(0.35f);
        t.Chain().TweenCallback(Callable.From(label.QueueFree));
        if (fx.Kind == FxKind.Damage) { card.Hit(fx.Crit); if (!fx.OnPlayer) _foeArt.Hit(fx.Crit); }
    }
}

/// <summary>A unit frame: emblem, name, level line, tier badge, HP and resource bars, auras.</summary>
public partial class UnitCard : PanelContainer
{
    private readonly bool _enemyCard;
    private readonly TextureRect _icon = new();
    private readonly Label _name, _line, _tier, _auras;
    private readonly StatBar _hp, _res;
    private Vector2 _home;

    /// <summary>Middle of the portrait (where the QTE ring closes).</summary>
    public Vector2 IconCenter => _icon.GlobalPosition + _icon.Size / 2;

    public UnitCard(bool enemyCard)
    {
        _enemyCard = enemyCard;
        CustomMinimumSize = new Vector2(620, 0);
        var row = Look.Row(16);
        AddChild(row);
        _icon.ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize;
        _icon.StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered;
        _icon.CustomMinimumSize = new Vector2(110, 110);
        row.AddChild(_icon);
        var col = Look.Column(6);
        col.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        row.AddChild(col);
        var top = Look.Row(10);
        _name = Look.Label("", 30, Look.GoldLight, title: true);
        _name.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        _name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _name.CustomMinimumSize = new Vector2(100, 0);
        _tier = Look.Label("", 20, Look.WowYellow, title: true);
        top.AddChild(_name); top.AddChild(_tier);
        col.AddChild(top);
        _line = Look.Label("", 19, Look.TextDim);
        _line.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        _line.CustomMinimumSize = new Vector2(100, 0);
        col.AddChild(_line);
        _hp = new StatBar(Look.HpGreen, 32, colorByHealth: true);
        _res = new StatBar(Look.ManaBlue, 22);
        col.AddChild(_hp); col.AddChild(_res);
        _auras = Look.Label("", 17, Look.Text, wrap: true);
        col.AddChild(_auras);
    }

    public void Show(string name, string line, string icon, Color color, string tier, Color tierColor)
    {
        _name.Text = name;
        _name.TooltipText = name;
        _name.MouseFilter = MouseFilterEnum.Pass;
        _line.Text = line;
        _icon.Texture = GD.Load<Texture2D>($"res://assets/Icons/{icon}.png");
        _icon.Modulate = color.A > 0 ? color : Look.Text;
        _tier.Text = tier;
        if (tierColor.A > 0) _tier.AddThemeColorOverride("font_color", tierColor);
        var border = tierColor.A > 0 ? tierColor : color.A > 0 ? color.Darkened(0.2f) : Look.Border;
        var style = Look.Box(Look.Panel, border, tier.Length > 0 ? 4 : 3, 10, 16);
        style.ShadowColor = new Color(0, 0, 0, 0.6f);
        style.ShadowSize = 10;
        AddThemeStyleboxOverride("panel", style);
    }

    public void SetBars(int hp, int maxHp, int res, int maxRes, string resName, Color resColor, bool animate)
    {
        _res.SetColor(resColor);
        if (animate) { _hp.AnimateTo(hp, maxHp); _res.AnimateTo(res, maxRes, name: resName); }
        else { _hp.Set(hp, maxHp, "HP"); _res.Set(res, maxRes, resName); }
    }

    public void SetAuras(IEnumerable<ActiveEffect> effects)
    {
        var shown = AuraInfo.Order(effects.Where(e => !CombatInfo.IsHidden(e))).ToList();
        _auras.Text = shown.Count == 0 ? "" : string.Join("   ", shown.Select(e =>
            $"{(e.IsBuff ? "▲" : "▼")} {e.Name}{(e.StackCount > 1 ? $" x{e.StackCount}" : "")} ({e.TurnsLeft})"));
        _auras.TooltipText = Look.WrapTip(string.Join("\n", shown.Select(CombatInfo.ExplainEffect)));
        _auras.MouseFilter = MouseFilterEnum.Pass;
    }

    /// <summary>A quick flash and shake when hit (bigger on a crit).</summary>
    public void Hit(bool crit)
    {
        if (_home == Vector2.Zero) _home = Position;
        var t = CreateTween();
        float amp = crit ? 14 : 6;
        Modulate = new Color(1.6f, 0.7f, 0.7f);
        t.TweenProperty(this, "modulate", Colors.White, 0.3f);
        var s = CreateTween();
        for (int i = 0; i < (crit ? 6 : 3); i++)
            s.TweenProperty(this, "position:x", _home.X + (i % 2 == 0 ? amp : -amp), 0.035f);
        s.TweenProperty(this, "position:x", _home.X, 0.04f);
    }
}
