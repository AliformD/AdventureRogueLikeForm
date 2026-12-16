using System.Collections.Generic;
using AdventureRogueLikeForm.Logic;
using AdventureRogueLikeGodot.Ui;
using Godot;

namespace AdventureRogueLikeGodot.Combat.Qte;

/// <summary>
/// Rhythm: notes slide along a lane toward a hit line. Press Space (or click) as each one crosses it.
/// Each note scores like a ring press; the total decides Perfect / Good / Miss.
/// </summary>
public sealed class RhythmGame : QteGame
{
    public override bool NeedsRoom => true;
    private const float LaneWidth = 460, Speed = 330;   // pixels per second
    private const double LeadIn = 1.0;                // seconds before the first note reaches the line
    private readonly List<double> _notes = new();      // when each note crosses the line
    private readonly List<double> _points = new();     // -1 = not judged yet
    private double _flash;
    private string _last = "";

    public override float PromptOffsetY => 76;

    public override string Start()
    {
        double at = LeadIn;
        for (int i = 0; i < QteTiming.RhythmNotes(Mode); i++)
        {
            _notes.Add(at);
            _points.Add(-1);
            at += 0.38 + Rng.NextDouble() * 0.3;
        }
        return QteCatalog.Info(QtePrompt.Rhythm).HowTo;
    }

    public override bool Input(InputEvent e)
    {
        if (!PressDown(e)) return PressUp(e);
        // The nearest note not judged yet.
        int best = -1;
        for (int i = 0; i < _notes.Count; i++)
            if (_points[i] < 0 && (best < 0 || System.Math.Abs(_notes[i] - T) < System.Math.Abs(_notes[best] - T))) best = i;
        if (best < 0) return true;
        double off = T - _notes[best];
        var (_, good) = QteTiming.Windows(Mode, false);
        if (System.Math.Abs(off) > good * 2) { _last = "Miss"; _flash = 0.3; return true; }   // a stray press, no note near
        _points[best] = QteTiming.NotePoints(off, Mode);
        _last = _points[best] >= 1 ? "Perfect" : _points[best] > 0 ? "Good" : "Miss";
        _flash = 0.3;
        Sound(_points[best] > 0 ? SoundRole.ButtonHover : SoundRole.SpellButtonUnavailable);
        CheckDone();
        return true;
    }

    public override void Tick(double delta)
    {
        _flash -= delta;
        var (_, good) = QteTiming.Windows(Mode, false);
        for (int i = 0; i < _notes.Count; i++)
            if (_points[i] < 0 && T > _notes[i] + good) { _points[i] = 0; _last = "Miss"; _flash = 0.3; }
        CheckDone();
    }

    private void CheckDone()
    {
        if (_points.Exists(p => p < 0)) return;
        double score = 0;
        foreach (var p in _points) score += p;
        Finish(QteTiming.JudgeScore(score / _points.Count, Mode), "Off the beat");
    }

    public override void Draw()
    {
        var c = FitOnScreen(Center, new Vector2(LaneWidth / 2 + 10, 0));
        float lineX = c.X - LaneWidth / 2 + 70;
        var lane = new Rect2(c.X - LaneWidth / 2, Center.Y - 30, LaneWidth, 60);
        Panel(lane.Grow(6));
        Host.DrawLine(new Vector2(lineX, lane.Position.Y - 8), new Vector2(lineX, lane.End.Y + 8), Look.WowYellow, 5);
        Ring(new Vector2(lineX, lane.GetCenter().Y), 24, Look.WowYellow, 3);
        for (int i = 0; i < _notes.Count; i++)
        {
            if (_points[i] >= 0) continue;
            float x = lineX + (float)((_notes[i] - T) * Speed);
            if (x > lane.End.X - 10 || x < lane.Position.X) continue;
            Host.DrawCircle(new Vector2(x, lane.GetCenter().Y), 18, Tint);
            Ring(new Vector2(x, lane.GetCenter().Y), 18, Colors.White, 3);
        }
        if (_flash > 0) Text(new Vector2(lineX, lane.Position.Y - 26), _last, 22, _last == "Miss" ? Look.TextDim : Look.WowYellow);
    }
}
