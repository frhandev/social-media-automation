namespace SocialFlow.Application.Common.DTOs;

public sealed class PagedResponse<T>
{
    public IReadOnlyList<T> Items { get; }

    public int Page { get; }

    public int PageSize { get; }

    public int TotalItems { get; }

    public int TotalPages =>
        TotalItems / PageSize +
        (TotalItems % PageSize == 0 ? 0 : 1);

    public PagedResponse(
        IReadOnlyList<T> items,
        int page,
        int pageSize,
        int totalItems)
    {
        ArgumentNullException.ThrowIfNull(items);

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(page);

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(pageSize);

        ArgumentOutOfRangeException.ThrowIfNegative(totalItems);

        Items = items;
        Page = page;
        PageSize = pageSize;
        TotalItems = totalItems;
    }
}