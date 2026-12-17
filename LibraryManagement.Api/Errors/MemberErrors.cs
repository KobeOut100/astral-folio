using Microsoft.AspNetCore.Http.HttpResults;

namespace LibraryManagement.Api.Errors;

/// <summary>
/// 会员端点的错误响应工厂，直接构造带 HTTP 状态码与 detail 的 <see cref="ProblemHttpResult"/>。
/// </summary>
/// <remarks>
/// 供 <c>MembersEndpoints</c> 直接返回，由框架以 <c>application/problem+json</c> 写出 RFC 7807 ProblemDetails。
/// </remarks>
public static class MemberErrors
{
    /// <summary>
    /// 指定 Id 的会员不存在：查询、更新、停用、恢复或查询借阅记录时未找到会员。
    /// </summary>
    /// <param name="id">请求中指定的会员 Id。</param>
    /// <returns>HTTP 404 的 ProblemDetails 结果。</returns>
    public static ProblemHttpResult NotFound(int id) =>
        TypedResults.Problem(
            detail: $"A member with Id {id} has not been found.",
            statusCode: StatusCodes.Status404NotFound);

    /// <summary>
    /// 会员仍有未归还的借阅，禁止停用（删除端点实际执行停用）。
    /// </summary>
    /// <param name="id">尝试停用的会员 Id。</param>
    /// <returns>HTTP 409 的 ProblemDetails 结果。</returns>
    /// <remarks>触发条件为存在属于该会员且 ReturnDate 为 null 的借阅记录；已归还记录不阻止停用。</remarks>
    public static ProblemHttpResult HasActiveLoans(int id) =>
        TypedResults.Problem(
                detail: $"A member with Id {id} cannot be deactivated because " +
                        $"they have active loans.",
                statusCode: StatusCodes.Status409Conflict);

    /// <summary>
    /// 当前登录用户无权查看目标会员的借阅记录：既非馆员，也不是该会员绑定的用户本人。
    /// </summary>
    /// <returns>HTTP 403 的 ProblemDetails 结果。</returns>
    public static ProblemHttpResult Forbidden() =>
        TypedResults.Problem(
                detail: "The current user is not allowed to access this resource.",
                statusCode: StatusCodes.Status403Forbidden);
}
