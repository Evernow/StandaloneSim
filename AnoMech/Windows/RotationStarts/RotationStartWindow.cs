using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.RotationStarts;
using AnoMech.Core.Scenarios;
using AnoMech.Core.UserActions;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Windowing;

namespace AnoMech.Windows.RotationStarts;

// Picks where the player's rotation stands when the mechanic starts: the usual starts on top, the job's
// picture below. Changing any picture makes it the player's own start. Picks count from the next run.
internal sealed class RotationStartWindow : Window
{
    private const float Wide = 900f, CardHeight = 104f, Tile = 44f;
    private static readonly Vector4 Gold = new(0.96f, 0.79f, 0.42f, 1f);

    private const int NameLength = 32, MostCards = 5;
    private const double SaveAfterSeconds = 1, NoteSeconds = 5;

    private IScenario? scenario;
    private string point = "";
    private int level;
    private JobSheet sheet = null!;
    private JobPicture picture = null!;
    private int players;
    private IReadOnlyList<CommonStart> common = [];
    private RotationStart freshPull = new();
    private bool atPull, allThereAre;
    private RotationPick pick = new();
    private RotationStart custom = new();
    private Func<IReadOnlyCollection<JobId>?> bots = () => [];

    private double? unsavedSince;
    private string newName = "";
    private (string Text, double At)? note;

    public RotationStartWindow() : base("Rotation start###AnoMechRotationStart")
        => Flags = ImGuiWindowFlags.NoResize | ImGuiWindowFlags.AlwaysAutoResize | ImGuiWindowFlags.NoCollapse;

    // What the window is about. partyBots: the bots' jobs, or null where the host decides on them.
    public void Follow(IScenario followed, JobId job, Func<IReadOnlyCollection<JobId>?> partyBots)
    {
        bots = partyBots;
        var synced = CommonStarts.LevelOf(followed);
        if (CommonStarts.Of(followed, job) is not { } usual || JobSheets.Of(job, synced) is not { } jobSheet || JobPictures.Of(job, synced) is not { } jobPicture)
        {
            IsOpen = false;
            scenario = null;
            return;
        }
        var at = CommonStarts.PointOf(followed);
        if (ReferenceEquals(scenario, followed) && point == at && sheet.Job == job) return;
        Save();
        (scenario, point, level, sheet, picture) = (followed, at, synced, jobSheet, jobPicture);
        (players, common) = (usual.Players, usual.Starts);
        (atPull, allThereAre) = (usual.AtPull is not null, usual.AllThereAre);
        freshPull = new RotationStart { PartyTimes = usual.AtPull is { } opener ? new(opener) : [] };
        pick = RotationPicks.Of(followed, job);
        custom = StartCode.Read(pick.Own, job, level) ?? (common.Count > 0 ? common[0].Start : freshPull).Copy();
        note = null;
    }

    // The picked start in a word or two.
    public static string InWords(IScenario scenario, JobId job)
    {
        var pick = RotationPicks.Of(scenario, job);
        if (RotationPicks.StartOf(scenario, job) is not { } start) return "Fresh pull";
        return pick is { Card: RotationCard.Own, Name.Length: > 0 } ? pick.Name : JobSheets.Of(job, CommonStarts.LevelOf(scenario))!.Describe(start);
    }

    public override bool DrawConditions() => scenario != null;

    public override void OnClose() => Save();

    private void Save()
    {
        if (unsavedSince is null) return;
        unsavedSince = null;
        Plugin.Config.Save();
    }

    // Kept at once, written a moment after the last change: a drag changes it every frame.
    private void Keep()
    {
        RotationPicks.Set(scenario!, sheet.Job, pick);
        unsavedSince = ImGui.GetTime();
    }

    private void Tell(string text) => note = (text, ImGui.GetTime());

    // The usual starts, then Fresh pull, then the player's own.
    private int Fresh => common.Count;
    private int Own => common.Count + 1;

    private int Picked
    {
        get => pick.Card switch { RotationCard.Fresh => Fresh, RotationCard.Own => Own, _ => pick.Usual >= 0 && pick.Usual < common.Count ? pick.Usual : 0 };
        set
        {
            // Their own starts out as a copy of the card it was picked from.
            if (value == Own && pick.Own.Length == 0) MakeOwn(Shown.Copy());
            pick.Card = value == Own ? RotationCard.Own : value == Fresh ? RotationCard.Fresh : RotationCard.Usual;
            if (value < common.Count) pick.Usual = value;
            Keep();
        }
    }

