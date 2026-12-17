using LibraryManagement.Api.Entities;
using LibraryManagement.Api.RequestParameters;
using LibraryManagement.Api.RequestParameters.Enums;

namespace LibraryManagement.Api.Extensions;

/// <summary>
/// 借阅记录查询的过滤与排序扩展方法，在数据库端表达筛选和排序条件。
/// </summary>
/// <remarks>
/// 借阅状态不是数据库列（<see cref="Loan.Status"/> 是实时计算的只读属性），因此状态筛选必须在此处
/// 用等价的 SQL 条件复现其判定规则，才能在数据库端完成过滤并让分页的总数统计保持正确。
/// 这些方法只组合表达式，不执行查询，也不会自动 Include 图书或会员导航属性。
/// </remarks>
public static class LoanQueryableExtensions
{
    /// <summary>
    /// 按图书 Id、会员 Id 与借阅状态过滤借阅记录。
    /// </summary>
    /// <param name="query">待过滤的借阅查询。</param>
    /// <param name="filteringParameters">来自查询字符串的过滤条件；为 null 的字段不参与过滤。</param>
    /// <returns>追加过滤条件后的新查询，各非空条件之间为逻辑与（AND）关系。</returns>
    /// <exception cref="ArgumentOutOfRangeException">
    /// 当 <c>LoanStatus</c> 非 null 但不是已定义的枚举值时抛出（例如模型绑定接受了未定义数值）；异常参数名为 <c>LoanStatus</c>。
    /// </exception>
    /// <remarks>
    /// 状态判定与 <see cref="Loan.Status"/> 保持一致：
    /// Returned 表示 ReturnDate 非空（即使已逾期，归还后仍算已归还）；
    /// Overdue 表示尚未归还且 DueDate 早于今天；
    /// Active 表示尚未归还且 DueDate 大于等于今天（到期日当天仍为借阅中）。
    /// “今天”由 API 进程在构造查询时按服务器本地时区的 <see cref="DateTime.Today"/> 计算，并作为参数传给数据库；
    /// 因此状态取决于应用服务器日期，而不是数据库服务器的当前时间。
    /// </remarks>
    public static IQueryable<Loan> ApplyFiltering(
        this IQueryable<Loan> query,
        LoanFilteringParameters filteringParameters)
    {
        // 按图书外键精确过滤，用于查看某本书的借阅历史。
        if (filteringParameters.BookId is not null)
        {
            query = query.Where(
                loan => loan.BookId == filteringParameters.BookId);
        }

        // 按会员外键精确过滤，用于查看某位会员的借阅历史。
        if (filteringParameters.MemberId is not null)
        {
            query = query.Where(
                loan => loan.MemberId == filteringParameters.MemberId);
        }

        // 仅在传入 loanStatus 时追加条件；switch 在表达式树构建阶段决定追加哪个 Where 谓词。
        if (filteringParameters.LoanStatus is not null)
        {
            query = filteringParameters.LoanStatus switch
            {
                // 已归还：只看 ReturnDate 是否有值，逾期与否不再影响状态。
                LoanStatus.Returned =>
                    query.Where(loan => loan.ReturnDate != null),
                // 已逾期：未归还且应还日期早于今天（严格小于，相等不算逾期）。
                LoanStatus.Overdue =>
                    query.Where(loan => loan.ReturnDate == null &&
                                        loan.DueDate < DateOnly.FromDateTime(DateTime.Today)),
                // 借阅中：未归还且应还日期不早于今天（今天到期仍属于借阅中）。
                LoanStatus.Active =>
                    query.Where(loan => loan.ReturnDate == null &&
                                        loan.DueDate >= DateOnly.FromDateTime(DateTime.Today)),
                // 未定义的枚举值（如越界数字）无法翻译为有意义的状态条件，直接抛出参数异常。
                _ => throw new ArgumentOutOfRangeException(
                    nameof(filteringParameters.LoanStatus),
                    filteringParameters.LoanStatus,
                    "Unsupported loan status.")
            };
        }

        return query;
    }

    /// <summary>
    /// 按应还日期或借出日期对借阅记录排序，并以借阅记录 Id 升序作为次序键。
    /// </summary>
    /// <param name="query">待排序的借阅查询。</param>
    /// <param name="sortingParameters">排序字段与方向；<c>SortBy</c> 为 null 或未识别的值时按 Id 升序。</param>
    /// <returns>具有确定顺序的查询，可直接分页。</returns>
    /// <remarks>
    /// <c>DueDate</c>、<c>LoanDate</c> 均按日期先后比较；主排序字段相同的记录再做 Id 升序，保证分页稳定。
    /// 默认分支固定为 Id 升序，不受 <c>SortDirection</c> 影响；状态是计算属性，不在此处参与排序。
    /// </remarks>
    public static IOrderedQueryable<Loan> ApplySorting(
        this IQueryable<Loan> query,
        SortingParameters<LoanSortBy> sortingParameters)
    {
        // 主排序由 sortBy 选择字段、由 sortDirection 选择升序或降序；未知/缺省 sortBy 回退为主键升序。
        IOrderedQueryable<Loan> orderedQuery = sortingParameters.SortBy switch
        {
            LoanSortBy.DueDate => sortingParameters.SortDirection == SortDirection.Asc ?
                query.OrderBy(loan => loan.DueDate) :
                query.OrderByDescending(loan => loan.DueDate),
            LoanSortBy.LoanDate => sortingParameters.SortDirection == SortDirection.Asc ?
                query.OrderBy(loan => loan.LoanDate) :
                query.OrderByDescending(loan => loan.LoanDate),
            _ => query.OrderBy(loan => loan.Id)
        };
        // 同一日期可能对应多条借阅，追加 Id 次序键以避免分页时顺序漂移或重复返回。
        orderedQuery = orderedQuery.ThenBy(loan => loan.Id);

        return orderedQuery;
    }
}
