using ErrorOr;
using LibraryManagement.Api.CustomResults;
using LibraryManagement.Api.DataAccess;
using LibraryManagement.Api.DTOs.Books;
using LibraryManagement.Api.Entities;
using LibraryManagement.Api.Errors;
using LibraryManagement.Api.Extensions;
using LibraryManagement.Api.Mapping;
using LibraryManagement.Api.RequestParameters;
using LibraryManagement.Api.RequestParameters.Enums;
using LibraryManagement.Api.Services.Contracts;
using Microsoft.EntityFrameworkCore;

namespace LibraryManagement.Api.Services;

/// <summary>
/// 图书服务实现：通过 EF Core 读写图书、分类与多对多作者关联，并在更新总册数时同步维护可用册数。
/// </summary>
/// <param name="dbContext">作用域内的数据库上下文，用于查询图书、分类、作者、借阅以及保存变更。</param>
/// <param name="mapper">图书实体与创建、更新及读取 DTO 之间的映射器。</param>
public class BooksService(
    LibraryDbContext dbContext,
    BookMapper mapper) : IBooksService
{
    /// <summary>
    /// 按 Id 查询图书，并预加载其分类和按 Id 升序排列的作者。
    /// </summary>
    /// <param name="id">图书主键 Id。</param>
    /// <returns>
    /// 成功时返回带分类名和作者摘要的 <see cref="ReadBookDto"/>；
    /// 图书不存在时返回 NotFound 类型的错误（BookNotFound）。
    /// </returns>
    /// <remarks>使用 EF Core 默认跟踪查询，但本方法只读，不调用 SaveChanges。</remarks>
    public async Task<ErrorOr<ReadBookDto>> GetByIdAsync(int id)
    {
        // 预加载 Category 与按 Author.Id 升序排列的 Authors，满足 DTO 对分类名和作者列表的映射需求。
        var book = await dbContext.Books
            .Include(book => book.Category)
            .Include(book => book.Authors.OrderBy(author => author.Id))
            .FirstOrDefaultAsync(book => book.Id == id);

        // 图书不存在时返回 NotFound，控制器映射为 HTTP 404。
        if (book is null)
        {
            return BookErrors.BookNotFound(id);
        }

        // 映射为 ReadBookDto，AvailableCopies 直接取实体的当前可用册数，Authors 保持 Id 升序。
        return mapper.ToReadDto(book);
    }

    /// <summary>
    /// 按筛选条件、排序和分页查询图书列表。
    /// </summary>
    /// <param name="pagination">分页参数。</param>
    /// <param name="filteringParameters">标题、分类 Id、作者 Id 筛选条件。</param>
    /// <param name="sortingParameters">排序字段与方向。</param>
    /// <returns>返回带分类和作者信息的图书分页结果，没有错误分支。</returns>
    /// <remarks>
    /// 查询先预加载分类和按 Id 排序的作者，再组合过滤、排序和分页；DTO 映射在取回当前页实体后于内存中执行。
    /// </remarks>
    public async Task<ErrorOr<PagedResult<ReadBookDto>>> GetAllAsync(
        PaginationParameters pagination,
        BookFilteringParameters filteringParameters,
        SortingParameters<BookSortBy> sortingParameters)
    {
        // Include 预加载分类与作者（作者按 Id 升序）；ApplyFiltering/ApplySorting 在数据库端组合条件与排序，
        // ToPagedResult 先统计总数，再 Skip/Take 取当前页并在内存中映射为 ReadBookDto。
        return await dbContext.Books
            .Include(book => book.Category)
            .Include(book => book.Authors.OrderBy(author => author.Id))
            .ApplyFiltering(filteringParameters)
            .ApplySorting(sortingParameters)
            .ToPagedResult(
                pagination,
                book => mapper.ToReadDto(book));
    }

    /// <summary>
    /// 校验分类和作者后创建图书，并将可用册数初始化为总册数。
    /// </summary>
    /// <param name="createDto">书名、总册数、分类 Id 及作者 Id 集合。</param>
    /// <returns>
    /// 成功时返回新建图书的 <see cref="ReadBookDto"/>；
    /// 分类不存在时返回 Validation 类型的 CategoryNotFound 错误；
    /// 任一作者 Id 无对应作者时返回 Validation 类型的 AuthorsNotFound 错误。
    /// </returns>
    /// <remarks>
    /// 作者 Id 先去重，再查询并核对全部存在；新书没有借阅记录，因此 AvailableCopies 等于 TotalCopies。
    /// 分类与作者导航属性会由 EF Core 转成外键及 Book-Author 多对多连接记录。
    /// </remarks>
    public async Task<ErrorOr<ReadBookDto>> CreateAsync(CreateBookDto createDto)
    {
        // 先确认分类存在，避免写入指向无效分类的图书；缺失时返回 Validation（HTTP 400）。
        var category = await dbContext.Categories.FirstOrDefaultAsync(
            category => category.Id == createDto.CategoryId);

        // 分类不存在时返回 CategoryNotFound（Validation）。
        if (category is null)
        {
            return BookErrors.CategoryNotFound(createDto.CategoryId);
        }

        // 对 AuthorIds 去重，重复传入的同一作者 Id 只计一次。
        var uniqueAuthorIds = createDto.AuthorIds.Distinct().ToList();

        // 一次查询取出所有实际存在的作者并按 Id 升序排列，用于校验数量和稳定返回顺序。
        var authors = await dbContext.Authors
            .Where(author => uniqueAuthorIds.Contains(author.Id))
            .OrderBy(author => author.Id)
            .ToListAsync();

        // 查到的作者数少于去重后的请求数，说明至少有一个 Id 不存在，统一返回 AuthorsNotFound（Validation）。
        if (authors.Count != uniqueAuthorIds.Count)
        {
            return BookErrors.AuthorsNotFound();
        }

        // DTO 映射写入标题、总册数和分类 Id；AvailableCopies、Category、Authors 由映射器忽略。
        var book = mapper.ToEntity(createDto);
        // 新书尚无借阅，全部册数均可借，因此可用册数初始化为总册数。
        book.AvailableCopies = book.TotalCopies;
        // 绑定已加载的分类与作者实体，EF Core 会维护 Book-Author 多对多连接行。
        book.Category = category;
        book.Authors = authors;

        // 新增图书记录并保存；单次 SaveChanges 在同一隐式事务中写入图书及作者连接。
        dbContext.Books.Add(book);
        await dbContext.SaveChangesAsync();

        // 映射为包含分类名和按 Id 排序作者的 ReadBookDto，数据库生成的 Id 已回填。
        return mapper.ToReadDto(book);
    }

    /// <summary>
    /// 更新图书基本信息、分类、作者，并根据总册数变化同步调整可用册数。
    /// </summary>
    /// <param name="id">图书主键 Id。</param>
    /// <param name="updateDto">新的书名、总册数、分类 Id 与作者 Id 集合。</param>
    /// <returns>
    /// 成功时返回更新后的 <see cref="ReadBookDto"/>；
    /// 图书不存在时返回 NotFound 类型的 BookNotFound 错误；
    /// 分类不存在或作者 Id 无效时返回 Validation 类型的错误；
    /// 总册数减少后低于当前未归还借阅数时返回 Conflict 类型的 NotEnoughAvailableCopies 错误。
    /// </returns>
    /// <remarks>
    /// 在实体被覆盖前记录旧总册数，通过 UpdateAvailableCopies 以差值维护 AvailableCopies；
    /// 校验失败时不改写实体；全部校验通过后替换分类与作者关联并统一保存。
    /// </remarks>
    public async Task<ErrorOr<ReadBookDto>> UpdateAsync(
        int id, 
        UpdateBookDto updateDto)
    {
        // 加载目标图书及其当前作者集合（跟踪查询），后续会在同一实体上替换作者并保存。
        var existingBook = await dbContext.Books
            .Include(book => book.Authors)
            .FirstOrDefaultAsync(book => book.Id == id);

        // 图书不存在时返回 NotFound（HTTP 404）。
        if (existingBook is null)
        {
            return BookErrors.BookNotFound(id);
        }

        // 确认新分类存在，不存在则直接返回 Validation，此时图书实体尚未被修改。
        var category = await dbContext.Categories.FirstOrDefaultAsync(
            category => category.Id == updateDto.CategoryId);

        // 分类不存在时返回 CategoryNotFound（Validation）。
        if (category is null)
        {
            return BookErrors.CategoryNotFound(updateDto.CategoryId);
        }

        // 作者 Id 去重后查询现有作者，数量不一致说明存在无效作者 Id。
        var uniqueAuthorIds = updateDto.AuthorIds.Distinct().ToList();

        // 查询所有存在的作者并按 Id 升序排列，便于替换关联和返回稳定顺序。
        var authors = await dbContext.Authors
            .Where(author => uniqueAuthorIds.Contains(author.Id))
            .OrderBy(author => author.Id)
            .ToListAsync();

        // 任一作者 Id 无效时返回 AuthorsNotFound（Validation），不会进入库存调整。
        if (authors.Count != uniqueAuthorIds.Count)
        {
            return BookErrors.AuthorsNotFound();
        }

        // 必须在 mapper.UpdateEntity 覆盖 TotalCopies 之前保存旧总册数，用于计算新旧差值。
        var totalCopiesBeforeEntityUpdate = existingBook.TotalCopies;
        // 按总册数差值调整 AvailableCopies；若减少后低于未归还借阅数则返回 Conflict，且不修改实体。
        var updateCopiesResult = await UpdateAvailableCopies(
            totalCopiesBeforeEntityUpdate,
            updateDto.TotalCopies,
            existingBook);

        // 库存校验失败时立即返回错误，不更新标量字段、分类或作者，也不调用 SaveChanges。
        if(updateCopiesResult.IsError)
        {
            return updateCopiesResult.FirstError;
        }

        // 库存校验通过后更新标题、总册数和分类 Id 等标量字段；AvailableCopies 不在 DTO 中，由上面的算法维护。
        mapper.UpdateEntity(updateDto, existingBook);
        // 用新分类与作者集合替换原关联；EF Core 通过跟踪的集合差异更新 Book-Author 连接表。
        existingBook.Category = category;
        existingBook.Authors = authors;

        // 一次 SaveChanges 持久化图书字段、分类外键和新的作者关联。
        await dbContext.SaveChangesAsync();

        // Category 与 Authors 已加载，映射结果包含更新后的分类名、作者列表和调整后的库存。
        return mapper.ToReadDto(existingBook);
    }

    /// <summary>
    /// 删除没有任何借阅记录的图书。
    /// </summary>
    /// <param name="id">图书主键 Id。</param>
    /// <returns>
    /// 成功时返回 <see cref="Deleted"/>；
    /// 图书不存在时返回 NotFound 类型的 BookNotFound 错误；
    /// 存在任意借阅记录时返回 Conflict 类型的 HasLoans 错误。
    /// </returns>
    /// <remarks>
    /// 借阅检查覆盖已归还和未归还的全部记录；存在借阅时拒绝删除，保留借阅历史。
    /// </remarks>
    public async Task<ErrorOr<Deleted>> DeleteAsync(int id)
    {
        // 按主键查找待删除图书；FindAsync 会优先返回已跟踪的实体。
        var bookToBeDeleted = await dbContext.Books.FindAsync(id);

        // 图书不存在时返回 NotFound（HTTP 404）。
        if (bookToBeDeleted is null)
        {
            return BookErrors.BookNotFound(id);
        }

        // 只要 Loans 中存在该书任意借阅记录（包括已归还的）就拒绝删除，保留借阅历史。
        var hasLoans = await dbContext.Loans.AnyAsync(
            loan => loan.BookId == id);

        // 存在借阅引用时返回 Conflict（HTTP 409），不执行删除。
        if(hasLoans)
        {
            return BookErrors.HasLoans(id);
        }

        // 无借阅引用时删除图书；Book-Author 多对多连接行由 EF Core 级联清理。
        dbContext.Books.Remove(bookToBeDeleted);
        await dbContext.SaveChangesAsync();

        // 删除已提交，返回 Deleted 标记供控制器输出 HTTP 204。
        return Result.Deleted;
    }

    /// <summary>
    /// 根据总册数的增减量同步调整图书实体上的可用册数，并在减少总册数时校验库存下限。
    /// </summary>
    /// <param name="oldTotalCopies">更新前的总册数。</param>
    /// <param name="newTotalCopies">请求更新后的总册数。</param>
    /// <param name="existingBook">已跟踪的图书实体，其 AvailableCopies 会被原地调整。</param>
    /// <returns>
    /// 调整成功或无需调整时返回 Success；
    /// 新总册数低于当前未归还借阅数时返回 Conflict 类型的 NotEnoughAvailableCopies 错误。
    /// </returns>
    /// <remarks>
    /// 维护的不变量是 AvailableCopies = TotalCopies - 未归还借阅数（ReturnDate == null，含已逾期借阅）。
    /// 总册数增加时直接把差值加到可用册数；减少时先统计未归还借阅数，要求 newTotalCopies &gt;= activeLoansCount
    /// 后才把负差值加到可用册数。delta 为 0 时不作修改。方法本身不调用 SaveChanges。
    /// </remarks>
    private async Task<ErrorOr<Success>> UpdateAvailableCopies(
        int oldTotalCopies,
        int newTotalCopies,
        Book existingBook)
    {
        // 计算总册数变化量：正数表示新增藏书，负数表示减少藏书。
        var totalCopiesDelta = newTotalCopies - oldTotalCopies;

        // 总册数增加：可用册数同步增加相同差值，未归还借阅数保持不变。
        if (totalCopiesDelta > 0)
        {
            existingBook.AvailableCopies += totalCopiesDelta;
        }
        // 总册数减少：需要先确认不会低于仍未归还的借阅数。
        else if (totalCopiesDelta < 0)
        {
            // 活跃借阅按 ReturnDate == null 统计，包含已逾期但仍未归还的借阅。
            var activeLoansCount = await dbContext.Loans
                .CountAsync(loan => loan.BookId == existingBook.Id &&
                                    loan.ReturnDate == null);

            // 新总册数不得少于未归还借阅数，否则返回 Conflict，且不改动 AvailableCopies。
            if (newTotalCopies < activeLoansCount)
            {
                return BookErrors.NotEnoughAvailableCopies(existingBook.Id);
            }

            // 校验通过后从可用册数中扣除减少的差值；最坏情况下可用册数降为 0。
            existingBook.AvailableCopies += totalCopiesDelta;
        }

        // 无需调整或调整完成，返回成功供调用方继续保存。
        return Result.Success;
    }
}
