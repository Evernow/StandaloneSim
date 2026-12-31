using System;
using System.Collections.Generic;
using System.Linq;

namespace AnoMech.Core.Scenarios.Rolls;

// One of a fixed set of values, each as likely as the others unless Weighted.
public sealed class Choice<T> : Roll<T> where T : notnull
{
    public IReadOnlyList<T> Values { get; }
    public IReadOnlyList<string> ValueLabels { get; }

    private readonly IReadOnlyList<object> boxedValues;
    private readonly IReadOnlyList<int>? weights;

    internal Choice(IReadOnlyList<T> values, string? label = null, IReadOnlyList<string>? valueLabels = null, IReadOnlyList<int>? weights = null) : base(label)
    {
        if (values.Count == 0)
            throw new ArgumentException("A roll needs at least one value.");
        if (values.Distinct().Count() != values.Count)
            throw new ArgumentException($"A roll's values must be distinct: {string.Join(", ", values)}.");
        if (valueLabels != null && valueLabels.Count != values.Count)
            throw new ArgumentException($"{label}: {valueLabels.Count} labels for {values.Count} values.");
        Values = values;
        ValueLabels = valueLabels ?? values.Select(RollLabels.Of).ToList();
        boxedValues = values.Cast<object>().ToList();
        this.weights = weights;
    }

    // Gives the roll a settings row. Without value labels the roll keeps the ones it has.
    public Choice<T> Ui(string label, params string[] valueLabels)
        => new(Values, label, valueLabels.Length == 0 ? ValueLabels : valueLabels, weights);

    // How often each comes up, against the others.
    public Choice<T> Weighted(Func<T, int> weight) => new(Values, Label, ValueLabels, Values.Select(weight).ToList());

    internal override IReadOnlyList<object> Options => boxedValues;
    internal override IReadOnlyList<string> OptionLabels => ValueLabels;

    internal override object Draw(RollContext context)
        => context.Pins.Value(this) ?? boxedValues[weights is null ? context.Rng.Next(boxedValues.Count) : Weighed(context.Rng.Next(weights.Sum()))];

    internal override int[] ToWire(object value) => [IndexOf((T)value)];
    internal override object? FromWire(int[] wire) => wire is [var index] && IsIndex(index) ? boxedValues[index] : null;

    internal int IndexOf(T value) => boxedValues.ToList().IndexOf(value);
    internal bool IsWeighted => weights != null;
    internal bool IsIndex(int index) => index >= 0 && index < Values.Count;

    private int Weighed(int drawn)
    {
        var at = 0;
        while ((drawn -= weights![at]) >= 0) at++;
        return at;
    }
}