    private void MakeOwn(RotationStart start, string name = "")
    {
        custom = start;
        (pick.Own, pick.Name, pick.Card) = (StartCode.Write(start, sheet.Job), name, RotationCard.Own);
        Keep();
    }

    private static float Ui => ImGuiHelpers.GlobalScale;
    private static uint Color(Vector4 color, float alpha = 1f) => ImGui.GetColorU32(color with { W = color.W * alpha });

    private RotationStart Shown => Picked is var card && card < common.Count ? common[card].Start : card == Own ? custom : freshPull;

    public override void Draw()
    {
        DrawTitle();
        DrawCards();
        ImGuiHelpers.ScaledDummy(4f);
        var start = Shown.Copy();
        var changed = DrawGaugeAndBuffs(start);
        changed |= DrawRecasts(start);
        if (sheet.Combos.Length > 0) changed |= DrawCombo(start);
        if (changed) MakeOwn(start);
        DrawFooter();
        if (unsavedSince is { } since && ImGui.GetTime() - since > SaveAfterSeconds) Save();
    }

    private void DrawTitle()
    {
        var list = ImGui.GetWindowDrawList();
        var at = ImGui.GetCursorScreenPos();
        var icon = 38f * Ui;
        GameIcons.Draw(list, 62100u + (uint)sheet.Job, at, new Vector2(icon));
        list.AddText(ImGui.GetFont(), ImGui.GetFontSize() * 1.35f, at + new Vector2(icon + 10f * Ui, -1f * Ui), ImGui.GetColorU32(ImGuiCol.Text), sheet.Name);
        list.AddText(at + new Vector2(icon + 10f * Ui, 22f * Ui), ImGui.GetColorU32(ImGuiCol.TextDisabled), $"Where your rotation is when {Mechanic} starts");
        var from = $"From {players} recent clears{(allThereAre ? ", all there are" : "")}";
        if (common.Count > 0) list.AddText(at + new Vector2(Wide * Ui - ImGui.CalcTextSize(from).X, 22f * Ui), ImGui.GetColorU32(ImGuiCol.TextDisabled), from);
        ImGui.Dummy(new Vector2(Wide * Ui, icon + 6f * Ui));
    }

    private string Mechanic => point[(point.IndexOf(": ", StringComparison.Ordinal) is var colon and >= 0 ? colon + 2 : 0)..];

    private void DrawCards()
    {
        var gap = 8f * Ui;
        var across = common.Count > 0 ? Own + 1 : MostCards;
        var width = (Wide * Ui - gap * (across - 1)) / across;
        var corner = ImGui.GetCursorScreenPos();
        for (var i = 0; i <= Own; i++)
        {
            var min = corner + new Vector2(i * (width + gap), 0f);
            ImGui.SetCursorScreenPos(min);
            if (ImGui.InvisibleButton($"card{i}", new Vector2(width, CardHeight * Ui))) Picked = i;
            DrawCard(i, min, width, ImGui.IsItemHovered());
        }
        ImGui.SetCursorScreenPos(corner);
        ImGui.Dummy(new Vector2(Wide * Ui, CardHeight * Ui));
    }

