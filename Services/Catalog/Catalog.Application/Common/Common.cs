using System.Text;

namespace Catalog.Application.Common;

public sealed class NotFoundException(string entity, object key) : Exception($"{entity} '{key}' was not found.");
public sealed class ConflictException(string message) : Exception(message);
public sealed class InsufficientStockException(Guid productId, int requested)
    : Exception($"Insufficient stock for product '{productId}' (requested {requested}).");

public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, long TotalCount)
{
    public int TotalPages => PageSize == 0 ? 0 : (int)Math.Ceiling(TotalCount / (double)PageSize);
    public bool HasNext => Page < TotalPages;
    public PagedResult<TOut> Map<TOut>(Func<T, TOut> map) => new(Items.Select(map).ToList(), Page, PageSize, TotalCount);
}

public static class Slugifier
{
    private static readonly Dictionary<char, string> Map = new()
    {
        ['а']="a",['б']="b",['в']="v",['г']="h",['ґ']="g",['д']="d",['е']="e",['є']="ie",['ж']="zh",['з']="z",
        ['и']="y",['і']="i",['ї']="i",['й']="i",['к']="k",['л']="l",['м']="m",['н']="n",['о']="o",['п']="p",
        ['р']="r",['с']="s",['т']="t",['у']="u",['ф']="f",['х']="kh",['ц']="ts",['ч']="ch",['ш']="sh",
        ['щ']="shch",['ь']="",['ю']="iu",['я']="ia",['ы']="y",['э']="e",['ъ']="",['ё']="e"
    };

    public static string Slugify(string input)
    {
        var sb = new StringBuilder();
        foreach (var ch in input.Trim().ToLowerInvariant())
        {
            if (Map.TryGetValue(ch, out var tr)) sb.Append(tr);
            else if (char.IsAsciiLetterOrDigit(ch)) sb.Append(ch);
            else sb.Append('-');
        }
        var slug = System.Text.RegularExpressions.Regex.Replace(sb.ToString(), "-{2,}", "-").Trim('-');
        if (slug.Length > 80) slug = slug[..80].TrimEnd('-');
        return slug.Length == 0 ? "item" : slug;
    }
}
