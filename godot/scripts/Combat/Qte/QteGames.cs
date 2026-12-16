using AdventureRogueLikeForm.Logic;

namespace AdventureRogueLikeGodot.Combat.Qte;

/// <summary>Makes the right mini-game for each kind of prompt. A new kind needs one line here.</summary>
public static class QteGames
{
    public static QteGame Create(QtePrompt prompt) => prompt switch
    {
        QtePrompt.Ring => new RingGame(),
        QtePrompt.Hold => new HoldGame(),
        QtePrompt.Combo => new ComboGame(),
        QtePrompt.Dodge => new DodgeGame(),
        QtePrompt.QuickKey => new QuickKeyGame(),
        QtePrompt.Mash => new MashGame(),
        QtePrompt.Sweep => new SweepGame(),
        QtePrompt.Dial => new DialGame(),
        QtePrompt.Simon => new SimonGame(),
        QtePrompt.Rhythm => new RhythmGame(),
        QtePrompt.Balance => new BalanceGame(),
        QtePrompt.TypeWord => new TypeWordGame(),
        QtePrompt.WeakSpot => new WeakSpotGame(),
        QtePrompt.Whack => new WhackGame(),
        QtePrompt.Drag => new DragGame(),
        QtePrompt.Rune => new RuneGame(),
        QtePrompt.Slash => new SlashGame(),
        QtePrompt.Crank => new CrankGame(),
        _ => new RingGame(),
    };
}