    private void DrawCard(int card, Vector2 min, float width, bool hovered)
    {
        var list = ImGui.GetWindowDrawList();
        var max = min + new Vector2(width, CardHeight * Ui);
        var lit = card == Picked;
        list.AddRectFilled(min, max, ImGui.GetColorU32(lit ? new Vector4(0.30f, 0.25f, 0.14f, 1f) : hovered ? new Vector4(0.24f, 0.24f, 0.27f, 1f) : new Vector4(0.17f, 0.17f, 0.19f, 1f)), 6f * Ui);
        list.AddRect(min, max, lit ? Color(Gold) : Color(new Vector4(1f, 1f, 1f, 0.12f)), 6f * Ui, ImDrawFlags.None, (lit ? 2f : 1f) * Ui);
        var at = min + new Vector2(10f, 8f) * Ui;
        void Title(string text) => list.AddText(ImGui.GetFont(), ImGui.GetFontSize() * 1.1f, at, lit ? Color(Gold) : ImGui.GetColorU32(ImGuiCol.Text), text);
        void Small(string text, float y) => list.AddText(ImGui.GetFont(), ImGui.GetFontSize() * 0.88f, at + new Vector2(0f, y * Ui), ImGui.GetColorU32(ImGuiCol.TextDisabled), text);
        if (card < common.Count)
        {
            var (share, start) = common[card];
            Title(sheet.Describe(start));
            var full = width - 20f * Ui;
            var told = Apart(card) is { } apart ? $"{share * 100f:0}%: {apart}" : null;
            Small(told != null && ImGui.CalcTextSize(told).X * 0.88f <= full ? told : $"{share * 100f:0}% of {sheet.Name}s", 22f);
            var bar = at + new Vector2(0f, 40f * Ui);
            list.AddRectFilled(bar, bar + new Vector2(full, 4f * Ui), Color(new Vector4(1f, 1f, 1f, 0.12f)), 2f * Ui);
            list.AddRectFilled(bar, bar + new Vector2(full * share, 4f * Ui), Color(Gold), 2f * Ui);
            for (var i = 0; i < Math.Min(sheet.Attacks.Length, 4); i++) DrawRecastTile(sheet.Attacks[i], start, at + new Vector2(i * 39f, 52f) * Ui, 34f * Ui);
        }
        else if (card == Fresh)
        {
            Title("Fresh pull");
            Small("Everything ready,", 24f);
            Small("empty gauge, no buffs", 39f);
        }
        else
        {
            Title(pick.Name.Length > 0 ? Fitting(pick.Name, width - 20f * Ui, 1.1f) : "Your own");
            if (pick.Own.Length > 0)
            {
                Small(sheet.Describe(custom), 22f);
                for (var i = 0; i < Math.Min(sheet.Attacks.Length, 4); i++) DrawRecastTile(sheet.Attacks[i], custom, at + new Vector2(i * 39f, 52f) * Ui, 34f * Ui);
                return;
            }
            Small("Click any picture below", 24f);
            Small("to change it", 39f);
        }
    }

    private static string Fitting(string text, float width, float scale)
    {
        if (ImGui.CalcTextSize(text).X * scale <= width) return text;
        while (text.Length > 1 && ImGui.CalcTextSize(text + "...").X * scale > width) text = text[..^1];
        return text + "...";
    }

    // What tells a card from others whose burst is as far along: the cooldown that differs most.
    private string? Apart(int card)
    {
        var start = common[card].Start;
        var burst = sheet.Attacks[0].Action;
        var twins = common.Where((c, i) => i != card && MathF.Abs(c.Start.Recast(burst) - start.Recast(burst)) < 6f).ToList();
        if (twins.Count == 0) return null;
        float Gap(ShownRecast recast) => twins.Min(t => MathF.Abs(t.Start.Recast(recast.Action) - start.Recast(recast.Action)));
        if (sheet.Attacks.Skip(1).DefaultIfEmpty().MaxBy(Gap) is not { Action: > 0 } apart || Gap(apart) < 2f) return null;
        var left = start.Recast(apart.Action) - apart.Seconds * (apart.Charges - 1);
        var name = Natives.Data.Action(apart.Action)?.Name ?? "";
        if (name.StartsWith("the ")) name = name[4..];
        return left <= 0.5f ? $"{name} up" : $"{name} in {JobSheet.Clock(left)}";
    }

    private bool DrawMana(RotationStart start, Vector2 right)
    {
        var size = new Vector2(150f, 9f) * Ui;
        var min = right - new Vector2(size.X, 0f);
        ImGui.SetCursorScreenPos(min - new Vector2(0f, 4f * Ui));
        ImGui.InvisibleButton("mana", size + new Vector2(0f, 8f * Ui));
        var before = start.Mp;
        if (ImGui.IsItemActive()) start.Mp = Math.Clamp((int)MathF.Round((ImGui.GetMousePos().X - min.X) / size.X * 100f) * 100, 0, 10000);
        if (ImGui.IsItemHovered()) ImGui.SetTooltip($"MP: {start.Mp}\nDrag to change it");
        var list = ImGui.GetWindowDrawList();
        list.AddRectFilled(min, min + size, Color(new Vector4(1f, 1f, 1f, 0.12f)), 4f * Ui);
        list.AddRectFilled(min, min + new Vector2(size.X * start.Mp / 10000f, size.Y), ImGui.GetColorU32(new Vector4(0.86f, 0.42f, 0.66f, 1f)), 4f * Ui);
        var text = $"MP {start.Mp}";
        list.AddText(ImGui.GetFont(), ImGui.GetFontSize() * 0.85f, min - new Vector2(ImGui.CalcTextSize(text).X * 0.85f + 8f * Ui, 3f * Ui), ImGui.GetColorU32(ImGuiCol.Text), text);
        return start.Mp != before;
    }

