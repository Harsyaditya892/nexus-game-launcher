using System.Text;
namespace Nexus.Core.Scanning;

/// <summary>Object node of a Valve KeyValues (VDF/ACF) document. Values are string or VdfObject.</summary>
public sealed class VdfObject : Dictionary<string, object>
{
    public VdfObject() : base(StringComparer.OrdinalIgnoreCase) { }
    public string? GetString(string key) => TryGetValue(key, out var v) ? v as string : null;
    public VdfObject? GetObject(string key) => TryGetValue(key, out var v) ? v as VdfObject : null;
}

/// <summary>Minimal parser for Valve's text KeyValues format (libraryfolders.vdf, appmanifest_*.acf).</summary>
public static class VdfParser
{
    public static VdfObject Parse(string text)
    {
        var pos = 0;
        return ParseObject(text, ref pos, top: true);
    }

    private static VdfObject ParseObject(string t, ref int p, bool top)
    {
        var obj = new VdfObject();
        while (true)
        {
            SkipWhitespaceAndComments(t, ref p);
            if (p >= t.Length)
            {
                if (top) return obj;
                throw new FormatException("Unexpected end of VDF: missing '}'.");
            }
            if (t[p] == '}')
            {
                if (top) throw new FormatException("Unmatched '}' in VDF.");
                p++;
                return obj;
            }
            var key = ReadToken(t, ref p);
            SkipWhitespaceAndComments(t, ref p);
            if (p >= t.Length) throw new FormatException($"Unexpected end of VDF after key '{key}'.");
            if (t[p] == '{')
            {
                p++;
                obj[key] = ParseObject(t, ref p, top: false);
            }
            else
            {
                obj[key] = ReadToken(t, ref p);
            }
        }
    }

    private static void SkipWhitespaceAndComments(string t, ref int p)
    {
        while (p < t.Length)
        {
            if (char.IsWhiteSpace(t[p])) { p++; continue; }
            if (t[p] == '/' && p + 1 < t.Length && t[p + 1] == '/')
            {
                while (p < t.Length && t[p] != '\n') p++;
                continue;
            }
            break;
        }
    }

    private static string ReadToken(string t, ref int p)
    {
        if (t[p] == '"')
        {
            p++;
            var sb = new StringBuilder();
            while (p < t.Length && t[p] != '"')
            {
                if (t[p] == '\\' && p + 1 < t.Length)
                {
                    p++;
                    sb.Append(t[p] switch { 'n' => '\n', 't' => '\t', _ => t[p] });
                }
                else sb.Append(t[p]);
                p++;
            }
            if (p >= t.Length) throw new FormatException("Unterminated quoted string in VDF.");
            p++; // closing quote
            return sb.ToString();
        }
        var start = p;
        while (p < t.Length && !char.IsWhiteSpace(t[p]) && t[p] != '{' && t[p] != '}' && t[p] != '"') p++;
        if (p == start) throw new FormatException($"Unexpected character '{t[p]}' in VDF.");
        return t[start..p];
    }
}
