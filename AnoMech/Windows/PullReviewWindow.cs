using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Review;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Windowing;

namespace AnoMech.Windows;

// What happened in one of the last few pulls: who made which mistake, and a map of it to scrub through.
internal sealed class PullReviewWindow : Window
{
    private const float ContentWidth = 900f;
    private const float MapSize = 470f;
    private const float LeadIn = 8f;
    private const float PictureSize = 190f, BetweenPictures = 8f;

    private static readonly Vector4 Mistaken = new(1f, 0.65f, 0.25f, 1f);
    private static readonly Vector4 Died = new(1f, 0.38f, 0.35f, 1f);
    private static readonly Vector4 Fine = new(0.35f, 0.85f, 0.45f, 1f);
    private static readonly Vector4 Better = new(0.49f, 1f, 0.69f, 1f);
    private static readonly Vector4 Picked = new(0.30f, 0.55f, 0.85f, 1f);

    private readonly PullHistory history;
    private readonly MainWindow main;

    private ReviewedPull? pull;
    private int mistake;
    private float time;
    private bool playing;
    private bool ownNorthUp = true;

    public PullReviewWindow(PullHistory history, MainWindow main)
        : base("What happened###AnoMechPullReview", ImGuiWindowFlags.AlwaysAutoResize)
    {
        this.history = history;
        this.main = main;
    }

    private float wrapAt;

    public void Show(ReviewedPull shown)
    {
        pull = shown;
        WindowName = $"What happened: {shown.View.Review.Scenario}, {shown.View.Review.Strat}###AnoMechPullReview";
        IsOpen = true;
        playing = false;
        PickMistake(0);
    }

    public override bool DrawConditions() => pull is not null;

    // The pull goes on being reviewed while it plays: the same place in the newest one.
    private void KeepUp()
    {
        if (pull is null || history.NewestOf(pull.View.Review.Id) is not { } newest) return;
        pull = newest;
        mistake = Math.Clamp(mistake, 0, Math.Max(0, newest.View.Review.Mistakes.Count - 1));
    }

    public override void Draw()
    {
        KeepUp();
        if (pull is not { View: var view }) return;
        OnScreen.Keep();
        var ui = ImGuiHelpers.GlobalScale;
        Play(view.Review);
        ImGui.Dummy(new Vector2(ContentWidth * ui, 0f));
        ImGui.PushTextWrapPos(wrapAt = ImGui.GetCursorPosX() + ContentWidth * ui);
        DrawVerdict(view);
        DrawFacts(view);
        DrawSteps(view);
        ImGui.Spacing();
        ImGui.BeginGroup();
        new ReviewMap(view, time, ownNorthUp).Draw(MapSize * ui);
        DrawTimeline(view, MapSize * ui);
        ImGui.EndGroup();
        ImGui.SameLine(0f, 16f * ui);
        ImGui.BeginGroup();
        ImGui.PopTextWrapPos();
        ImGui.PushTextWrapPos(wrapAt = ImGui.GetCursorPosX() + (ContentWidth - MapSize - 16f) * ui);
        DrawStep(view);
        DrawInstead(view);
        ImGui.PopTextWrapPos();
        ImGui.EndGroup();
        ImGui.Separator();
        DrawFooter(view);
    }

    private void Play(PullReview review)
    {
        if (!playing) return;
        time += ImGui.GetIO().DeltaTime;
        if (time < review.Length) return;
        time = review.Length;
        playing = false;
    }

    private void PickMistake(int index)
    {
        mistake = index;
        if (pull is { View.Review: var review }) time = review.Mistakes.Count > index ? review.Mistakes[index].Time : Start(review);
    }

    // A mistake's own step while the map stands on it: it can be made well before that step's time.
    private int CurrentStep(PullReview review)
        => mistake < review.Mistakes.Count && MathF.Abs(review.Mistakes[mistake].Time - time) < 0.01f ? review.Mistakes[mistake].Step : review.StepAt(time);

    private static float Start(PullReview review) => review.Steps.Count == 0 ? 0f : MathF.Max(0f, review.Steps[0].Time - LeadIn);

