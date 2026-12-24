using System.Globalization;
using System.Text;

namespace ZonarHub.Application.Common.Text;

/// <summary>The comparison form of free text for searches that ignore case and accents.</summary>
public static class TextFolding
{
    /// <summary>Lowercase text without diacritics (<c>José</c> → <c>jose</c>), trimmed; null for blank input.</summary>
    public static string? Fold(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        var decomposed = value.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var folded = new StringBuilder(decomposed.Length);
        foreach (var character in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(character) != UnicodeCategory.NonSpacingMark)
                folded.Append(character);
        }

        return folded.ToString().Normalize(NormalizationForm.FormC);
    }
}
