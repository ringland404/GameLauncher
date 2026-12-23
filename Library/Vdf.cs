using System.Text;

namespace GameLauncher.Library;

/// <summary>A small reader for the text format Steam uses in its .vdf and .acf files.</summary>
public sealed class Vdf
{
    private readonly Dictionary<string, string> _values = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Vdf> _sections = new(StringComparer.OrdinalIgnoreCase);

    public string? this[string key] => _values.GetValueOrDefault(key);
    public Vdf? Section(string key) => _sections.GetValueOrDefault(key);
    public IEnumerable<Vdf> Sections => _sections.Values;
    public IEnumerable<(string Name, Vdf Section)> NamedSections => _sections.Select(s => (s.Key, s.Value));

    public static Vdf Load(string path)
    {
        // Steam may be writing the file at the same moment, so don't ask for exclusive access.
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return Parse(reader.ReadToEnd());
    }

    public static Vdf Parse(string text)
    {
        var pos = 0;
        return ParseSection(text, ref pos);
    }

    private static Vdf ParseSection(string text, ref int pos)
    {
        var node = new Vdf();
        while (true)
        {
            var key = Next(text, ref pos);
            if (key is null or "}") return node;
            var value = Next(text, ref pos);
            if (value is null) return node;
            if (value == "{") node._sections[key[1..]] = ParseSection(text, ref pos);
            else node._values[key[1..]] = value[1..];
        }
    }

    /// <summary>Returns "{" or "}" for braces, and strings with a leading quote so the two can't be confused.</summary>
    private static string? Next(string text, ref int pos)
    {
        while (pos < text.Length)
        {
            var c = text[pos++];
            if (c is '{' or '}') return c.ToString();
            if (c == '/' && pos < text.Length && text[pos] == '/')
            {
                while (pos < text.Length && text[pos] != '\n') pos++;
                continue;
            }
            if (c != '"') continue;

            var sb = new StringBuilder("\"");
            while (pos < text.Length && text[pos] != '"')
            {
                if (text[pos] == '\\' && pos + 1 < text.Length)
                {
                    pos++;
                    sb.Append(text[pos] switch { 'n' => '\n', 't' => '\t', var other => other });
                }
                else sb.Append(text[pos]);
                pos++;
            }
            pos++;
            return sb.ToString();
        }
        return null;
    }
}
