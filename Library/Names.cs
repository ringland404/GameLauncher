using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace GameLauncher.Library;

/// <summary>Turns folder names into readable titles, and titles into something easy to search.</summary>
public static partial class Names
{
    /// <summary>"Tavern.Keeper.v0.75.8" becomes "Tavern Keeper".</summary>
    public static string FromFolder(string folderName)
    {
        var name = Version().Replace(folderName, "");
        name = Extras().Replace(name, "");
        if (!name.Contains(' ')) name = name.Replace('.', ' ').Replace('_', ' ');
        name = Spaces().Replace(name, " ").Trim(' ', '-', '.', '_');
        return name.Length > 0 ? name : folderName;
    }

    /// <summary>Lowercase letters and digits only, without accents, so "stalker" finds "S.T.A.L.K.E.R. 2".</summary>
    public static string SearchKey(string text)
    {
        var sb = new StringBuilder(text.Length);
        foreach (var c in text.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
            if (char.IsLetterOrDigit(c)) sb.Append(char.ToLowerInvariant(c));
        }
        return sb.ToString();
    }

    /// <summary>A version number and everything after it.</summary>
    [GeneratedRegex(@"[\s._-]+(v\d+([._]\w+)*|build[\s._-]?\d+)\b.*$", RegexOptions.IgnoreCase)]
    private static partial Regex Version();

    [GeneratedRegex(@"[\s._-]+(all[\s._-]dlcs?|incl[\s._-].*)$", RegexOptions.IgnoreCase)]
    private static partial Regex Extras();

    [GeneratedRegex(@"\s{2,}")]
    private static partial Regex Spaces();
}