    private void DrawVerdict(ReviewView view)
    {
        var mistakes = view.Review.Mistakes;
        if (mistakes.Count == 0) return;
        var shown = mistakes[mistake];
        ImGui.SetWindowFontScale(1.25f);
        Wrapped(view, view.Say(shown.What));
        ImGui.SetWindowFontScale(1f);
        if (shown.How.Length > 0) Wrapped(view, view.Say(shown.How));
        if (view.WhoDied(shown) is { } died) Dim(view, died);
        for (var i = 0; i < mistakes.Count; i++)
        {
            if (i == mistake) continue;
            var text = $"{(i > mistake ? "Then" : "Before that")}, at {mistakes[i].Time:0.0}s: {view.Say(mistakes[i].What)}";
            var width = ContentWidth * ImGuiHelpers.GlobalScale;
            var at = ImGui.GetCursorScreenPos();
            var clicked = ImGui.Selectable($"##mistake{i}", false, ImGuiSelectableFlags.None, new Vector2(width, NamedText.Size(view, text, width).Y));
            NamedText.DrawAt(view, text, at, width, ImGui.GetColorU32(ImGuiCol.Text));
            if (clicked) PickMistake(i);
        }
    }

    private static void DrawFacts(ReviewView view)
    {
        if (view.Facts.Count == 0) return;
        var ui = ImGuiHelpers.GlobalScale;
        ImGui.Spacing();
        ImGui.Separator();
        var right = ImGui.GetCursorPosX() + ContentWidth * ui;
        var gap = 24f * ui;
        for (var i = 0; i < view.Facts.Count; i++)
        {
            var (label, text) = (view.Facts[i].Label, view.Say(view.Facts[i].Text));
            var width = ImGui.CalcTextSize($"{label} {text}").X + 4f * ui;
            if (i > 0)
            {
                ImGui.SameLine(0f, gap);
                if (ImGui.GetCursorPosX() + width > right) ImGui.NewLine();
            }
            Dim(view, label, float.MaxValue);
            ImGui.SameLine(0f, 5f * ui);
            NamedText.Draw(view, text, right - ImGui.GetCursorPosX());
        }
        ImGui.Separator();
        ImGui.Spacing();
    }

    private void DrawSteps(ReviewView view)
    {
        var ui = ImGuiHelpers.GlobalScale;
        var steps = view.Review.Steps;
        var right = ImGui.GetCursorPosX() + ContentWidth * ui;
        var current = CurrentStep(view.Review);
        for (var i = 0; i < steps.Count; i++)
        {
            var label = steps[i].Name;
            var at = $"{steps[i].Time:0}s";
            var icon = 16f * ui;
            var size = new Vector2(icon + ImGui.CalcTextSize(label).X + ImGui.CalcTextSize(at).X + 22f * ui, ImGui.GetFrameHeight());
            if (i > 0)
            {
                ImGui.SameLine(0f, 6f * ui);
                if (ImGui.GetCursorPosX() + size.X > right) ImGui.NewLine();
            }
            var corner = ImGui.GetCursorScreenPos();
            var mark = view.MarkOf(i);
            if (ImGui.InvisibleButton($"step{i}", size))
            {
                playing = false;
                time = MathF.Min(steps[i].Time, view.Review.Length);
                if (view.Review.Mistakes.ToList().FindIndex(m => m.Step == i) is >= 0 and var made) PickMistake(made);
            }
            var draw = ImGui.GetWindowDrawList();
            if (i == current) draw.AddRectFilled(corner, corner + size, Color(Picked), 3f * ui);
            else if (ImGui.IsItemHovered()) draw.AddRectFilled(corner, corner + size, Color(Picked with { W = 0.35f }), 3f * ui);
            draw.AddRect(corner, corner + size, mark == StepMark.Mistake ? Color(Mistaken) : mark == StepMark.Deaths ? Color(Died with { W = 0.6f }) : ImGui.GetColorU32(ImGuiCol.Border), 3f * ui);
            var textAt = corner + new Vector2(6f * ui, (size.Y - ImGui.GetTextLineHeight()) / 2f);
            DrawMark(draw, textAt + new Vector2(5f * ui, ImGui.GetTextLineHeight() / 2f), mark, 4.5f * ui);
            NamedText.DrawAt(view, label, textAt + new Vector2(icon, 0f), float.MaxValue, ImGui.GetColorU32(mark == StepMark.NotReached ? ImGuiCol.TextDisabled : ImGuiCol.Text));
            draw.AddText(textAt + new Vector2(icon + ImGui.CalcTextSize(label).X + 6f * ui, 0f), i == current ? 0xC0FFFFFF : ImGui.GetColorU32(ImGuiCol.TextDisabled), at);
        }
    }

