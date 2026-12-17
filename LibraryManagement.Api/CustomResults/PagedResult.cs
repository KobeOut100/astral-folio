using LibraryManagement.Api.RequestParameters;

namespace LibraryManagement.Api.CustomResults;

/// <summary>
/// 通用分页结果包装：保存当前页数据、匹配总数以及本次查询使用的分页参数。
/// </summary>
/// <typeparam name="T">当前页元素的类型（通常是读模型 DTO）。</typeparam>
/// <param name="Items">当前页的元素集合，可能为空。</param>
/// <param name="TotalCount">应用筛选后、分页前的记录总数。</param>
/// <param name="PaginationParameters">本次查询生效的分页参数（已归一化）。</param>
public record PagedResult<T>(
    List<T> Items,
    int TotalCount,
    PaginationParameters PaginationParameters)
{
    /// <summary>
    /// 按 <see cref="TotalCount"/> 与 <see cref="PaginationParameters"/>.PageSize 计算的总页数。
    /// </summary>
    /// <remarks>
    /// 使用浮点除法后向上取整：总数为 0 时为 0 页，可被页大小整除时不多算一页。
    /// <see cref="PaginationParameters.PageSize"/> 的 setter 保证取值不小于 1，因此不会除以零。
    /// 该值只依赖总数与页大小，与当前页实际返回的 <see cref="Items"/> 数量无关。
    /// </remarks>
    public int TotalPages => 
        (int) Math.Ceiling((double) TotalCount / PaginationParameters.PageSize);

}
