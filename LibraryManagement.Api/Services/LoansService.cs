using ErrorOr;
using LibraryManagement.Api.CustomResults;
using LibraryManagement.Api.DataAccess;
using LibraryManagement.Api.DTOs.Loans;
using LibraryManagement.Api.Errors;
using LibraryManagement.Api.Extensions;
using LibraryManagement.Api.Mapping;
using LibraryManagement.Api.RequestParameters;
using LibraryManagement.Api.RequestParameters.Enums;
using LibraryManagement.Api.Services.Contracts;
using Microsoft.EntityFrameworkCore;

namespace LibraryManagement.Api.Services;

/// <summary>
/// 借阅服务实现：通过 EF Core 查询借阅及其会员、图书信息，并处理创建借阅（扣减库存）与归还（恢复库存）。
/// </summary>
/// <param name="dbContext">作用域内的数据库上下文，用于查询借阅、图书、会员并保存库存变化。</param>
/// <param name="mapper">借阅实体与读取、创建 DTO 之间的映射器。</param>
public class LoansService(
    LibraryDbContext dbContext,
    LoanMapper mapper) : ILoansService
{
    /// <summary>
    /// 按 Id 查询借阅记录，并预加载其会员与图书信息。
    /// </summary>
    /// <param name="id">借阅记录主键 Id。</param>
    /// <returns>
    /// 成功时返回包含图书标题、会员姓名和动态状态的 <see cref="ReadLoanDto"/>；
    /// 记录不存在时返回 NotFound 类型的错误（LoanNotFound）。
    /// </returns>
    /// <remarks>只读查询，不修改或保存实体；状态由 Loan.Status 依据当天日期和归还日期动态计算。</remarks>
    public async Task<ErrorOr<ReadLoanDto>> GetByIdAsync(int id)
    {
        // 预加载 Member 和 Book，DTO 映射需要图书标题和会员姓名，并据此组成完整借阅详情。
        var loan = await dbContext.Loans
            .Include(loan => loan.Member)
            .Include(loan => loan.Book)
            .FirstOrDefaultAsync(loan => loan.Id == id);

        // 借阅记录不存在时返回 NotFound（HTTP 404）。
        if (loan is null)
        {
            return LoanErrors.LoanNotFound(id);
        }

        // 映射为 ReadLoanDto；Status 根据 ReturnDate 是否为空、DueDate 是否早于今天计算（已归还/逾期/活跃）。
        return mapper.ToReadDto(loan);
    }

    /// <summary>
    /// 按筛选条件、排序和分页查询借阅记录。
    /// </summary>
    /// <param name="pagination">分页参数。</param>
    /// <param name="filteringParameters">借阅状态、图书 Id、会员 Id 筛选条件。</param>
    /// <param name="sortingParameters">排序字段（借阅日期或到期日）与方向。</param>
    /// <returns>返回带会员和图书信息的借阅分页结果，没有错误分支。</returns>
    /// <remarks>
    /// 查询先预加载 Member 与 Book，再应用过滤、排序和分页；DTO 映射在取回当前页后于内存中执行。
    /// </remarks>
    public async Task<ErrorOr<PagedResult<ReadLoanDto>>> GetAllAsync(
        PaginationParameters pagination,
        LoanFilteringParameters filteringParameters,
        SortingParameters<LoanSortBy> sortingParameters)
    {
        // Include 预加载会员与图书；ApplyFiltering 支持按借阅状态、图书和会员过滤，
        // ApplySorting 排序后由 ToPagedResult 统计总数、分页并在内存中映射为 ReadLoanDto。
        return await dbContext.Loans
            .Include(loan => loan.Member)
            .Include(loan => loan.Book)
            .ApplyFiltering(filteringParameters)
            .ApplySorting(sortingParameters)
            .ToPagedResult(
                pagination,
                loan => mapper.ToReadDto(loan));
    }

    /// <summary>
    /// 校验日期、图书库存和会员状态后创建借阅，并将图书可用册数减 1。
    /// </summary>
    /// <param name="createDto">图书 Id、会员 Id、借阅日期与到期日。</param>
    /// <returns>
    /// 成功时返回新建借阅的 <see cref="ReadLoanDto"/>（ReturnDate 为空）；
    /// 借阅日期晚于到期日返回 Validation 类型的 LoanDateAfterDueDate 错误；
    /// 图书不存在返回 Validation 类型的 BookNotFound 错误；
    /// 可用册数为 0 返回 Conflict 类型的 NoAvailableCopies 错误；
    /// 会员不存在返回 Validation 类型的 MemberNotFound 错误；
    /// 会员已停用返回 Conflict 类型的 MemberInactive 错误。
    /// </returns>
    /// <remarks>
    /// 校验顺序为日期、图书存在性、库存、会员存在性、会员启用状态。
    /// 通过后扣减已跟踪图书的 AvailableCopies、绑定图书与会员导航属性并新增借阅，
    /// 由一次 SaveChanges 在同一隐式事务内同时写入借阅行和库存更新。
    /// </remarks>
    public async Task<ErrorOr<ReadLoanDto>> CreateAsync(CreateLoanDto createDto)
    {
        // 先校验日期：借阅日期晚于到期日才拒绝，两者相等时允许创建。
        if (createDto.LoanDate > createDto.DueDate)
        {
            return LoanErrors.LoanDateAfterDueDate();
        }

        // 查询图书（默认跟踪）以校验存在性并准备扣减可用册数。
        var book = await dbContext.Books.FirstOrDefaultAsync(
            book => book.Id == createDto.BookId);

        // 图书不存在返回 Validation 类型的错误（HTTP 400），而不是 NotFound。
        if (book is null)
        {
            return LoanErrors.BookNotFound(createDto.BookId);
        }

        // 仅当可用册数等于 0 时以 Conflict（HTTP 409）拒绝，负数库存不会被该条件拦截。
        if (book.AvailableCopies == 0)
        {
            return LoanErrors.NoAvailableCopies(createDto.BookId);
        }

        // 确认会员存在，再检查其启用状态。
        var member = await dbContext.Members.FirstOrDefaultAsync(
           member => member.Id == createDto.MemberId);

        // 会员不存在返回 Validation 类型的错误（HTTP 400）。
        if (member is null)
        {
            return LoanErrors.MemberNotFound(createDto.MemberId);
        }

        // 已停用会员不允许新增借阅，返回 Conflict（HTTP 409）。
        if (!member.IsActive)
        {
            return LoanErrors.MemberInactive(createDto.MemberId);
        }

        // 映射 BookId、MemberId、LoanDate、DueDate；ReturnDate 由映射器忽略并保持 null，Id 由数据库生成。
        var loan = mapper.ToEntity(createDto);
        // 全部校验通过后扣减可用库存；Book 与新增 Loan 共用一次 SaveChanges 保存。
        book.AvailableCopies--;
        // 绑定已加载的导航属性，使返回的 DTO 能直接映射图书标题和会员姓名。
        loan.Book = book;
        loan.Member = member;

        // 新增借阅并保存；SaveChanges 会同时发出 Books.AvailableCopies 更新和借阅插入语句。
        dbContext.Loans.Add(loan);
        await dbContext.SaveChangesAsync();

        // ReturnDate 为 null，Status 按到期日相对今天计算，可能为 Active 或 Overdue。
        return mapper.ToReadDto(loan);
    }

    /// <summary>
    /// 归还指定借阅记录：记录当天为归还日期，并把对应图书的可用册数加 1。
    /// </summary>
    /// <param name="id">借阅记录主键 Id。</param>
    /// <returns>
    /// 成功时返回归还后的 <see cref="ReadLoanDto"/>（ReturnDate 为当天，Status 为 Returned）；
    /// 记录不存在返回 NotFound 类型的 LoanNotFound 错误；
    /// 记录已归还时返回 Conflict 类型的 AlreadyReturned 错误。
    /// </returns>
    /// <remarks>
    /// 使用 ReturnDate 非空判断重复归还，确保每条借阅只恢复一次库存；Book 导航属性由 Include 保证非空。
    /// 不检查借阅是否逾期，也不校验恢复后 AvailableCopies 是否超过 TotalCopies。
    /// </remarks>
    public async Task<ErrorOr<ReadLoanDto>> ReturnAsync(int id)
    {
        // 加载借阅及其会员、图书（跟踪查询），便于直接修改 ReturnDate 和 Book.AvailableCopies。
        var loan = await dbContext.Loans
            .Include(loan => loan.Member)
            .Include(loan => loan.Book)
            .FirstOrDefaultAsync(loan => loan.Id == id);

        // 借阅记录不存在时返回 NotFound（HTTP 404）。
        if (loan is null)
        {
            return LoanErrors.LoanNotFound(id);
        }

        // 已有归还日期说明该借阅已经归还，返回 Conflict（HTTP 409），避免重复回补库存。
        if (loan.ReturnDate is not null)
        {
            return LoanErrors.AlreadyReturned(id);
        }

        // 记录服务器本地当天为归还日期，并回补对应图书的可用册数（Book 由 Include 加载，故可空断言安全）。
        loan.ReturnDate = DateOnly.FromDateTime(DateTime.Today);
        loan.Book!.AvailableCopies++;

        // 一次 SaveChanges 同时更新 Loans.ReturnDate 和 Books.AvailableCopies，由 EF 变更跟踪生成更新语句。
        await dbContext.SaveChangesAsync();

        // 映射后的 DTO 中 ReturnDate 为当天，Loan.Status 随之计算为 Returned。
        return mapper.ToReadDto(loan);
    }
}