    private static void DrawMark(ImDrawListPtr draw, Vector2 at, StepMark mark, float r)
    {
        var thick = 2f * ImGuiHelpers.GlobalScale;
        switch (mark)
        {
            case StepMark.Fine:
                draw.PathLineTo(at + new Vector2(-r, 0f));
                draw.PathLineTo(at + new Vector2(-r * 0.25f, r * 0.8f));
                draw.PathLineTo(at + new Vector2(r, -r * 0.8f));
                draw.PathStroke(Color(Fine), ImDrawFlags.None, thick);
                break;
            case StepMark.NotReached:
                draw.AddLine(at - new Vector2(r * 0.8f, 0f), at + new Vector2(r * 0.8f, 0f), ImGui.GetColorU32(ImGuiCol.TextDisabled), thick);
                break;
            default:
                var color = Color(mark == StepMark.Mistake ? Mistaken : Died);
                draw.AddLine(at - new Vector2(r * 0.8f), at + new Vector2(r * 0.8f), color, thick);
                draw.AddLine(at + new Vector2(-r, r) * 0.8f, at + new Vector2(r, -r) * 0.8f, color, thick);
                break;
        }
    }

    private void DrawTimeline(ReviewView view, float width)
    {
        var ui = ImGuiHelpers.GlobalScale;
        var review = view.Review;
        var start = Start(review);
        var end = MathF.Max(review.Length, start + 1f);
        if (ImGui.Button(playing ? "Pause###play" : "Play###play", new Vector2(58f * ui, 0f)))
        {
            if (!playing && time >= review.Length - 0.1f) time = start;
            playing = !playing;
        }
        ImGui.SameLine();
        var now = $"{time:0.0}s";
        var nowWidth = ImGui.CalcTextSize("00.0s").X;
        var switchWidth = review.NorthName is null ? 0f : ImGui.CalcTextSize("True north up").X + ImGui.GetStyle().FramePadding.X * 2f + ImGui.GetStyle().ItemSpacing.X;
        var bar = width - 58f * ui - nowWidth - switchWidth - ImGui.GetStyle().ItemSpacing.X * 2f;
        var corner = ImGui.GetCursorScreenPos();
        var size = new Vector2(bar, ImGui.GetFrameHeight());
        ImGui.InvisibleButton("timeline", size);
        if (ImGui.IsItemActive())
        {
            playing = false;
            time = Math.Clamp(start + (ImGui.GetIO().MousePos.X - corner.X) / bar * (end - start), start, end);
        }
        var draw = ImGui.GetWindowDrawList();
        float X(float t) => corner.X + Math.Clamp((t - start) / (end - start), 0f, 1f) * bar;
        var y = corner.Y + size.Y / 2f;
        draw.AddRectFilled(new Vector2(corner.X, y - 2f * ui), new Vector2(corner.X + bar, y + 2f * ui), 0xFF453F3F, 2f * ui);
        draw.AddRectFilled(new Vector2(corner.X, y - 2f * ui), new Vector2(X(time), y + 2f * ui), Color(Picked), 2f * ui);
        foreach (var step in review.Steps.Where(s => s.Time <= end)) draw.AddLine(new Vector2(X(step.Time), y - 5f * ui), new Vector2(X(step.Time), y + 5f * ui), 0xFF8D8D93, ui);
        foreach (var death in review.Deaths) Triangle(X(death.Time), Died);
        foreach (var made in review.Mistakes) Triangle(X(made.Time), Mistaken);
        draw.AddCircleFilled(new Vector2(X(time), y), 6f * ui, 0xFFFFFFFF, 20);
        ImGui.SameLine();
        ImGui.AlignTextToFramePadding();
        ImGui.TextUnformatted(now);
        if (review.NorthName is not { } north) return;
        ImGui.SameLine(corner.X - ImGui.GetWindowPos().X + bar + ImGui.GetStyle().ItemSpacing.X + nowWidth + ImGui.GetStyle().ItemSpacing.X);
        if (ImGui.Button($"{(ownNorthUp ? north : "True north")} up###north", new Vector2(switchWidth - ImGui.GetStyle().ItemSpacing.X, 0f))) ownNorthUp = !ownNorthUp;
        if (ImGui.IsItemHovered()) ImGui.SetTooltip(ownNorthUp ? "Turn the map to true north" : $"Turn the map to {char.ToLowerInvariant(north[0])}{north[1..]}, which the text goes by");

        void Triangle(float x, Vector4 color)
            => draw.AddTriangleFilled(new Vector2(x, y - 5f * ui), new Vector2(x - 5f * ui, y - 13f * ui), new Vector2(x + 5f * ui, y - 13f * ui), Color(color));
    }

    private void DrawStep(ReviewView view)
    {
        var review = view.Review;
        if (review.Steps.Count == 0) return;
        var current = CurrentStep(review);
        var step = review.Steps[current];
        Dim(view, $"{step.Name}, {step.Time:0.0}s");
        ImGui.Separator();
        Wrapped(view, view.Say(step.What));
        var mine = review.Mistakes.Any(m => m.Step == current && m.By.Contains(view.Viewer));
        var died = review.Deaths.Any(d => d.Role == view.Viewer && d.Time >= step.Time && review.StepAt(d.Time) == current);
        var result = view.Result(current);
        if (result.Length == 0) return;
        ImGui.PushStyleColor(ImGuiCol.Text, mine || died ? Color(Died) : ImGui.GetColorU32(ImGuiCol.Text));
        Wrapped(view, result);
        ImGui.PopStyleColor();
    }

