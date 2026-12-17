using LibraryManagement.Api.Entities;

namespace LibraryManagement.Api.DTOs.Loans;

/// <summary>
/// 借阅记录响应 DTO，包含借阅标识、图书与会员摘要、借出/应还/归还日期以及实时推导的借阅状态。
/// </summary>
/// <remarks>
/// 仅用于响应输出，不参与请求校验；<c>required</c> 约束映射生成代码为必填响应字段赋值。
/// 图书标题以及会员姓名来自服务层预加载的关联实体，状态则由 <c>Loan.Status</c> 根据归还日期和应还日期实时计算，不持久化。
/// </remarks>
public record ReadLoanDto
{
    /// <summary>
    /// 借阅记录主键。
    /// </summary>
    public required int Id { get; init; }

    /// <summary>
    /// 被借阅图书的主键 Id。
    /// </summary>
    public required int BookId { get; init; }

    /// <summary>
    /// 被借阅图书的标题，映射自关联实体 <c>Book.Title</c>。
    /// </summary>
    public required string BookTitle { get; init; }

    /// <summary>
    /// 借阅会员的主键 Id。
    /// </summary>
    public required int MemberId { get; init; }

    /// <summary>
    /// 借阅会员的名字（名），映射自关联实体 <c>Member.FirstName</c>。
    /// </summary>
    public required string MemberFirstName { get; init; }

    /// <summary>
    /// 借阅会员的姓氏，映射自关联实体 <c>Member.LastName</c>。
    /// </summary>
    public required string MemberLastName { get; init; }

    /// <summary>
    /// 借出日期，仅包含日期部分。
    /// </summary>
    public required DateOnly LoanDate { get; init; }

    /// <summary>
    /// 应归还日期，仅包含日期部分。
    /// </summary>
    public required DateOnly DueDate { get; init; }

    /// <summary>
    /// 实际归还日期；尚未归还时为 <c>null</c>。
    /// </summary>
    public DateOnly? ReturnDate { get; init; }

    /// <summary>
    /// 借阅状态，由 <c>Loan.Status</c> 实时计算得出。
    /// </summary>
    /// <remarks>
    /// 取值定义见 <c>LoanStatus</c>：已归还（有归还日期）优先判定为 <c>Returned</c>；未归还且应还日期早于服务器当天为
    /// <c>Overdue</c>；其余（含应还日期等于当天）为 <c>Active</c>。该字段不在数据库中存储，也不接受请求写入。
    /// </remarks>
    public required LoanStatus Status { get; init; }
}
