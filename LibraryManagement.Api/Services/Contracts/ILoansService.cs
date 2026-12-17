using ErrorOr;
using LibraryManagement.Api.CustomResults;
using LibraryManagement.Api.DTOs.Loans;
using LibraryManagement.Api.RequestParameters;
using LibraryManagement.Api.RequestParameters.Enums;

namespace LibraryManagement.Api.Services.Contracts;

/// <summary>
/// 借阅服务契约：提供借阅记录查询、筛选排序分页、创建借阅（扣减库存）与归还（恢复库存）。
/// </summary>
public interface ILoansService
{
    /// <summary>
    /// 按 Id 查询借阅记录详情。
    /// </summary>
    /// <param name="id">借阅记录主键 Id。</param>
    /// <returns>
    /// 成功时返回包含图书标题、会员姓名和动态状态的 <see cref="ReadLoanDto"/>；
    /// 记录不存在时返回 NotFound 类型的错误。
    /// </returns>
    /// <remarks>
    /// 只读查询；Status 按 ReturnDate 是否为空以及 DueDate 相对服务器当天日期计算
    /// （已归还、逾期或活跃）。
    /// </remarks>
    Task<ErrorOr<ReadLoanDto>> GetByIdAsync(int id);

    /// <summary>
    /// 按条件筛选、排序并分页查询借阅记录。
    /// </summary>
    /// <param name="pagination">分页参数。</param>
    /// <param name="filteringParameters">筛选条件：借阅状态、图书 Id、会员 Id，均可选。</param>
    /// <param name="sortingParameters">排序字段（借阅日期或到期日）与排序方向，未指定字段时默认按 Id 升序。</param>
    /// <returns>返回分页结果，每条记录均为带图书与会员信息的 <see cref="ReadLoanDto"/>。</returns>
    /// <remarks>
    /// 正常业务下没有错误分支；状态筛选和 DTO 状态计算均以服务器当天日期为准，
    /// 分页元数据由控制器写入响应头。
    /// </remarks>
    Task<ErrorOr<PagedResult<ReadLoanDto>>> GetAllAsync(
        PaginationParameters pagination,
        LoanFilteringParameters filteringParameters,
        SortingParameters<LoanSortBy> sortingParameters);

    /// <summary>
    /// 为启用状态的会员创建借阅并扣减图书可用库存。
    /// </summary>
    /// <param name="createDto">图书 Id、会员 Id、借阅日期和到期日。</param>
    /// <returns>
    /// 成功时返回新建借阅的 <see cref="ReadLoanDto"/>（ReturnDate 为空）；
    /// 借阅日期晚于到期日、图书不存在或会员不存在时返回 Validation 类型的错误；
    /// 图书没有可用册数或会员已停用时返回 Conflict 类型的错误。
    /// </returns>
    /// <remarks>
    /// 校验按日期、图书、库存、会员、会员启用状态的顺序进行，命中首个失败即返回。
    /// 成功后对应图书的 AvailableCopies 减 1，且新借阅与库存变化需一并持久化。
    /// 借阅日期等于到期日时允许创建。
    /// </remarks>
    Task<ErrorOr<ReadLoanDto>> CreateAsync(CreateLoanDto createDto);

    /// <summary>
    /// 归还指定的未归还借阅并恢复对应图书的可用册数。
    /// </summary>
    /// <param name="id">借阅记录主键 Id。</param>
    /// <returns>
    /// 成功时返回归还后的 <see cref="ReadLoanDto"/>（ReturnDate 为服务器当天，Status 为 Returned）；
    /// 记录不存在时返回 NotFound 类型的错误；
    /// 记录已经归还（ReturnDate 非空）时返回 Conflict 类型的 AlreadyReturned 错误。
    /// </returns>
    /// <remarks>
    /// 每条借阅只能成功归还一次：重复归还返回冲突，不会再次增加库存。
    /// 归还时把 ReturnDate 设为服务器当天日期，并将对应图书的 AvailableCopies 加 1，
    /// 使可用册数与未归还借阅数保持同步。
    /// </remarks>
    Task<ErrorOr<ReadLoanDto>> ReturnAsync(int id);
}