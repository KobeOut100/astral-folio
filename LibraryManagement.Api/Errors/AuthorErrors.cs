using ErrorOr;

namespace LibraryManagement.Api.Errors;

/// <summary>
/// 作者相关的 ErrorOr 错误工厂。
/// </summary>
/// <remarks>
/// 这些错误由 <c>AuthorsService</c> 返回，控制器继承的 <c>WebApiController.Problem(Error)</c>
/// 将 NotFound 映射为 404、Conflict 映射为 409，并将描述写入 ProblemDetails 的 detail。
/// </remarks>
public static class AuthorErrors
{
    /// <summary>
    /// 指定 Id 的作者不存在：查询、更新、局部更新或删除作者时未找到记录。
    /// </summary>
    /// <param name="id">请求中指定的作者 Id。</param>
    /// <returns>类型为 <c>NotFound</c> 的错误，映射为 HTTP 404。</returns>
    public static Error AuthorNotFound(int id) =>
        Error.NotFound(
                description: $"An author with Id {id} has not been found.");

    /// <summary>
    /// 作者仍关联有图书，禁止删除：删除前检查到作者的作品集合非空。
    /// </summary>
    /// <param name="id">尝试删除的作者 Id。</param>
    /// <returns>类型为 <c>Conflict</c> 的错误，映射为 HTTP 409，提示先移除或重新分配其图书。</returns>
    public static Error AuthorHasBooks(int id) =>
        Error.Conflict(
                description: $"Cannot delete the author with Id {id}, " +
                             $"because they have books assigned. " +
                             $"Please remove or reassign the books first.");
}