    private bool DrawGaugeAndBuffs(RotationStart start)
    {
        var corner = ImGui.GetCursorScreenPos();
        var unit = 1.12f * Ui;
        var gauge = new Vector2(picture.Canvas.X * unit + 20f * Ui, picture.Canvas.Y * unit + 40f * Ui);
        Panel(corner, gauge, "GAUGE");
        var easel = new Easel(ImGui.GetWindowDrawList(), corner + new Vector2(10f, 26f) * Ui, unit, start.Gauge);
        var changed = false;
        if (sheet.UsesMana) changed |= DrawMana(start, corner + new Vector2(gauge.X - 12f * Ui, 9f * Ui));
        ImGui.PushID("gauge");
        foreach (var piece in picture.Pieces) changed |= piece.Draw(easel);
        ImGui.PopID();

        var right = corner + new Vector2(gauge.X + 8f * Ui, 0f);
        var room = Wide * Ui - gauge.X - 8f * Ui;
        var top = sheet.OnBoss.Length > 0 ? room - 84f * Ui : room;
        var rowHeight = 134f * Ui;
        Panel(right, new Vector2(top, rowHeight), "ON YOU");
        changed |= DrawStatuses("own", sheet.Buffs, start.Own, right + new Vector2(12f, 28f) * Ui, top - 20f * Ui);
        if (sheet.OnBoss.Length > 0)
        {
            var boss = right + new Vector2(top + 8f * Ui, 0f);
            Panel(boss, new Vector2(76f * Ui, rowHeight), "ON BOSS");
            changed |= DrawStatuses("boss", sheet.OnBoss, start.OnBoss, boss + new Vector2(20f, 28f) * Ui, 60f * Ui);
        }
        var party = right + new Vector2(0f, rowHeight + 8f * Ui);
        Panel(party, new Vector2(room, gauge.Y - rowHeight - 8f * Ui), "FROM YOUR PARTY");
        changed |= DrawParty(start, party + new Vector2(12f, 30f) * Ui);

        ImGui.SetCursorScreenPos(corner);
        ImGui.Dummy(new Vector2(Wide * Ui, gauge.Y + 4f * Ui));
        return changed;
    }

    private const float TitleSize = 0.78f;

    private static void Panel(Vector2 min, Vector2 size, string title)
    {
        var list = ImGui.GetWindowDrawList();
        list.AddRectFilled(min, min + size, ImGui.GetColorU32(new Vector4(0f, 0f, 0f, 0.28f)), 6f * Ui);
        list.AddText(ImGui.GetFont(), ImGui.GetFontSize() * TitleSize, min + new Vector2(10f, 6f) * Ui, ImGui.GetColorU32(ImGuiCol.TextDisabled), title);
    }