    private void DrawInstead(ReviewView view)
    {
        if (view.Review.Mistakes.Count == 0) return;
        var ui = ImGuiHelpers.GlobalScale;
        foreach (var (title, instead, why, fix) in view.Instead(view.Review.Mistakes[mistake]))
        {
            ImGui.Dummy(new Vector2(0f, 6f * ui));
            var top = ImGui.GetCursorScreenPos();
            ImGui.Indent(12f * ui);
            ImGui.TextColored(Better, title);
            Wrapped(view, instead);
            if (fix is { Pictures.Count: > 0 }) DrawPictures(view, fix, view.Review.Mistakes[mistake].Time);
            if (why is not null)
            {
                ImGui.Dummy(new Vector2(0f, 2f * ui));
                ImGui.TextColored(Better, "How to work it out next time");
                Wrapped(view, why);
            }
            ImGui.Unindent(12f * ui);
            var bottom = ImGui.GetCursorScreenPos().Y - ImGui.GetStyle().ItemSpacing.Y;
            ImGui.GetWindowDrawList().AddRectFilled(top, new Vector2(top.X + 3f * ui, bottom), Color(Better));
        }
    }

    private void DrawPictures(ReviewView view, Fix fix, float when)
    {
        var gap = BetweenPictures * ImGuiHelpers.GlobalScale;
        var count = fix.Pictures.Count;
        var size = MathF.Floor(MathF.Min((wrapAt - ImGui.GetCursorPosX() - gap * (count - 1)) / count, PictureSize * ImGuiHelpers.GlobalScale));
        ImGui.Dummy(new Vector2(0f, gap / 4f));
        for (var i = 0; i < count; i++)
        {
            if (i > 0) ImGui.SameLine(0f, gap);
            ImGui.BeginGroup();
            new ReviewMap(view, time, ownNorthUp).Draw(fix.Pictures[i], when, fix.Role, size);
            NamedText.Draw(view, view.Say(fix.Pictures[i].Title, fix.Role), size);
            Dim(view, view.Say(fix.Pictures[i].Caption, fix.Role), size);
            ImGui.EndGroup();
        }
    }

    private void DrawFooter(ReviewView view)
    {
        var ui = ImGuiHelpers.GlobalScale;
        if (pull is { Run: not null } played) StartButton("Retry this same pull", "Everything rolls the same again, and you keep your seat.", played.SameAgain, solo: false);
        StartButton("Restart", "A new pull with the main window's picks.", main.Selection, main.SoloSelected);
        var pulls = history.Pulls;
        var width = 300f * ui;
        ImGui.SetCursorPosX(ImGui.GetCursorStartPos().X + ContentWidth * ui - width);
        ImGui.SetNextItemWidth(width);
        var labels = pulls.Select(p => $"{p.View.Review.Scenario}, {p.View.Outcome}, {p.EndedAt:HH:mm}").ToArray();
        var picked = pulls.ToList().IndexOf(pull!);
        if (ImGui.Combo("##last-pulls", ref picked, labels, labels.Length)) Show(pulls[picked]);
        if (ImGui.IsItemHovered()) ImGui.SetTooltip($"The last {PullHistory.Kept} pulls with a mistake in them");
    }

    private void StartButton(string label, string tooltip, ScenarioSelection? selection, bool solo)
    {
        var refusal = main.StartRefusal(selection, solo);
        ImGui.BeginDisabled(refusal is not null);
        if (ImGui.Button(label))
        {
            DiagnosticLog.Info($"[Player] \"What happened\": {label}.");
            main.Start(selection, solo);
        }
        ImGui.EndDisabled();
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) ImGui.SetTooltip(refusal ?? Plugin.Multiplayer.StartCheckFailureReason ?? tooltip);
        ImGui.SameLine();
    }

    private void Wrapped(ReviewView view, string text) => NamedText.Draw(view, text, wrapAt - ImGui.GetCursorPosX());

    private void Dim(ReviewView view, string text) => Dim(view, text, wrapAt - ImGui.GetCursorPosX());

    private static void Dim(ReviewView view, string text, float width)
    {
        ImGui.PushStyleColor(ImGuiCol.Text, ImGui.GetColorU32(ImGuiCol.TextDisabled));
        NamedText.Draw(view, text, width);
        ImGui.PopStyleColor();
    }

    private static uint Color(Vector4 color) => ImGui.GetColorU32(color);
}
