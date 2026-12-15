using System.Globalization;
using System.Text;

namespace ProductService.Api.Services;

/// <summary>
/// URL-safe slug generation shared by products and categories.
/// </summary>
public static class SlugGenerator
{
    public static string Create(string value, int maxLength = 140)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);

        var normalized = value.Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(normalized.Length);
        var lastWasSeparator = false;

        foreach (var character in normalized)
        {
            var category = CharUnicodeInfo.GetUnicodeCategory(character);

            if (category == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            if (char.IsLetterOrDigit(character))
            {
                builder.Append(char.ToLowerInvariant(character));
                lastWasSeparator = false;
            }
            else if (!lastWasSeparator && builder.Length > 0)
            {
                builder.Append('-');
                lastWasSeparator = true;
            }
        }

        var slug = builder.ToString().Trim('-');

        if (slug.Length == 0)
        {
            slug = "item";
        }

        return slug.Length <= maxLength ? slug : slug[..maxLength].Trim('-');
    }

    /// <summary>
    /// Returns <paramref name="baseSlug"/> or a numeric suffix that is not in
    /// <paramref name="taken"/> and is at most <paramref name="maxLength"/> characters.
    /// </summary>
    public static string MakeUnique(
        string baseSlug,
        ISet<string> taken,
        int maxLength = 140)
    {
        if (!taken.Contains(baseSlug))
        {
            return baseSlug;
        }

        for (var suffix = 2; suffix < 10_000; suffix++)
        {
            var suffixText = $"-{suffix}";
            var trimmed = baseSlug.Length + suffixText.Length <= maxLength
                ? baseSlug
                : baseSlug[..(maxLength - suffixText.Length)].Trim('-');

            var candidate = $"{trimmed}{suffixText}";

            if (!taken.Contains(candidate))
            {
                return candidate;
            }
        }

        return $"{Guid.NewGuid():N}"[..maxLength];
    }
}
