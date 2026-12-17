using ErrorOr;

namespace LibraryManagement.Api.Errors;

/// <summary>
/// 借阅相关的 ErrorOr 错误工厂。
/// </summary>
/// <remarks>
/// 这些错误由 <c>LoansService</c> 返回，控制器继承的 <c>WebApiController.Problem(Error)</c>
/// 按类型映射：Validation → 400、NotFound → 404、Conflict → 409，并将描述写入 ProblemDetails 的 detail。
/// </remarks>
public static class LoanErrors
{
    /// <summary>
    /// 指定 Id 的借阅记录不存在：查询单条借阅或归还操作时未找到记录。
    /// </summary>
    /// <param name="id">请求中指定的借阅记录 Id。</param>
    /// <returns>类型为 <c>NotFound</c> 的错误，映射为 HTTP 404。</returns>
    public static Error LoanNotFound(int id) =>
        Error.NotFound(
                description: $"A loan with Id {id} has not been found.");

    /// <summary>
    /// 借阅记录已归还，禁止重复归还：归还操作检查到 ReturnDate 已有值。
    /// </summary>
    /// <param name="id">尝试归还的借阅记录 Id。</param>
    /// <returns>类型为 <c>Conflict</c> 的错误，映射为 HTTP 409。</returns>
    public static Error AlreadyReturned(int id) =>
        Error.Conflict(
                description: $"A loan with Id {id} has already been returned.");

    /// <summary>
    /// 创建借阅时指定的会员不存在：MemberId 未匹配到任何会员记录。
    /// </summary>
    /// <param name="memberId">请求体中提供的会员 Id。</param>
    /// <returns>类型为 <c>Validation</c> 的错误，映射为 HTTP 400。</returns>
    public static Error MemberNotFound(int memberId) =>
        Error.Validation(
                description: $"A member with Id {memberId} has not been found.");

    /// <summary>
    /// 会员存在但已停用（IsActive 为 false），不允许再借出新书。
    /// </summary>
    /// <param name="memberId">请求体中提供的会员 Id。</param>
    /// <returns>类型为 <c>Conflict</c> 的错误，映射为 HTTP 409。</returns>
    public static Error MemberInactive(int memberId) =>
        Error.Conflict(
                description: $"A member with Id {memberId} is inactive.");

    /// <summary>
    /// 创建借阅时指定的图书不存在：BookId 未匹配到任何图书记录。
    /// </summary>
    /// <param name="bookId">请求体中提供的图书 Id。</param>
    /// <returns>类型为 <c>Validation</c> 的错误，映射为 HTTP 400。</returns>
    public static Error BookNotFound(int bookId) =>
        Error.Validation(
                description: $"A book with Id {bookId} has not been found.");

    /// <summary>
    /// 图书当前可借册数为 0，无法创建新的借阅记录。
    /// </summary>
    /// <param name="bookId">请求体中提供的图书 Id。</param>
    /// <returns>类型为 <c>Conflict</c> 的错误，映射为 HTTP 409。</returns>
    public static Error NoAvailableCopies(int bookId) =>
        Error.Conflict(
                description: $"A book with Id {bookId} has no available copies.");

    /// <summary>
    /// 借出日期晚于应还日期，借阅时间范围非法（两者相等仍被允许）。
    /// </summary>
    /// <returns>类型为 <c>Validation</c> 的错误，映射为 HTTP 400。</returns>
    public static Error LoanDateAfterDueDate() =>
        Error.Validation(
                description: $"Due date must be after loan date.");
}