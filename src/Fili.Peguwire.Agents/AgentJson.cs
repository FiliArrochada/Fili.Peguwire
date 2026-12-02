using System.Text.Json.Serialization;

namespace Fili.Peguwire.Agents;

/// <summary>
/// The one JSON shape of everything here: camelCase names, a field left out when null, and a field not of
/// its type read as not reported (<c>Lenient.cs</c>). Source-generated, so the NativeAOT reporter and the
/// app write and read the same bytes without reflection.
/// </summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    Converters = [typeof(LenientString), typeof(LenientInt64), typeof(LenientNullableInt64), typeof(LenientInt32),
        typeof(LenientNullableInt32), typeof(LenientNullableDouble), typeof(LenientNullableBoolean)])]
[JsonSerializable(typeof(AgentRecord))]
[JsonSerializable(typeof(HistoryDocument))]
[JsonSerializable(typeof(HistoryEntry))]
public sealed partial class AgentJson : JsonSerializerContext;
