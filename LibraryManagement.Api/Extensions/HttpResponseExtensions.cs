using LibraryManagement.Api.Common;
using LibraryManagement.Api.CustomResults;

namespace LibraryManagement.Api.Extensions;

/// <summary>
/// 向 HTTP 响应追加分页元数据的扩展方法，对应响应头 <c>X-Total-Count</c> 与 <c>X-Total-Pages</c>。
/// </summary>
/// <remarks>
/// 作者、图书、借阅控制器以及分类、会员的 Minimal API 端点在返回当前页数据前调用这些方法，
/// 使客户端无需解析响应体即可获知过滤后的总条数、总页数并构造分页导航。
/// 响应体仍然只是当前页的 DTO 列表；这些方法只写响应头，不改变状态码或正文。
/// </remarks>
public static class HttpResponseExtensions
{
    /// <summary>
    /// 从分页结果对象读取总数与总页数，并写入当前响应的分页响应头。
    /// </summary>
    /// <typeparam name="T">分页结果中元素（DTO）的类型。</typeparam>
    /// <param name="response">当前 HTTP 响应。</param>
    /// <param name="pagedResult">包含 <c>TotalCount</c> 与 <c>TotalPages</c> 的分页查询结果。</param>
    /// <remarks>须在响应开始发送之前调用，否则 <see cref="HttpResponse.Headers"/> 会因响应已开始而抛出异常。</remarks>
    public static void AppendPaginationHeaders<T>(
        this HttpResponse response,
        PagedResult<T> pagedResult)
    {
        // 直接委托给数值重载，避免在扩展方法内部再次按扩展方法语法书写。
        AppendPaginationHeaders(response, pagedResult.TotalCount, pagedResult.TotalPages);
    }

    /// <summary>
    /// 将指定的总条数与总页数写入当前响应的分页响应头。
    /// </summary>
    /// <param name="response">当前 HTTP 响应。</param>
    /// <param name="totalCount">过滤后的记录总数（不受当前页大小影响）。</param>
    /// <param name="totalPages">按页大小向上取整得到的总页数；总数为 0 时为 0。</param>
    /// <remarks>
    /// 使用 <see cref="ResponseHeaders"/> 中定义的常量名并以数值的十进制字符串写入；
    /// <c>Append</c> 会保留同名头的已有值，因此同一响应重复调用会产生多值响应头。
    /// 本方法必须在响应开始写出前调用，否则会因响应头已发送而抛出异常。
    /// </remarks>
    public static void AppendPaginationHeaders(
        this HttpResponse response,
        int totalCount, 
        int totalPages)
    {
        // 响应头名集中定义为常量，避免调用方与读取方拼写不一致。
        response.Headers.Append(ResponseHeaders.TotalCount, totalCount.ToString());
        response.Headers.Append(ResponseHeaders.TotalPages, totalPages.ToString());
    }
}
