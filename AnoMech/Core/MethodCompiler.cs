using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;

namespace AnoMech.Core;

// Compiles code without running it: the types it is given and what those use, where `follows` lets it. .NET's own
// comes compiled, but for its generic code: a List of a fight's struct is compiled by the first call that needs it.
internal sealed class MethodCompiler(Func<bool> stopped)
{
    private const BindingFlags Declared = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

    private static readonly Dictionary<short, OpCode> Codes = typeof(OpCodes).GetFields().Select(f => (OpCode)f.GetValue(null)!).ToDictionary(c => c.Value);

    private readonly HashSet<MethodBase> seen = [];
    private readonly HashSet<Type> made = [];
    private readonly Stack<MethodBase> next = [];

    public int Compiled { get; private set; }

    public void Compile(IEnumerable<Type> types, Func<Type, bool> follows)
    {
        foreach (var type in types)
        {
            Make(type, follows);
            while (!stopped() && next.TryPop(out var method))
            {
                if (!Prepare(method)) continue;
                Compiled++;
                foreach (var used in UsedBy(method))
                {
                    if (used.DeclaringType is not { } its || !(follows(its) || its.IsGenericType || used.IsGenericMethod)) continue;
                    Add(used);
                    if (used.IsConstructor) Make(its, follows);
                }
            }
        }
    }

    // An object's overrides are called through its base types, so no call names them.
    private void Make(Type type, Func<Type, bool> follows)
    {
        for (var its = type; its is not null && (follows(its) || its.IsGenericType) && made.Add(its); its = its.BaseType)
            foreach (var method in its.GetMembers(Declared).OfType<MethodBase>())
                if (follows(its) || method.IsVirtual && !LeftOut(method)) Add(method);
    }

    // Of .NET's own: a Linq step's Where, Select, Skip and Take, each a new type with the same four and no end to them;
    // and what only an untyped collection or a search for one item calls, half of all there is and next to never used.
    private static bool LeftOut(MethodBase method)
        => method is MethodInfo { ReturnType: { IsAbstract: true } its } && typeof(IEnumerable).IsAssignableFrom(its)
           || method.Name.StartsWith("System.Collections.I", StringComparison.Ordinal) || method.Name.StartsWith("TryGet", StringComparison.Ordinal);

    private void Add(MethodBase method)
    {
        if (!method.IsAbstract && !method.ContainsGenericParameters && method.DeclaringType?.ContainsGenericParameters == false && seen.Add(method)) next.Push(method);
    }

    // One that can't be compiled ahead is compiled as it runs, as before.
    private static bool Prepare(MethodBase method)
    {
        try
        {
            var arguments = Arguments(method.DeclaringType!).Concat(method.IsGenericMethod ? method.GetGenericArguments() : []).Select(t => t.TypeHandle).ToArray();
            // Without an address of its own, one that implements an interface isn't compiled below.
            if (method.IsVirtual) method.MethodHandle.GetFunctionPointer();
            RuntimeHelpers.PrepareMethod(method.MethodHandle, arguments);
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    private static Type[] Arguments(Type type) => type.IsGenericType ? type.GetGenericArguments() : [];

    private static List<MethodBase> UsedBy(MethodBase method)
    {
        var used = new List<MethodBase>();
        try
        {
            if (method.GetMethodBody()?.GetILAsByteArray() is not { } il) return used;
            var (typeArguments, methodArguments) = (Arguments(method.DeclaringType!), method.IsGenericMethod ? method.GetGenericArguments() : null);
            for (var at = 0; at < il.Length;)
            {
                var code = Codes[il[at] == 0xFE ? (short)(0xFE00 | il[at + 1]) : il[at]];
                at += code.Size;
                if (code.OperandType == OperandType.InlineMethod && method.Module.ResolveMethod(BitConverter.ToInt32(il, at), typeArguments, methodArguments) is { } its) used.Add(its);
                at += code.OperandType switch
                {
                    OperandType.InlineNone => 0,
                    OperandType.ShortInlineBrTarget or OperandType.ShortInlineI or OperandType.ShortInlineVar => 1,
                    OperandType.InlineVar => 2,
                    OperandType.InlineI8 or OperandType.InlineR => 8,
                    OperandType.InlineSwitch => 4 + 4 * BitConverter.ToInt32(il, at),
                    _ => 4,
                };
            }
        }
        catch (Exception)
        {
            // Names something that isn't there.
        }
        return used;
    }
}
