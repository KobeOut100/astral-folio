using ErrorOr;

namespace LibraryManagement.Api.Errors;

/// <summary>
/// 图书相关的 ErrorOr 错误工厂。
/// </summary>
/// <remarks>
/// 这些错误由 <c>BooksService</c> 返回，控制器继承的 <c>WebApiController.Problem(Error)</c>
/// 按类型映射：Validation → 400、NotFound → 404、Conflict → 409。
/// 注意“引用的分类/作者不存在”属于请求数据校验失败（400），而非资源本身不存在（404）。
/// </remarks>
public static class BookErrors
{
    /// <summary>
    /// 创建或更新图书时指定的分类不存在：请求体中的 CategoryId 未匹配到任何分类。
    /// </summary>
    /// <param name="id">请求中提供的分类 Id。</param>
    /// <returns>类型为 <c>Validation</c> 的错误，映射为 HTTP 400。</returns>
    public static Error CategoryNotFound(int id) =>
        Error.Validation(
                description: $"Category with Id {id} does not exist.");

    /// <summary>
    /// 创建或更新图书时，AuthorIds 去重后至少有一个 Id 未匹配到作者。
    /// </summary>
    /// <returns>类型为 <c>Validation</c> 的错误，映射为 HTTP 400。</returns>
    public static Error AuthorsNotFound() =>
        Error.Validation(
                description: "One or more of the provided author ids is not valid.");

    /// <summary>
    /// 指定 Id 的图书不存在：查询、更新或删除图书时未找到记录。
    /// </summary>
    /// <param name="id">请求中指定的图书 Id。</param>
    /// <returns>类型为 <c>NotFound</c> 的错误，映射为 HTTP 404。</returns>
    public static Error BookNotFound(int id) =>
        Error.NotFound(
                description: $"A book with Id {id} has not been found.");

    /// <summary>
    /// 图书仍存在借阅记录，禁止删除：删除前检测到任意 Loans 行引用了该书（包括已归还记录）。
    /// </summary>
    /// <param name="id">尝试删除的图书 Id。</param>
    /// <returns>类型为 <c>Conflict</c> 的错误，映射为 HTTP 409。</returns>
    public static Error HasLoans(int id) =>
        Error.Conflict(
                description: $"A book with Id {id} cannot be deleted, because " +
                             $"it has loans associated with it.");

    /// <summary>
    /// 缩减馆藏总册数时，新总数低于该书当前未归还的借阅数量，无法保证可借册数不为负。
    /// </summary>
    /// <param name="id">正在调整馆藏数量的图书 Id（错误描述中称为 TotalCopies 调整失败）。</param>
    /// <returns>类型为 <c>Conflict</c> 的错误，映射为 HTTP 409。</returns>
    /// <remarks>方法名含有 AvailableCopies，但实际触发条件是 newTotalCopies &lt; 未归还借阅数。</remarks>
    public static Error NotEnoughAvailableCopies(int id) =>
        Error.Conflict(
                description: $"A book with Id {id} cannot have TotalCopies " +
                             $"reduced below the number of currently active loans.");
}
