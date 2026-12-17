using LibraryManagement.Api.Entities;
using Microsoft.AspNetCore.Mvc;

namespace LibraryManagement.Api.RequestParameters;

// 借阅状态不是数据库列，LoanStatus 过滤值需在 LoanQueryableExtensions 中翻译为等价日期/归还条件。
/// <summary>
/// 借阅记录列表查询的过滤参数，从查询字符串绑定，三个条件均为可选。
/// </summary>
/// <remarks>
/// 各非 <c>null</c> 条件在 <c>LoanQueryableExtensions.ApplyFiltering</c> 中以逻辑与（AND）组合。
/// 该类型没有 DataAnnotations 或 FluentValidation 校验；查询字符串无法转换为枚举或整数时，
/// 由控制器的 <c>[ApiController]</c> 模型验证返回 400。若传入能解析为未定义数值的 <c>loanStatus</c>，
/// 模型绑定可以成功，但查询扩展会抛出 <c>ArgumentOutOfRangeException</c>。
/// </remarks>
public record LoanFilteringParameters(
     /// <summary>
     /// 借阅状态过滤条件，对应查询参数 <c>loanStatus</c>；为 <c>null</c> 时不按状态过滤。
     /// </summary>
     /// <remarks>
     /// 可取定义为 <c>Active</c>、<c>Returned</c>、<c>Overdue</c>。非空时按与 <c>Loan.Status</c> 一致的规则在数据库端过滤：
     /// <c>Returned</c> 要求归还日期非空；<c>Overdue</c> 要求未归还且应还日期早于 API 服务器当天；
     /// <c>Active</c> 要求未归还且应还日期不早于当天（当天到期仍为借阅中）。
     /// </remarks>
     [property: FromQuery(Name = "loanStatus")] LoanStatus? LoanStatus,
     /// <summary>
     /// 图书主键过滤条件，对应查询参数 <c>bookId</c>；为 <c>null</c> 时不按图书过滤。
     /// </summary>
     /// <remarks>
     /// 非 <c>null</c> 时要求 <c>Loan.BookId</c> 精确相等；没有范围或存在性校验，不存在的图书会得到空结果。
     /// </remarks>
     [property: FromQuery(Name = "bookId")] int? BookId,
     /// <summary>
     /// 会员主键过滤条件，对应查询参数 <c>memberId</c>；为 <c>null</c> 时不按会员过滤。
     /// </summary>
     /// <remarks>
     /// 非 <c>null</c> 时要求 <c>Loan.MemberId</c> 精确相等；没有范围或存在性校验，不存在的会员会得到空结果。
     /// </remarks>
     [property: FromQuery(Name = "memberId")] int? MemberId);
