using CodigoActivo.Application.Abstractions.Querying;
using Microsoft.EntityFrameworkCore;

namespace CodigoActivo.Infrastructure.Database;

/// <summary>
/// Executes read-only Entity Framework queries and materializes their results.
/// </summary>
public sealed class QueryExecutor : IQueryExecutor
{
    /// <summary>
    /// Loads the page first and counts the query only when the page cannot tell the total: a
    /// page that holds some items but fewer than <paramref name="pageSize"/> is the last one,
    /// and an empty first page means there is nothing, so most lists, which fit in one page,
    /// take one round trip instead of two.
    /// </summary>
    /// <inheritdoc />
    public async Task<PagedResult<T>> ToPagedAsync<T>(
        IQueryable<T> source,
        int page,
        int pageSize,
        CancellationToken ct = default
    )
    {
        var skip = (page - 1L) * pageSize;
        if (skip > int.MaxValue)
        {
            return new PagedResult<T>([], await source.CountAsync(ct), page, pageSize);
        }

        var items = await source.Skip((int)skip).Take(pageSize).ToListAsync(ct);
        var total =
            items.Count < pageSize && (items.Count > 0 || skip is 0)
                ? (int)skip + items.Count
                : await source.CountAsync(ct);
        return new PagedResult<T>(items, total, page, pageSize);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<T>> ToListAsync<T>(
        IQueryable<T> source,
        CancellationToken ct = default
    )
    {
        return await source.ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task<T?> FirstOrDefaultAsync<T>(
        IQueryable<T> source,
        CancellationToken ct = default
    )
    {
        return await source.FirstOrDefaultAsync(ct);
    }

    /// <inheritdoc />
    public async Task<bool> AnyAsync<T>(IQueryable<T> source, CancellationToken ct = default)
    {
        return await source.AnyAsync(ct);
    }
}
