using LibraryManagement.Api.CustomResults;
using LibraryManagement.Api.RequestParameters;
using Microsoft.EntityFrameworkCore;

namespace LibraryManagement.Api.Extensions;

/// <summary>
/// 面向已排序 EF Core 查询的分页扩展方法，一次完成总数统计、当前页读取与 DTO 映射。
/// </summary>
public static class QueryableExtensions
{
    /// <summary>
    /// 对已排序的实体查询执行分页，并将当前页记录映射为读模型 DTO。
    /// </summary>
    /// <typeparam name="TEntity">受 EF Core 跟踪的实体类型（如 Book、Loan）。</typeparam>
    /// <typeparam name="TReadDto">返回给客户端的读模型类型（DTO）。</typeparam>
    /// <param name="query">已通过过滤并排好序的查询；参数类型为 <see cref="IOrderedQueryable{TEntity}"/>，在编译期要求先调用 ApplySorting。</param>
    /// <param name="pagination">页参数；<c>PageNumber</c> 已归一为不小于 1，<c>PageSize</c> 已被钳制在 1 到 50。</param>
    /// <param name="mappingFunction">在内存中把单个实体转换为 DTO 的委托（通常为 Mapperly 生成的映射方法）。</param>
    /// <returns>
    /// 分页结果：<c>Items</c> 为当前页的 DTO 列表，<c>TotalCount</c> 为过滤后的总记录数，
    /// <c>PaginationParameters</c> 为本次使用的分页参数。
    /// </returns>
    /// <remarks>
    /// 执行两次数据库查询：第一次对过滤后的查询执行 COUNT 统计总数，第二次带 Skip/Take 读取当前页实体。
    /// 未开启显式事务，两次查询之间若发生并发写入，总数与当前页条目可能存在短暂不一致。
    /// 页码超过末页时仍返回真实总数，而 <c>Items</c> 为空列表。
    /// 读取实体使用默认跟踪行为（未调用 AsNoTracking），随后在内存中执行映射，因此映射函数可安全访问
    /// Include 加载的导航属性，也不会被要求翻译成 SQL；同时 <c>mappingFunction</c> 对当前页每条记录调用一次，不应有副作用。
    /// 偏移量按 32 位整数计算；由于 <c>PageNumber</c> 没有上限，极大的页码会使乘法溢出，调用方应传入合理页码。
    /// </remarks>
    public static async Task<PagedResult<TReadDto>> ToPagedResult<TEntity, TReadDto>(
        this IOrderedQueryable<TEntity> query,
        PaginationParameters pagination,
        Func<TEntity, TReadDto> mappingFunction)
    {
        // 第一次数据库往返：总数基于过滤后、分页前的查询，不受 Skip/Take 影响。
        var totalCount = await query.CountAsync();

        // 第二次数据库往返：在数据库端按 (页码-1)*页大小 跳过前面的记录并只取当前页，实体仍受 DbContext 跟踪。
        var items = await query
            .Skip((pagination.PageNumber - 1) * pagination.PageSize)
            .Take(pagination.PageSize)
            .ToListAsync();

        // 当前页实体已物化，在内存中逐条映射为 DTO，可安全读取 Include 的导航属性；顺序保持不变。
        var readDtos = items
            .Select(mappingFunction)
            .ToList();

        // TotalCount 是过滤后的记录总数；TotalPages 由 PagedResult 根据该总数和页大小计算，而非由本页条目数推导。
        return new PagedResult<TReadDto>(
            readDtos,
            totalCount,
            pagination);
    }
}
