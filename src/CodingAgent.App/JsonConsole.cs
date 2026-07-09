using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace CodingAgent.App;

/// <summary>
/// Pretty-prints and (optionally) ANSI syntax-highlights compact JSON in a single
/// pass over the bytes using <see cref="Utf8JsonReader"/> — no external dependencies.
/// Colour is emitted only when writing to a real terminal (auto-disabled when output
/// is redirected/piped or the NO_COLOR environment variable is set).
/// </summary>
internal static class JsonConsole
{
    private const string Reset = "\u001b[0m";
    private const string PropColor = "\u001b[36m";   // cyan
    private const string StrColor = "\u001b[32m";    // green
    private const string NumColor = "\u001b[33m";    // yellow
    private const string KeywordColor = "\u001b[35m"; // magenta
    private const string PunctColor = "\u001b[90m";  // bright black

    private static readonly JavaScriptEncoder Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping;

    private static bool ColorEnabled =>
        !Console.IsOutputRedirected &&
        string.IsNullOrEmpty(Environment.GetEnvironmentVariable("NO_COLOR"));

    public static string Format(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return json;

        try
        {
            return Format(Encoding.UTF8.GetBytes(json));
        }
        catch (JsonException)
        {
            // Not valid JSON — return unchanged.
            return json;
        }
    }

    private static string Format(ReadOnlySpan<byte> utf8)
    {
        var color = ColorEnabled;
        var sb = new StringBuilder();
        var reader = new Utf8JsonReader(utf8, new JsonReaderOptions { CommentHandling = JsonCommentHandling.Skip });

        var indent = 0;
        var needComma = false;
        var afterProperty = false;

        void NewLine()
        {
            sb.Append('\n');
            sb.Append(' ', indent * 2);
        }

        void Punct(string s) => sb.Append(color ? PunctColor + s + Reset : s);

        while (reader.Read())
        {
            switch (reader.TokenType)
            {
                case JsonTokenType.StartObject:
                case JsonTokenType.StartArray:
                    if (needComma) Punct(",");
                    if (!afterProperty && (needComma || indent > 0)) NewLine();
                    else if (afterProperty) { /* stay on same line after ':' */ }
                    Punct(reader.TokenType == JsonTokenType.StartObject ? "{" : "[");
                    indent++;
                    needComma = false;
                    afterProperty = false;
                    break;

                case JsonTokenType.EndObject:
                case JsonTokenType.EndArray:
                    indent--;
                    if (needComma) NewLine(); // had content
                    Punct(reader.TokenType == JsonTokenType.EndObject ? "}" : "]");
                    needComma = true;
                    afterProperty = false;
                    break;

                case JsonTokenType.PropertyName:
                    if (needComma) Punct(",");
                    NewLine();
                    var name = JsonSerializer.Serialize(reader.GetString(), new JsonSerializerOptions { Encoder = Encoder });
                    sb.Append(color ? PropColor + name + Reset : name);
                    Punct(": ");
                    needComma = false;
                    afterProperty = true;
                    continue;

                case JsonTokenType.String:
                    EmitScalar(sb, JsonSerializer.Serialize(reader.GetString(), new JsonSerializerOptions { Encoder = Encoder }), StrColor, color, ref needComma, ref afterProperty, NewLine, Punct);
                    break;

                case JsonTokenType.Number:
                    EmitScalar(sb, Encoding.UTF8.GetString(reader.ValueSpan), NumColor, color, ref needComma, ref afterProperty, NewLine, Punct);
                    break;

                case JsonTokenType.True:
                    EmitScalar(sb, "true", KeywordColor, color, ref needComma, ref afterProperty, NewLine, Punct);
                    break;

                case JsonTokenType.False:
                    EmitScalar(sb, "false", KeywordColor, color, ref needComma, ref afterProperty, NewLine, Punct);
                    break;

                case JsonTokenType.Null:
                    EmitScalar(sb, "null", KeywordColor, color, ref needComma, ref afterProperty, NewLine, Punct);
                    break;
            }
        }

        return sb.ToString();
    }

    private static void EmitScalar(
        StringBuilder sb, string raw, string colorCode, bool color,
        ref bool needComma, ref bool afterProperty,
        Action newLine, Action<string> punct)
    {
        if (!afterProperty)
        {
            if (needComma) punct(",");
            newLine();
        }
        sb.Append(color ? colorCode + raw + Reset : raw);
        needComma = true;
        afterProperty = false;
    }
}