    private bool DrawStatuses(string id, ShownStatus[] shown, List<HeldStatus> held, Vector2 at, float room)
    {
        // Closer together, then lower, when they don't fit.
        var step = 41f * Ui;
        if (shown.Length > 2 * (int)(room / step)) step = 34f * Ui;
        var columns = Math.Max(1, (int)(room / step));
        var row = shown.Length > 2 * columns ? 35f : 52f;
        var changed = false;
        for (var i = 0; i < shown.Length; i++)
        {
            var status = shown[i];
            var now = RotationStart.Find(held, status.Id);
            var min = at + new Vector2(i % columns * step, i / columns * row * Ui);
            var size = new Vector2(24f, 32f) * Ui;
            if (row < 52f) size *= 0.78f;
            ImGui.SetCursorScreenPos(min);
            if (ImGui.InvisibleButton($"{id}{status.Id}", size + new Vector2(6f, row < 52f ? 9f : 16f) * Ui))
            {
                changed = true;
                if (now is { Stacks: > 1 } stacked) RotationStart.Set(held, stacked with { Stacks = stacked.Stacks - 1 });
                else if (now != null) held.RemoveAll(s => s.Id == status.Id);
                else
                {
                    var others = sheet.OneOf.Where(group => group.Contains(status.Id)).SelectMany(group => group).ToList();
                    held.RemoveAll(s => others.Contains(s.Id));
                    RotationStart.Set(held, new(status.Id, status.Seconds, status.Stacks));
                }
            }
            if (ImGui.IsItemHovered())
            {
                ImGui.SetTooltip($"{Natives.Data.Status(status.Id)?.Name}: {(now is { } n ? n.Seconds > 0f ? $"{n.Seconds:0} s left" : "on" : "off")}\nClick {(now == null ? "to turn it on" : now.Value.Stacks > 1 ? $"for {now.Value.Stacks - 1} of its {now.Value.Stacks} stacks" : "to turn it off")}{(status.Seconds > 0f ? ", scroll to change its time" : "")}");
                if (now is { } timed && status.Seconds > 0f && ImGui.GetIO().MouseWheel is var wheel and not 0f)
                {
                    RotationStart.Set(held, timed with { Seconds = Math.Clamp(timed.Seconds + wheel, 1f, status.Seconds) });
                    changed = true;
                }
            }
            DrawStatus(status.Id, now?.Stacks ?? status.Stacks, now?.Seconds, now != null, min, size);
        }
        return changed;
    }

    private static void DrawStatus(ushort id, int stacks, float? seconds, bool on, Vector2 min, Vector2 size)
    {
        var list = ImGui.GetWindowDrawList();
        GameIcons.Draw(list, GameIcons.OfStatus(id, stacks), min, size, on ? 1f : 0.22f);
        if (!on) return;
        Centered(list, seconds > 0f ? $"{seconds:0}" : "on", min + new Vector2(size.X / 2f, size.Y + 1f * Ui), 0.88f, ImGui.GetColorU32(ImGuiCol.Text));
    }

    // The buffs of the bots' jobs: running ones first, then when each comes.
    private bool DrawParty(RotationStart start, Vector2 at)
    {
        var list = ImGui.GetWindowDrawList();
        void Note(string text) => list.AddText(at + new Vector2(0f, 8f * Ui), ImGui.GetColorU32(ImGuiCol.TextDisabled), text);
        if (bots() is not { } jobs) Note("The host's start decides when the bots use theirs");
        else if (jobs.Count == 0) Note("Nobody with you");
        else if (Picked == Fresh && !atPull) Note("Bots use none on a fresh pull");
        else if (!Plugin.Config.BotsUsePartyBuffs) Note("Turned off below");
        else return DrawPartyBuffs(start, at, PartyBuffs.All.Where(b => jobs.Contains(b.From) && start.PartyTimes.ContainsKey(b.Action)).ToList());
        return false;
    }

    private static bool DrawPartyBuffs(RotationStart start, Vector2 at, List<PartyBuff> buffs)
    {
        var list = ImGui.GetWindowDrawList();
        var changed = false;
        var i = 0;
        foreach (var (buff, next) in buffs.Select(b => (b, PartyBuffs.Next(start.PartyTimes[b.Action]))).OrderBy(b => b.Item2).ToList())
        {
            var min = at + new Vector2(i++ * 50f, 0f) * Ui;
            var size = new Vector2(24f, 32f) * Ui;
            var runs = next <= 0f;
            GameIcons.Draw(list, GameIcons.OfStatus(buff.Status, 0), min, size, runs ? 1f : 0.35f);
            GameIcons.Draw(list, 62100u + (uint)buff.From, min + new Vector2(13f, -7f) * Ui, new Vector2(17f * Ui), runs ? 1f : 0.6f);
            Centered(list, runs ? $"{next + PartyBuffs.Seconds:0}" : $"in {next:0}", min + new Vector2(size.X / 2f, size.Y + 1f * Ui), 0.88f, ImGui.GetColorU32(runs ? ImGuiCol.Text : ImGuiCol.TextDisabled));
            ImGui.SetCursorScreenPos(min);
            ImGui.InvisibleButton($"party{buff.Action}", size + new Vector2(6f, 16f) * Ui);
            if (!ImGui.IsItemHovered()) continue;
            ImGui.SetTooltip($"{Natives.Data.Status(buff.Status)?.Name}: {(runs ? $"{next + PartyBuffs.Seconds:0} s left" : $"the {JobSheets.Of(buff.From)?.Name} uses it {next:0} s into the run")}\nScroll to change it");
            if (ImGui.GetIO().MouseWheel is not (var wheel and not 0f)) continue;
            start.PartyTimes[buff.Action] = Math.Clamp(next + wheel, 1f - PartyBuffs.Seconds, PartyBuffs.Recast - PartyBuffs.Seconds);
            changed = true;
        }
        return changed;
    }

