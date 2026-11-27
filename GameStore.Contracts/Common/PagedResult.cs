namespace GameStore.Contracts.Common;

/// <summary>Стандартная страница результатов — чтобы каталог не отдавался целиком.</summary>
public sealed class PagedResult<T>
{
    public IReadOnlyList<T> Items { get; init; } = Array.Empty<T>();

    public int Page { get; init; }

    public int PageSize { get; init; }

    public int TotalCount { get; init; }

    public int TotalPages => PageSize <= 0 ? 0 : (int)Math.Ceiling(TotalCount / (double)PageSize);

    public bool HasNextPage => Page < TotalPages;

    public static PagedResult<T> Empty(int page, int pageSize) => new()
    {
        Items = Array.Empty<T>(),
        Page = page,
        PageSize = pageSize,
        TotalCount = 0
    };
}

/// <summary>Единый формат ошибки API (совместим с ProblemDetails).</summary>
public sealed class ApiError
{
    public string? Code { get; init; }

    public string Message { get; init; } = string.Empty;

    /// <summary>Ошибки валидации по полям: имя поля — список сообщений.</summary>
    public IReadOnlyDictionary<string, string[]>? Errors { get; init; }
}
