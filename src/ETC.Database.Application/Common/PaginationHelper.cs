namespace ETC.Database.Application.Common;

/// <summary>Provides bounded pagination normalization shared by query handlers.</summary>
public static class PaginationHelper
{
    public const int DefaultPage = 1;
    public const int DefaultPageSize = 50;
    public const int MaxPageSize = 200;

    public static (int Page, int PageSize) Normalize(int page, int pageSize, int maxPageSize = MaxPageSize) =>
        (Math.Max(DefaultPage, page), Math.Clamp(pageSize, 1, maxPageSize));
}