    private bool DrawRecasts(RotationStart start)
    {
        var corner = ImGui.GetCursorScreenPos();
        const string Burst = "BURST AND COOLDOWNS";
        var attacks = MathF.Max((sheet.Attacks.Length * 54f + 20f) * Ui, ImGui.CalcTextSize(Burst).X * TitleSize + 20f * Ui);
        var perRow = (int)((Wide * Ui - attacks - 24f * Ui) / (44f * Ui));
        var rows = (sheet.Others.Length + perRow - 1) / perRow;
        var height = (82f + (rows - 1) * 42f) * Ui;
        Panel(corner, new Vector2(attacks, height), Burst);
        var others = corner + new Vector2(attacks + 8f * Ui, 0f);
        Panel(others, new Vector2(Wide * Ui - attacks - 8f * Ui, height), "EVERYTHING ELSE");
        var changed = false;
        for (var i = 0; i < sheet.Attacks.Length; i++) changed |= RecastButton(sheet.Attacks[i], start, corner + new Vector2(12f + i * 54f, 24f) * Ui, Tile * Ui);
        for (var i = 0; i < sheet.Others.Length; i++) changed |= RecastButton(sheet.Others[i], start, others + new Vector2(12f + i % perRow * 44f, 28f + i / perRow * 42f) * Ui, 36f * Ui);
        ImGui.SetCursorScreenPos(corner);
        ImGui.Dummy(new Vector2(Wide * Ui, height + 4f * Ui));
        return changed;
    }

    private static bool RecastButton(ShownRecast recast, RotationStart start, Vector2 min, float size)
    {
        ImGui.SetCursorScreenPos(min);
        var clicked = ImGui.InvisibleButton($"recast{recast.Action}", new Vector2(size));
        var left = start.Recast(recast.Action);
        var changed = false;
        if (clicked) (left, changed) = (left > 0f ? 0f : recast.Seconds, true);
        if (ImGui.IsItemHovered())
        {
            ImGui.SetTooltip($"{Natives.Data.Action(recast.Action)?.Name}: {(left > 0f ? $"{left:0} s left" : "ready")}\nClick to make it {(left > 0f ? "ready" : "just used")}, scroll to change its time");
            if (ImGui.GetIO().MouseWheel is var wheel and not 0f) (left, changed) = (Math.Clamp(left - wheel, 0f, recast.Full), true);
        }
        if (changed) start.Recasts[recast.Action] = left;
        DrawRecastTile(recast, start, min, size);
        return changed;
    }

    // The icon as a hotbar shows it: dark over what still recasts, seconds on it, charges in the corner.
    private static void DrawRecastTile(ShownRecast recast, RotationStart start, Vector2 min, float size)
    {
        var list = ImGui.GetWindowDrawList();
        var left = start.Recast(recast.Action);
        var charges = recast.Charges - (int)MathF.Ceiling(left / recast.Seconds - 0.001f);
        var next = left <= 0f ? 0f : (left - 0.001f) % recast.Seconds;
        GameIcons.Draw(list, GameIcons.OfAction(recast.Action), min, new Vector2(size), left > 0f && charges <= 0 ? 0.55f : 1f);
        if (left > 0f) Sweep(list, min, size, next / recast.Seconds, charges > 0 ? 0.45f : 0.62f);
        var text = left <= 0f ? "" : JobSheet.Clock(next).Replace(" s", "");
        if (left > 0f) Outlined(list, text, min + new Vector2(size / 2f), size / Ui > 40f ? 1.15f : 0.95f);
        if (recast.Charges > 1) Outlined(list, $"{charges}", min + new Vector2(size - 6f * Ui, size - 6f * Ui), 0.85f, Color(Gold));
        list.AddRect(min, min + new Vector2(size), left <= 0f ? Color(Gold, 0.9f) : Color(new Vector4(0f, 0f, 0f, 0.8f)), 4f * Ui, ImDrawFlags.None, (left <= 0f ? 1.6f : 1f) * Ui);
    }

