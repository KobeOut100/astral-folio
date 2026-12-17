using ErrorOr;
using LibraryManagement.Api.CustomResults;
using LibraryManagement.Api.DTOs.Books;
using LibraryManagement.Api.RequestParameters;
using LibraryManagement.Api.RequestParameters.Enums;

namespace LibraryManagement.Api.Services.Contracts;

/// <summary>
/// 图书服务契约：提供图书查询（含分类与作者）、带筛选和排序的分页列表、创建、更新（联动调整库存）与删除。
/// </summary>
public interface IBooksService
{
    /// <summary>
    /// 按 Id 查询图书详情。
    /// </summary>
    /// <param name="id">图书主键 Id。</param>
    /// <returns>
    /// 成功时返回包含分类名称与作者列表（按作者 Id 升序）的 <see cref="ReadBookDto"/>；
    /// 图书不存在时返回 NotFound 类型的错误。
    /// </returns>
    /// <remarks>只读查询，不修改数据。</remarks>
    Task<ErrorOr<ReadBookDto>> GetByIdAsync(int id);

    /// <summary>
    /// 按条件筛选、排序并分页查询图书。
    /// </summary>
    /// <param name="pagination">分页参数。</param>
    /// <param name="filteringParameters">筛选条件：标题关键字、分类 Id、作者 Id，均可选。</param>
    /// <param name="sortingParameters">排序字段（书名或可用册数）与排序方向，未指定字段时默认按 Id 升序。</param>
    /// <returns>返回分页结果，每条记录均为带分类和作者信息的 <see cref="ReadBookDto"/>。</returns>
    /// <remarks>
    /// 正常业务下没有错误分支；分页元数据由控制器写入响应头，响应体仅输出当前页条目。
    /// </remarks>
    Task<ErrorOr<PagedResult<ReadBookDto>>> GetAllAsync(
        PaginationParameters pagination, 
        BookFilteringParameters filteringParameters,
        SortingParameters<BookSortBy> sortingParameters);

    /// <summary>
    /// 创建图书并初始化可借库存。
    /// </summary>
    /// <param name="createDto">书名、总册数、分类 Id 和非空的作者 Id 集合。</param>
    /// <returns>
    /// 成功时返回新建图书的 <see cref="ReadBookDto"/>，其中 AvailableCopies 等于 TotalCopies；
    /// 分类不存在或任一作者 Id 无效时返回 Validation 类型的错误。
    /// </returns>
    /// <remarks>
    /// 重复的作者 Id 按同一作者处理；书名没有唯一性约束；
    /// 标题非空、总册数非负、分类 Id 正整数、作者 Id 非空等格式校验由 DTO 数据注解在 API 层完成。
    /// </remarks>
    Task<ErrorOr<ReadBookDto>> CreateAsync(CreateBookDto createDto);

    /// <summary>
    /// 全量更新图书信息并同步调整总册数与可用册数。
    /// </summary>
    /// <param name="id">图书主键 Id。</param>
    /// <param name="updateDto">新的书名、总册数、分类 Id 与作者 Id 集合。</param>
    /// <returns>
    /// 成功时返回更新后的 <see cref="ReadBookDto"/>；
    /// 图书不存在时返回 NotFound 类型的错误；
    /// 分类不存在或作者 Id 无效时返回 Validation 类型的错误；
    /// 新总册数少于当前未归还借阅数时返回 Conflict 类型的 NotEnoughAvailableCopies 错误。
    /// </returns>
    /// <remarks>
    /// 总册数增加时可用册数同步增加相同差值；总册数减少时可用册数同步扣减相同差值，
    /// 但新总册数不得低于未归还（ReturnDate 为空，包含已逾期）的借阅数。
    /// 分类和作者关联按传入值整体替换，DTO 格式校验由 API 层完成。
    /// </remarks>
    Task<ErrorOr<ReadBookDto>> UpdateAsync(int id, UpdateBookDto updateDto);
    /// <summary>
    /// 删除没有任何借阅记录的图书。
    /// </summary>
    /// <param name="id">图书主键 Id。</param>
    /// <returns>
    /// 成功时返回 <see cref="Deleted"/>；
    /// 图书不存在时返回 NotFound 类型的错误；
    /// 存在任意借阅记录（无论是否已归还）时返回 Conflict 类型的 HasLoans 错误。
    /// </returns>
    /// <remarks>存在借阅历史时拒绝删除，不会级联删除借阅记录。</remarks>
    Task<ErrorOr<Deleted>> DeleteAsync(int id);
}
