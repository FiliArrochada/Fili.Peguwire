using System.Reflection;
using System.Reflection.Emit;

namespace Fili.Peguwire.UnitTests.Companion.Harness;

/// <summary>
/// The companion's log rule as a scan of compiled code (NFR-6, NFR-11): its code logs only through one
/// typed facade, whose methods take value types (counts, durations, enum kinds, ids) and the logger,
/// never a string, an object or an exception. Every method body in the given namespaces is read
/// instruction by instruction; any call into <c>Microsoft.Extensions.Logging</c> outside the facade
/// is a violation, as is a facade parameter of another type (a value type counts only if nothing in it
/// is a reference, so a tuple or pair holding a string fails), or a read of an exception's message in
/// the facade. Writing anywhere else is flagged everywhere, the facade included: the console,
/// <c>Debug</c>, <c>Trace</c> and an <c>EventSource</c>. It does not judge what a value means, so an
/// id still needs review.
/// </summary>
public static class LogCallScan
{
    static readonly Dictionary<short, OpCode> Codes = typeof(OpCodes)
        .GetFields(BindingFlags.Public | BindingFlags.Static)
        .Select(f => (OpCode)f.GetValue(null)!)
        .ToDictionary(o => o.Value);

    public static IReadOnlyList<string> Violations(Assembly assembly, IEnumerable<string> namespaces, Type facade)
    {
        var scoped = namespaces.ToArray();
        var found = new List<string>();

        foreach (var m in facade.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            foreach (var p in m.GetParameters())
                if (!Allowed(p.ParameterType))
                    found.Add($"{facade.Name}.{m.Name}: parameter {p.Name} is {p.ParameterType.Name}");

        foreach (var type in assembly.GetTypes().Where(t => t.Namespace is { } ns && scoped.Any(s => ns == s || ns.StartsWith(s + ".", StringComparison.Ordinal))))
            foreach (var method in Bodies(type))
                foreach (var target in Calls(method))
                {
                    var inFacade = Outermost(type) == facade;
                    if (target.DeclaringType?.Namespace?.StartsWith("Microsoft.Extensions.Logging", StringComparison.Ordinal) == true && !inFacade)
                        found.Add($"{type.Name}.{method.Name} calls {target.DeclaringType.Name}.{target.Name} outside {facade.Name}");
                    if (OtherOutput(target.DeclaringType))
                        found.Add($"{type.Name}.{method.Name} writes through {target.DeclaringType!.Name}.{target.Name}");
                    if (inFacade && target.Name == "get_Message" && typeof(Exception).IsAssignableFrom(target.DeclaringType))
                        found.Add($"{type.Name}.{method.Name} reads an exception's message");
                }

        return found;
    }

    static bool OtherOutput(Type? t) =>
        t is not null && (t == typeof(Console) || t == typeof(System.Diagnostics.Debug) || t == typeof(System.Diagnostics.Trace)
            || typeof(System.Diagnostics.Tracing.EventSource).IsAssignableFrom(t));

    static bool Allowed(Type t) => t.FullName == "Microsoft.Extensions.Logging.ILogger" || Plain(t, 0);

    /// <summary>A value type with no reference anywhere in it: primitives, enums, and structs of those.</summary>
    static bool Plain(Type t, int depth)
    {
        if (!t.IsValueType || depth > 4)
            return false;
        if (t.IsPrimitive || t.IsEnum)
            return true;
        return t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).All(f => Plain(f.FieldType, depth + 1));
    }

    static Type Outermost(Type t) => t.DeclaringType is { } d ? Outermost(d) : t;

    static IEnumerable<MethodBase> Bodies(Type type)
    {
        const BindingFlags all = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly;
        foreach (var m in type.GetMethods(all)) yield return m;
        foreach (var c in type.GetConstructors(all)) yield return c;
    }

    /// <summary>The methods a body calls (call, callvirt, newobj, ldftn), read from its IL.</summary>
    internal static IEnumerable<MethodBase> Calls(MethodBase method)
    {
        var il = method.GetMethodBody()?.GetILAsByteArray();
        if (il is null)
            yield break;
        var i = 0;
        while (i < il.Length)
        {
            short value = il[i] == 0xFE ? (short)(0xFE00 | il[++i]) : il[i];
            i++;
            if (!Codes.TryGetValue(value, out var op))
                yield break; // an opcode this runtime does not name: stop rather than misread
            if (op.OperandType == OperandType.InlineMethod)
            {
                MethodBase? target = null;
                try
                {
                    target = method.Module.ResolveMethod(BitConverter.ToInt32(il, i),
                        method.DeclaringType?.IsGenericType == true ? method.DeclaringType.GetGenericArguments() : null,
                        method.IsGenericMethod ? method.GetGenericArguments() : null);
                }
                catch (ArgumentException) { }
                if (target is not null)
                    yield return target;
            }

            i += op.OperandType switch
            {
                OperandType.InlineNone => 0,
                OperandType.ShortInlineBrTarget or OperandType.ShortInlineI or OperandType.ShortInlineVar => 1,
                OperandType.InlineVar => 2,
                OperandType.InlineI8 or OperandType.InlineR => 8,
                OperandType.InlineSwitch => 4 + 4 * BitConverter.ToInt32(il, i),
                _ => 4,
            };
        }
    }
}