    private static void Sweep(ImDrawListPtr list, Vector2 min, float size, float part, float dark)
    {
        var middle = min + new Vector2(size / 2f);
        list.PushClipRect(min, min + new Vector2(size), true);
        var from = -MathF.PI / 2f + (1f - part) * MathF.Tau;
        var steps = Math.Max(1, (int)(part * 32f));
        var color = ImGui.GetColorU32(new Vector4(0f, 0f, 0f, dark));
        Vector2 Rim(int step) { var (sin, cos) = MathF.SinCos(from + part * MathF.Tau * step / steps); return middle + new Vector2(cos, sin) * size * 0.75f; }
        for (var i = 0; i < steps; i++) list.AddTriangleFilled(middle, Rim(i), Rim(i + 1), color);
        list.PopClipRect();
    }

    private bool DrawCombo(RotationStart start)
    {
        var corner = ImGui.GetCursorScreenPos();
        var list = ImGui.GetWindowDrawList();
        var height = 74f * Ui;
        Panel(corner, new Vector2(Wide * Ui, height), "COMBO: WHAT YOU JUST PRESSED");
        var at = corner + new Vector2(12f, 26f) * Ui;
        var tile = 36f * Ui;
        var changed = false;
        foreach (var (last, _) in sheet.Combos.Prepend((0u, [])))
        {
            ImGui.SetCursorScreenPos(at);
            if (ImGui.InvisibleButton($"combo{last}", new Vector2(tile)))
            {
                (start.Combo, start.ComboSeconds) = (last, last == 0 ? 0f : 30f);
                changed = true;
            }
            var lit = last == (sheet.Combos.Any(c => c.Last == start.Combo) ? start.Combo : 0);
            if (last == 0)
            {
                list.AddRectFilled(at, at + new Vector2(tile), ImGui.GetColorU32(new Vector4(1f, 1f, 1f, 0.06f)), 4f * Ui);
                Centered(list, "none", at + new Vector2(tile / 2f, tile / 2f - 7f * Ui), 0.8f, ImGui.GetColorU32(lit ? ImGuiCol.Text : ImGuiCol.TextDisabled));
            }
            else GameIcons.Draw(list, GameIcons.OfAction(last), at, new Vector2(tile), lit ? 1f : 0.35f);
            if (lit) list.AddRect(at, at + new Vector2(tile), Color(Gold), 4f * Ui, ImDrawFlags.None, 2f * Ui);
            if (ImGui.IsItemHovered()) ImGui.SetTooltip(last == 0 ? "No combo running" : Natives.Data.Action(last)?.Name ?? "");
            at.X += tile + 8f * Ui;
        }
        var follows = sheet.Combos.FirstOrDefault(c => c.Last == start.Combo).Next;
        if (follows is not { Length: > 0 }) follows = [];
        at.X += 14f * Ui;
        list.AddText(at + new Vector2(0f, 10f * Ui), ImGui.GetColorU32(ImGuiCol.TextDisabled), follows.Length > 0 ? "next:" : "next: a new combo");
        at.X += 44f * Ui;
        foreach (var next in follows)
        {
            GameIcons.Draw(list, GameIcons.OfAction(next), at + new Vector2(0f, 3f * Ui), new Vector2(30f * Ui));
            at.X += 36f * Ui;
        }
        ImGui.SetCursorScreenPos(corner);
        ImGui.Dummy(new Vector2(Wide * Ui, height + 4f * Ui));
        return changed;
    }

