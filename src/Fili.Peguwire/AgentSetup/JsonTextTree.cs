using System.Text;

namespace Fili.Peguwire.AgentSetup;

/// <summary>A JSON value and where it sits in the text: <see cref="Start"/> its first character, <see cref="End"/> just after its last.</summary>
public abstract record JNode(int Start, int End);

public sealed record JObject(int Start, int End, IReadOnlyList<JProperty> Properties) : JNode(Start, End)
{
    /// <summary>The property named <paramref name="name"/> (the last, as a reader takes it); null when none.</summary>
    public JProperty? Find(string name) => Properties.LastOrDefault(p => p.Name == name);
}

public sealed record JProperty(string Name, int NameStart, JNode Value);

public sealed record JArray(int Start, int End, IReadOnlyList<JNode> Items) : JNode(Start, End);

/// <summary>A string, number, true, false or null; <see cref="Text"/> is a string's value, null for the others.</summary>
public sealed record JScalar(int Start, int End, string? Text) : JNode(Start, End);

/// <summary>
/// Reads JSON as it is written, keeping where each value sits, so a settings file can be changed by
/// inserting text and nothing else (docs/design/22 §L step 3): every byte the person wrote stays as
/// it was. Takes what agents' settings readers take: a leading BOM, <c>//</c> and <c>/* */</c>
/// comments, trailing commas. Anything else is refused (null), never guessed at.
/// </summary>
public static class JsonTextTree
{
    /// <summary>The value <paramref name="text"/> holds; null when it is not JSON this reader takes.</summary>
    public static JNode? Parse(string text)
    {
        var p = new Reader(text);
        try
        {
            p.Skip();
            var value = p.Value(0);
            p.Skip();
            return p.AtEnd ? value : null;
        }
        catch (FormatException)
        {
            return null;
        }
    }

    sealed class Reader(string text)
    {
        int _i = text.Length > 0 && text[0] == '\uFEFF' ? 1 : 0;

        public bool AtEnd => _i >= text.Length;

        static FormatException Bad() => new("not JSON");

        /// <summary>Past white space and comments.</summary>
        public void Skip()
        {
            while (_i < text.Length)
            {
                var c = text[_i];
                if (c is ' ' or '\t' or '\r' or '\n')
                    _i++;
                else if (c == '/' && _i + 1 < text.Length && text[_i + 1] == '/')
                {
                    while (_i < text.Length && text[_i] != '\n')
                        _i++;
                }
                else if (c == '/' && _i + 1 < text.Length && text[_i + 1] == '*')
                {
                    var close = text.IndexOf("*/", _i + 2, StringComparison.Ordinal);
                    _i = close < 0 ? throw Bad() : close + 2;
                }
                else
                    return;
            }
        }

        public JNode Value(int depth)
        {
            if (depth > 64 || AtEnd)
                throw Bad();
            return text[_i] switch
            {
                '{' => Object(depth),
                '[' => Array(depth),
                '"' => String(),
                _ => Literal(),
            };
        }

        JObject Object(int depth)
        {
            var start = _i++;
            var props = new List<JProperty>();
            Skip();
            while (!AtEnd && text[_i] != '}')
            {
                if (text[_i] != '"')
                    throw Bad();
                var nameStart = _i;
                var name = String().Text!;
                Skip();
                if (AtEnd || text[_i] != ':')
                    throw Bad();
                _i++;
                Skip();
                props.Add(new JProperty(name, nameStart, Value(depth + 1)));
                Skip();
                if (!AtEnd && text[_i] == ',')
                {
                    _i++;
                    Skip();
                }
                else if (AtEnd || text[_i] != '}')
                    throw Bad();
            }
            if (AtEnd)
                throw Bad();
            _i++;
            return new JObject(start, _i, props);
        }

        JArray Array(int depth)
        {
            var start = _i++;
            var items = new List<JNode>();
            Skip();
            while (!AtEnd && text[_i] != ']')
            {
                items.Add(Value(depth + 1));
                Skip();
                if (!AtEnd && text[_i] == ',')
                {
                    _i++;
                    Skip();
                }
                else if (AtEnd || text[_i] != ']')
                    throw Bad();
            }
            if (AtEnd)
                throw Bad();
            _i++;
            return new JArray(start, _i, items);
        }

        JScalar String()
        {
            var start = _i++;
            var value = new StringBuilder();
            while (true)
            {
                if (AtEnd)
                    throw Bad();
                var c = text[_i++];
                if (c == '"')
                    return new JScalar(start, _i, value.ToString());
                if (c < ' ')
                    throw Bad();
                if (c != '\\')
                {
                    value.Append(c);
                    continue;
                }
                if (AtEnd)
                    throw Bad();
                var e = text[_i++];
                switch (e)
                {
                    case '"' or '\\' or '/': value.Append(e); break;
                    case 'b': value.Append('\b'); break;
                    case 'f': value.Append('\f'); break;
                    case 'n': value.Append('\n'); break;
                    case 'r': value.Append('\r'); break;
                    case 't': value.Append('\t'); break;
                    case 'u' when _i + 4 <= text.Length && int.TryParse(text.AsSpan(_i, 4), System.Globalization.NumberStyles.HexNumber, null, out var code):
                        value.Append((char)code);
                        _i += 4;
                        break;
                    default: throw Bad();
                }
            }
        }

        JScalar Literal()
        {
            var start = _i;
            while (!AtEnd && (char.IsAsciiLetterOrDigit(text[_i]) || text[_i] is '-' or '+' or '.'))
                _i++;
            var word = text[start.._i];
            if (word is not ("true" or "false" or "null") && !double.TryParse(word, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out _))
                throw Bad();
            return new JScalar(start, _i, null);
        }
    }
}
