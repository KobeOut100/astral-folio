using Microsoft.AspNetCore.Http.HttpResults;

namespace LibraryManagement.Api.Errors;

/// <summary>
/// 分类端点的错误响应工厂，直接构造带 HTTP 状态码与 detail 的 <see cref="ProblemHttpResult"/>。
/// </summary>
/// <remarks>
/// 与使用 ErrorOr 的服务不同，分类端点直接在 <c>CategoriesEndpoints</c> 中返回这些结果，
/// 由 ASP.NET Core 以 <c>application/problem+json</c> 写出 RFC 7807 ProblemDetails。
/// </remarks>
public static class CategoryErrors
{
    /// <summary>
    /// 指定 Id 的分类不存在：查询分类、查询分类下图书、更新或删除分类时未找到记录。
    /// </summary>
    /// <param name="id">请求中指定的分类 Id。</param>
    /// <returns>HTTP 404 的 ProblemDetails 结果。</returns>
    public static ProblemHttpResult NotFound(int id) =>
        TypedResults.Problem(
                detail: $"A category with Id {id} has not been found.",
                statusCode: StatusCodes.Status404NotFound);

    /// <summary>
    /// 分类名称已被占用：创建时已存在同名分类，或更新时与其他分类重名。
    /// </summary>
    /// <param name="name">请求中提供的分类名称。</param>
    /// <returns>HTTP 409 的 ProblemDetails 结果，表示与现有资源冲突。</returns>
    /// <remarks>重名判断使用数据库中的精确相等比较（区分大小写），且数据库层没有唯一索引兜底。</remarks>
    public static ProblemHttpResult NameAlreadyTaken(string name) =>
        TypedResults.Problem(
            detail: $"A category with Name {name} already exists.",
            statusCode: StatusCodes.Status409Conflict);

    /// <summary>
    /// 分类仍被图书引用，禁止删除：删除前检查到任意图书的 CategoryId 等于该分类 Id。
    /// </summary>
    /// <param name="id">尝试删除的分类 Id。</param>
    /// <returns>HTTP 409 的 ProblemDetails 结果，提示先移除或重新分配图书。</returns>
    public static ProblemHttpResult HasBooksAssigned(int id) =>
        TypedResults.Problem(
                detail: $"Cannot delete the category with Id {id}, " +
                        $"because it has books assigned. " +
                        $"Please remove or reassign the books first.",
                statusCode: StatusCodes.Status409Conflict);
}