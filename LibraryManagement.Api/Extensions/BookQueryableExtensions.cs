using LibraryManagement.Api.Entities;
using LibraryManagement.Api.RequestParameters;
using LibraryManagement.Api.RequestParameters.Enums;

namespace LibraryManagement.Api.Extensions;

/// <summary>
/// 图书查询的过滤与排序扩展方法，将查询参数组合为仍可翻译成 SQL 的 EF Core <see cref="IQueryable{Book}"/>。
/// </summary>
/// <remarks>
/// 这些方法只构造查询表达式，不执行数据库访问，也不改变变更跟踪行为；多个过滤条件通过连续调用
/// <c>Where</c> 以逻辑与（AND）叠加。调用方（<c>BooksService</c>）通常先 Include 分类与作者并排序，
/// 再交给 <see cref="QueryableExtensions.ToPagedResult{TEntity, TReadDto}"/> 统计总数并分页物化。
/// </remarks>
public static class BookQueryableExtensions
{
    /// <summary>
    /// 按书名关键字、分类 Id 与作者 Id 过滤图书。
    /// </summary>
    /// <param name="query">待过滤的图书查询。</param>
    /// <param name="filteringParameters">来自查询字符串的过滤条件；值为 null 的字段不参与过滤。</param>
    /// <returns>追加过滤条件后的新查询；未提供任何条件时返回与原查询等价的查询。</returns>
    /// <remarks>
    /// Title 采用大小写不敏感的子串匹配（由 EF Core 翻译为数据库端小写字符串查找，不会把输入中的 %、_ 等当作 LIKE 通配符），
    /// 空字符串会匹配所有书名非空的书；CategoryId 为外键精确相等；AuthorId 通过 <c>Authors.Any</c> 在数据库端生成
    /// EXISTS 子查询匹配任意一位作者，因此不会因图书有多位作者而出现重复行。
    /// </remarks>
    public static IQueryable<Book> ApplyFiltering(
        this IQueryable<Book> query,
        BookFilteringParameters filteringParameters)
    {
        // 仅在调用方传入 title 时追加条件；Title 为 null 表示不按书名筛选。
        if (filteringParameters.Title is not null)
        {
            // 将关键字与书名统一转小写后在数据库端比较，避免 PostgreSQL LIKE 对大小写敏感导致检索遗漏。
            var titleKeyword = filteringParameters.Title.ToLower();
            query = query.Where(
                book => book.Title.ToLower().Contains(titleKeyword));
        }

        // categoryId 精确匹配外键列，不依赖是否 Include 了 Category 导航属性。
        if (filteringParameters.CategoryId is not null)
        {
            query = query.Where(
                book => book.CategoryId == filteringParameters.CategoryId);
        }

        // authorId 作用于多对多导航集合：生成针对连接表/作者表的 EXISTS，不产生重复的图书行。
        if (filteringParameters.AuthorId is not null)
        {
            query = query.Where(
                book => book.Authors.Any(
                    author => author.Id == filteringParameters.AuthorId));
        }

        return query;
    }

    /// <summary>
    /// 按指定字段与方向对图书排序，并追加图书 Id 升序作为次序键。
    /// </summary>
    /// <param name="query">待排序的图书查询。</param>
    /// <param name="sortingParameters">排序字段与方向；<c>SortBy</c> 为 null 或未识别的值时按 Id 升序。</param>
    /// <returns>具有确定顺序的查询，可直接交给分页扩展以保证分页结果稳定。</returns>
    /// <remarks>
    /// 排序在数据库端完成：Title 按数据库文本排序规则比较（PostgreSQL 默认区分大小写并按区域排序），
    /// AvailableCopies 按数值比较。主排序字段相同时统一再按 Id 升序打破平局，避免相邻页重复或遗漏记录；
    /// 默认分支固定为 Id 升序，不随 <c>SortDirection</c> 改变。
    /// </remarks>
    public static IOrderedQueryable<Book> ApplySorting(
        this IQueryable<Book> query,
        SortingParameters<BookSortBy> sortingParameters)
    {
        // 先根据 sortBy 与 sortDirection 选择唯一的主排序表达式；未知/缺省 sortBy 一律回退到主键升序。
        IOrderedQueryable<Book> orderedQuery = sortingParameters.SortBy switch
        {
            BookSortBy.Title => sortingParameters.SortDirection == SortDirection.Asc ?
                query.OrderBy(book => book.Title) :
                query.OrderByDescending(book => book.Title),
            BookSortBy.AvailableCopies => sortingParameters.SortDirection == SortDirection.Asc ?
                query.OrderBy(book => book.AvailableCopies) :
                query.OrderByDescending(book => book.AvailableCopies),
            _ => query.OrderBy(book => book.Id)
        };
        // 追加主键作为次序键，确保分页配置 Skip/Take 时每行的位置是确定的。
        orderedQuery = orderedQuery.ThenBy(book => book.Id);

        return orderedQuery;
    }
}
