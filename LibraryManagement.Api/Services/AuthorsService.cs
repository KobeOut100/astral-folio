using ErrorOr;
using LibraryManagement.Api.CustomResults;
using LibraryManagement.Api.DataAccess;
using LibraryManagement.Api.DTOs.Authors;
using LibraryManagement.Api.Errors;
using LibraryManagement.Api.Extensions;
using LibraryManagement.Api.Mapping;
using LibraryManagement.Api.RequestParameters;
using LibraryManagement.Api.Services.Contracts;
using Microsoft.AspNetCore.JsonPatch.SystemTextJson;
using Microsoft.EntityFrameworkCore;

namespace LibraryManagement.Api.Services;

/// <summary>
/// 作者服务实现：通过 EF Core 读写作者及其图书关联，并使用 Mapperly 生成的映射器在实体与 DTO 之间转换。
/// </summary>
/// <param name="dbContext">作用域内的数据库上下文，用于查询和保存作者实体。</param>
/// <param name="mapper">作者实体与创建、更新、补丁及读取 DTO 之间的映射器。</param>
public class AuthorsService(
    LibraryDbContext dbContext,
    AuthorMapper mapper) : IAuthorsService
{
    /// <summary>
    /// 查询作者详情并预加载其按 Id 升序排列的图书。
    /// </summary>
    /// <param name="id">作者主键 Id。</param>
    /// <returns>
    /// 成功时返回包含图书摘要的 <see cref="ReadAuthorDetailDto"/>；
    /// 未找到作者时返回 NotFound 类型的错误（AuthorNotFound）。
    /// </returns>
    /// <remarks>查询使用 EF Core 默认的跟踪行为，但本方法只读，不调用 SaveChanges。</remarks>
    public async Task<ErrorOr<ReadAuthorDetailDto>> GetByIdAsync(int id)
    {
        // Include 预加载该作者的图书并按图书 Id 升序排序，保证详情中的 Books 顺序稳定；默认是跟踪查询。
        var author = await dbContext.Authors
            .Include(author => author.Books.OrderBy(book => book.Id))
            .FirstOrDefaultAsync(author => author.Id == id);

        // 作者不存在时返回 NotFound，由控制器映射为 HTTP 404。
        if (author is null)
        {
            return AuthorErrors.AuthorNotFound(id);
        }

        // 将实体映射为作者详情 DTO，Books 会转换为 AuthorBookDto 列表。
        return mapper.ToReadDetailDto(author);
    }

    /// <summary>
    /// 按作者 Id 升序分页查询作者摘要列表。
    /// </summary>
    /// <param name="pagination">页码和页大小。</param>
    /// <returns>返回作者的 <see cref="PagedResult{T}"/>，其中元素为 <see cref="ReadAuthorDto"/>。</returns>
    /// <remarks>
    /// 先按 Id 排序，再由 ToPagedResult 统计总数、跳过前缀并在内存中完成 DTO 映射；没有错误分支。
    /// </remarks>
    public async Task<ErrorOr<PagedResult<ReadAuthorDto>>> GetAllAsync(
        PaginationParameters pagination)
    {
        // 以作者 Id 升序作为稳定排序，避免分页结果顺序不确定。
        var query = dbContext.Authors
            .OrderBy(author => author.Id);

        // ToPagedResult 先执行 CountAsync，再 Skip/Take 查询当前页并在内存中映射为 ReadAuthorDto。
        return await query.ToPagedResult(
            pagination,
            author => mapper.ToReadDto(author));
    }

    /// <summary>
    /// 将创建 DTO 映射为作者实体并写入数据库。
    /// </summary>
    /// <param name="createDto">作者姓名和可选出生年份。</param>
    /// <returns>返回新建作者详情 DTO，其中 Id 已回填，Books 为空集合。</returns>
    /// <remarks>直接保存映射结果，不进行姓名唯一性检查；DTO 的格式校验由控制器模型验证完成。</remarks>
    public async Task<ErrorOr<ReadAuthorDetailDto>> CreateAsync(CreateAuthorDto createDto)
    {
        // 映射只复制姓名与出生年份，Id 和 Books 由映射器忽略；作者姓名没有唯一性约束。
        var author = mapper.ToEntity(createDto);

        // 加入 DbSet 并保存，数据库生成的自增 Id 会回填到实体。
        dbContext.Authors.Add(author);
        await dbContext.SaveChangesAsync();

        // 新作者尚无关联图书，详情中的 Books 为空集合。
        return mapper.ToReadDetailDto(author);
    }

    /// <summary>
    /// 全量更新作者的姓名和出生年份，并返回包含图书列表的更新后详情。
    /// </summary>
    /// <param name="id">作者主键 Id。</param>
    /// <param name="updateDto">新的姓名和出生年份。</param>
    /// <returns>
    /// 成功时返回更新后的作者详情；
    /// 作者不存在时返回 NotFound 类型的错误（AuthorNotFound）。
    /// </returns>
    /// <remarks>映射更新只覆盖 FirstName、LastName、YearOfBirth，不修改 Id 与 Books 关联。</remarks>
    public async Task<ErrorOr<ReadAuthorDetailDto>> UpdateAsync(
        int id,
        UpdateAuthorDto updateDto)
    {
        // 预加载按 Id 排序的 Books，既用于判断作者存在，也用于保存后返回完整的详情。
        var existingAuthor = await dbContext.Authors
            .Include(author => author.Books.OrderBy(book => book.Id))
            .FirstOrDefaultAsync(author => author.Id == id);

        // 作者不存在时返回 NotFound（HTTP 404）。
        if (existingAuthor is null)
        {
            return AuthorErrors.AuthorNotFound(id);
        }

        // 将 DTO 字段复制到已跟踪实体，Id 和 Books 被映射器忽略；SaveChanges 持久化变更。
        mapper.UpdateEntity(updateDto, existingAuthor);

        await dbContext.SaveChangesAsync();

        // 实体仍保留已加载的 Books，映射结果包含按 Id 升序的图书摘要。
        return mapper.ToReadDetailDto(existingAuthor);
    }

    /// <summary>
    /// 在已跟踪的作者实体上应用 JSON Patch 并保存修改。
    /// </summary>
    /// <param name="id">作者主键 Id。</param>
    /// <param name="patchDocument">针对 PatchAuthorDto 的 JSON Patch 文档，调用方应先完成格式与模型校验。</param>
    /// <returns>
    /// 成功时返回更新后的作者详情（含按 Id 升序的图书）；
    /// 作者不存在时返回 NotFound 类型的错误（AuthorNotFound）。
    /// </returns>
    /// <remarks>
    /// 先由当前实体生成补丁目标 DTO，使未在补丁中出现的字段保留原值，再将补丁结果整体映射回实体。
    /// 本方法未向 ApplyTo 传入错误回调，非法的补丁路径或操作可能抛出异常，需由调用方提前校验。
    /// </remarks>
    public async Task<ErrorOr<ReadAuthorDetailDto>> PatchAsync(
        int id,
        JsonPatchDocument<PatchAuthorDto> patchDocument)
    {
        // 加载作者及其按 Id 排序的图书，供补丁目标映射和最终详情返回使用。
        var existingAuthor = await dbContext.Authors
            .Include(author => author.Books.OrderBy(book => book.Id))
            .FirstOrDefaultAsync(author => author.Id == id);

        // 作者不存在时返回 NotFound。
        if (existingAuthor is null)
        {
            return AuthorErrors.AuthorNotFound(id);
        }

        // 由当前实体生成补丁目标 DTO，未在补丁中修改的字段保持原值。
        var patchDto = mapper.ToPatchDto(existingAuthor);
        // 应用 JSON Patch 操作（如 replace/add/remove）；这里没有传入错误处理回调，依赖控制器预先校验补丁。
        patchDocument.ApplyTo(patchDto);
        // 把补丁后的 DTO 整体映射回已跟踪实体，Id 与 Books 保持不变。
        mapper.UpdateEntity(patchDto, existingAuthor);

        // 保存补丁产生的字段修改并返回完整详情。
        await dbContext.SaveChangesAsync();

        // 映射结果包含已加载的图书摘要，体现未受补丁影响的 Books 关联。
        return mapper.ToReadDetailDto(existingAuthor);
    }

    /// <summary>
    /// 删除没有关联任何图书的作者。
    /// </summary>
    /// <param name="id">作者主键 Id。</param>
    /// <returns>
    /// 成功时返回 <see cref="Deleted"/>；
    /// 作者不存在时返回 NotFound 类型的错误（AuthorNotFound）；
    /// 作者仍被图书引用时返回 Conflict 类型的错误（AuthorHasBooks）。
    /// </returns>
    /// <remarks>先检查存在性，再检查图书引用；有引用时不删除任何数据。</remarks>
    public async Task<ErrorOr<Deleted>> DeleteAsync(int id)
    {
        // Include Books 以便在删除前检查该作者是否仍被至少一本图书引用。
        var authorToBeDeleted = await dbContext.Authors
            .Include(author => author.Books)
            .FirstOrDefaultAsync(author => author.Id == id);

        // 作者不存在时返回 NotFound（HTTP 404）。
        if (authorToBeDeleted is null)
        {
            return AuthorErrors.AuthorNotFound(id);
        }

        // 只要仍有关联图书就返回 Conflict（HTTP 409），不级联删除图书或连接记录，需先调整图书作者。
        if (authorToBeDeleted.Books.Count != 0)
        {
            return AuthorErrors.AuthorHasBooks(id);
        }

        // 确认无引用后删除作者并保存；EF Core 会维护 Book-Author 多对多连接表。
        dbContext.Authors.Remove(authorToBeDeleted);
        await dbContext.SaveChangesAsync();

        // 返回 Deleted 标记，控制器据此输出 HTTP 204。
        return Result.Deleted;
    }
}
