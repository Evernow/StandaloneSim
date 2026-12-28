using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AnoMech.Core.Native.Implementations.Pointers;
using AnoMech.Core.UserActions;

namespace AnoMech.Core.RotationStarts;

// A start as text players can send each other. Reading one keeps only what the job's sheet knows at
// that level, within what the game allows.
public static class StartCode
{
    private const string Mark = "ROT1-";
    private const float Step = 0.1f;
    private const int MostEntries = 64;

    public static string Write(RotationStart start, JobId job)
    {
        using var bytes = new MemoryStream();
        using var writer = new BinaryWriter(bytes);
        writer.Write((byte)job);
        writer.Write(start.Gauge);
        foreach (var statuses in (IEnumerable<List<HeldStatus>>)[start.Own, start.OnBoss])
        {
            writer.Write((byte)statuses.Count);
            foreach (var status in statuses)
            {
                writer.Write(status.Id);
                writer.Write(Tenths(status.Seconds));
                writer.Write((byte)status.Stacks);
            }
        }
        foreach (var times in (IEnumerable<Dictionary<uint, float>>)[start.Recasts, start.PartyTimes])
        {
            writer.Write((byte)times.Count);
            foreach (var (action, seconds) in times)
            {
                writer.Write((ushort)action);
                writer.Write(Tenths(seconds));
            }
        }
        writer.Write((ushort)start.Combo);
        writer.Write(Tenths(start.ComboSeconds));
        writer.Write((ushort)start.Mp);
        return Mark + Convert.ToBase64String(bytes.ToArray()).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }

    private static short Tenths(float seconds) => (short)MathF.Round(Math.Clamp(seconds, -3000f, 3000f) / Step);

    public static RotationStart? Read(string? code, JobId job, int level)
    {
        code = code?.Trim() ?? "";
        if (!code.StartsWith(Mark, StringComparison.Ordinal) || JobSheets.Of(job, level) is not { } sheet) return null;
        try
        {
            var text = code[Mark.Length..].Replace('-', '+').Replace('_', '/');
            using var reader = new BinaryReader(new MemoryStream(Convert.FromBase64String(text.PadRight((text.Length + 3) / 4 * 4, '='))));
            if (reader.ReadByte() != (byte)job) return null;
            var gauge = reader.ReadBytes(ActorGaugePacket.ValuesLength);
            if (gauge.Length != ActorGaugePacket.ValuesLength) return null;
            var start = new RotationStart { Gauge = gauge, Own = Statuses(reader, sheet.Buffs), OnBoss = Statuses(reader, sheet.OnBoss) };
            var recasts = sheet.Attacks.Concat(sheet.Others).ToDictionary(r => r.Action, r => (0f, r.Full));
            foreach (var (action, seconds) in Times(reader, recasts)) start.Recasts[action] = seconds;
            foreach (var (action, seconds) in Times(reader, PartyBuffs.At(level).ToDictionary(b => b.Action, _ => (-PartyBuffs.Recast, PartyBuffs.Recast)))) start.PartyTimes[action] = seconds;
            uint combo = reader.ReadUInt16();
            var comboSeconds = reader.ReadInt16() * Step;
            if (sheet.Combos.Any(c => c.Last == combo) && comboSeconds > 0f) (start.Combo, start.ComboSeconds) = (combo, MathF.Min(comboSeconds, 30f));
            start.Mp = Math.Clamp((int)reader.ReadUInt16(), 0, 10000);
            return start;
        }
        catch (Exception e) when (e is FormatException or EndOfStreamException or ArgumentException)
        {
            return null;
        }
    }

    private static List<HeldStatus> Statuses(BinaryReader reader, ShownStatus[] known)
    {
        var statuses = new List<HeldStatus>();
        for (var left = Math.Min(reader.ReadByte(), (byte)MostEntries); left > 0; left--)
        {
            var (id, seconds, stacks) = (reader.ReadUInt16(), reader.ReadInt16() * Step, reader.ReadByte());
            if (known.FirstOrDefault(k => k.Id == id) is not { Id: not 0 } shown) continue;
            statuses.Add(new(id, Math.Clamp(seconds, 0f, shown.Seconds), Math.Min(stacks, shown.Stacks)));
        }
        return statuses;
    }

    private static List<(uint Action, float Seconds)> Times(BinaryReader reader, Dictionary<uint, (float Least, float Most)> known)
    {
        var times = new List<(uint, float)>();
        for (var left = Math.Min(reader.ReadByte(), (byte)MostEntries); left > 0; left--)
        {
            var (action, seconds) = ((uint)reader.ReadUInt16(), reader.ReadInt16() * Step);
            if (known.TryGetValue(action, out var range)) times.Add((action, Math.Clamp(seconds, range.Least, range.Most)));
        }
        return times;
    }
}
