using System.ComponentModel.DataAnnotations;

namespace LibraryManagement.Api.DTOs.Loans;

/// <summary>
/// 创建借阅记录的请求体 DTO，对应借阅创建接口接收的 JSON 数据。
/// </summary>
/// <remarks>
/// 控制器带有 <c>[ApiController]</c>，自动执行 DataAnnotations 验证并在失败时返回 400；该 DTO 没有 FluentValidation 验证器。
/// 除特性校验外，业务规则由 <c>LoansService.CreateAsync</c> 负责：借出日期不能晚于应还日期、图书和会员必须存在、
/// 图书必须有可借库存且会员必须处于启用状态。归还日期和借阅状态不接受客户端提交。
/// </remarks>
public record CreateLoanDto
{
    /// <summary>
    /// 被借阅图书的主键 Id，必填。
    /// </summary>
    /// <remarks>
    /// 通过 JSON 请求体绑定，仅标注 <c>[Required]</c> 与 <c>required</c>，没有范围或存在性特性。
    /// 服务层会按该 Id 查询图书，不存在时返回校验错误（HTTP 400）；可借册数不足时返回 409。
    /// 成功创建后映射到 <c>Loan.BookId</c>，并扣减对应图书的可借册数。
    /// </remarks>
    [Required]
    public required int BookId { get; init; }

    /// <summary>
    /// 借阅会员的主键 Id，必填。
    /// </summary>
    /// <remarks>
    /// 通过 JSON 请求体绑定，仅标注 <c>[Required]</c> 与 <c>required</c>，没有范围或存在性特性。
    /// 服务层会查询会员，不存在时返回校验错误（HTTP 400）；会员已停用时返回 409。
    /// 成功创建后映射到 <c>Loan.MemberId</c>。
    /// </remarks>
    [Required]
    public required int MemberId { get; init; }

    /// <summary>
    /// 借出日期，必填；类型为不含时间和时区的 <c>DateOnly</c>。
    /// </summary>
    /// <remarks>
    /// 通过 JSON 请求体绑定，仅标注 <c>[Required]</c> 与 <c>required</c>，没有 DataAnnotations 日期关系校验。
    /// 服务层校验借出日期不能晚于 <c>DueDate</c>，两者允许为同一天；违反时返回校验错误（HTTP 400）。
    /// </remarks>
    [Required]
    public required DateOnly LoanDate { get; init; }

    /// <summary>
    /// 应归还日期，必填；类型为不含时间和时区的 <c>DateOnly</c>。
    /// </summary>
    /// <remarks>
    /// 通过 JSON 请求体绑定，仅标注 <c>[Required]</c> 与 <c>required</c>，没有单独的日期范围特性。
    /// 必须不早于 <c>LoanDate</c>（服务层校验，失败返回 HTTP 400）；未归还且该日期早于服务器当天时借阅状态为逾期。
    /// </remarks>
    [Required]
    public required DateOnly DueDate { get; init; }
}