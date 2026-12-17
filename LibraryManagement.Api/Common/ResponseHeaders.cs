namespace LibraryManagement.Api.Common;

/// <summary>
/// 自定义 HTTP 响应头名称常量，供分页查询在响应中返回总数与总页数。
/// </summary>
public static class ResponseHeaders
{
    /// <summary>匹配当前筛选条件的记录总数，不受分页影响。</summary>
    public const string TotalCount = "X-Total-Count";

    /// <summary>按当前 <c>PageSize</c> 计算出的总页数（向上取整）。</summary>
    public const string TotalPages = "X-Total-Pages";
}