    private void DrawFooter()
    {
        var use = Plugin.Config.BotsUsePartyBuffs;
        ImGui.BeginDisabled(bots() is null);
        if (ImGui.Checkbox("Bots use their party buffs when real players do", ref use))
        {
            Plugin.Config.BotsUsePartyBuffs = use;
            Plugin.Config.Save();
        }
        ImGui.EndDisabled();
        if (bots() is null && ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) ImGui.SetTooltip("The host decides this in a multiplayer session.");
        if (note is { } told && ImGui.GetTime() - told.At < NoteSeconds)
        {
            ImGui.SameLine();
            ImGui.TextColored(Gold, told.Text);
        }

        var button = new Vector2(94f * Ui, 0f);
        ImGui.SameLine(Wide * Ui - 4f * button.X - 3f * ImGui.GetStyle().ItemSpacing.X + ImGui.GetStyle().WindowPadding.X);
        var saved = RotationPicks.Saved(scenario!, sheet.Job);
        ImGui.BeginDisabled(saved.Count == 0);
        if (ImGui.Button("Saved...", button)) ImGui.OpenPopup("##saved-starts");
        ImGui.EndDisabled();
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) ImGui.SetTooltip(saved.Count == 0 ? $"None saved yet for {sheet.Name} at {Mechanic}" : $"Your starts for {sheet.Name} at {Mechanic}");
        ImGui.SameLine();
        if (ImGui.Button("Save as...", button))
        {
            newName = pick.Card == RotationCard.Own ? pick.Name : "";
            ImGui.OpenPopup("##save-start");
        }
        ImGui.SameLine();
        if (ImGui.Button("Copy code", button))
        {
            ImGui.SetClipboardText(StartCode.Write(Shown, sheet.Job));
            Tell("Copied");
        }
        if (ImGui.IsItemHovered()) ImGui.SetTooltip("This start as text, for a friend to paste here");
        ImGui.SameLine();
        if (ImGui.Button("Paste code", button)) Paste(ImGui.GetClipboardText());
        DrawSavePopup();
        DrawSavedPopup(saved);
    }

    internal void Paste(string code)
    {
        if (StartCode.Read(code, sheet.Job, level) is not { } start)
        {
            Tell($"That isn't a {sheet.Name} start code");
            return;
        }
        picture.Clean(start.Gauge).CopyTo(start.Gauge, 0);
        MakeOwn(start);
        Tell("Pasted");
    }

    private void DrawSavePopup()
    {
        if (!ImGui.BeginPopup("##save-start")) return;
        if (ImGui.IsWindowAppearing()) ImGui.SetKeyboardFocusHere();
        ImGui.SetNextItemWidth(200f * Ui);
        var entered = ImGui.InputTextWithHint("##start-name", "Name", ref newName, NameLength, ImGuiInputTextFlags.EnterReturnsTrue);
        ImGui.SameLine();
        var name = newName.Trim();
        ImGui.BeginDisabled(name.Length == 0);
        if ((ImGui.Button("Save") || entered) && name.Length > 0)
        {
            MakeOwn(Shown.Copy(), name);
            RotationPicks.Save(scenario!, sheet.Job, name, pick.Own);
            ImGui.CloseCurrentPopup();
        }
        ImGui.EndDisabled();
        ImGui.EndPopup();
    }

    private void DrawSavedPopup(IReadOnlyList<NamedStart> saved)
    {
        if (!ImGui.BeginPopup("##saved-starts")) return;
        foreach (var start in saved.ToList())
        {
            ImGui.PushID(start.Name);
            if (ImGui.Selectable(start.Name, pick.Card == RotationCard.Own && pick.Name == start.Name, ImGuiSelectableFlags.None, new Vector2(200f * Ui, 0f))
                && StartCode.Read(start.Code, sheet.Job, level) is { } read) MakeOwn(read, start.Name);
            ImGui.SameLine();
            if (ImGui.SmallButton("Delete"))
            {
                RotationPicks.Forget(scenario!, sheet.Job, start.Name);
                Keep();
            }
            ImGui.PopID();
        }
        ImGui.EndPopup();
    }

    private static void Centered(ImDrawListPtr list, string text, Vector2 top, float scale, uint color)
    {
        var width = ImGui.CalcTextSize(text).X * scale;
        list.AddText(ImGui.GetFont(), ImGui.GetFontSize() * scale, top - new Vector2(width / 2f, 0f), color, text);
    }

    private static void Outlined(ImDrawListPtr list, string text, Vector2 middle, float scale, uint? color = null)
    {
        var size = ImGui.CalcTextSize(text) * scale;
        var at = middle - size / 2f;
        foreach (var step in (ReadOnlySpan<Vector2>)[new(-1, 0), new(1, 0), new(0, -1), new(0, 1)])
            list.AddText(ImGui.GetFont(), ImGui.GetFontSize() * scale, at + step * Ui, ImGui.GetColorU32(new Vector4(0f, 0f, 0f, 0.9f)), text);
        list.AddText(ImGui.GetFont(), ImGui.GetFontSize() * scale, at, color ?? ImGui.GetColorU32(new Vector4(1f, 1f, 1f, 1f)), text);
    }
}
