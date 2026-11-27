using Microsoft.EntityFrameworkCore;

namespace ContractWatch.Application.Common;

public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount)
{
    public int TotalPages => (int)Math.Ceiling(TotalCount / (double)PageSize);
}

public static class Paging
{
    public const int DefaultPageSize = 20;
    public const int MaxPageSize = 100;

    public static (int Page, int PageSize) Validate(int? page, int? pageSize, ValidationErrors errors)
    {
        var resolvedPage = page ?? 1;
        var resolvedSize = pageSize ?? DefaultPageSize;

        if (resolvedPage < 1)
        {
            errors.Add("page", "Must be 1 or greater.");
        }

        errors.Range("pageSize", resolvedSize, 1, MaxPageSize);
        return (resolvedPage, resolvedSize);
    }

    /// <summary>Counts and fetches one page. The query must already be ordered deterministically.</summary>
    public static async Task<(int TotalCount, List<T> Items)> ToPageAsync<T>(
        this IQueryable<T> query, int page, int pageSize, CancellationToken cancellationToken)
    {
        var total = await query.CountAsync(cancellationToken);
        var items = await query.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        return (total, items);
    }
}

internal static class LikePattern
{
    public const string EscapeCharacter = "\\";

    /// <summary>A LIKE pattern matching values that contain <paramref name="term"/> literally.</summary>
    public static string Contains(string term) =>
        "%" + term.Trim().Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";
}
