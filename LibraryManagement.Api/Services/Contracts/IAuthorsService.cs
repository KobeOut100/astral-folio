using ErrorOr;
using LibraryManagement.Api.CustomResults;
using LibraryManagement.Api.DTOs.Authors;
using LibraryManagement.Api.RequestParameters;
using Microsoft.AspNetCore.JsonPatch.SystemTextJson;

namespace LibraryManagement.Api.Services.Contracts;

/// <summary>
/// 作者服务契约：提供作者详情（含所著图书）、分页列表、创建、全量更新、JSON Patch 局部更新与删除。
/// </summary>
public interface IAuthorsService
{
    /// <summary>
    /// 按 Id 查询作者详情及其所著图书。
    /// </summary>
    /// <param name="id">作者主键 Id。</param>
    /// <returns>
    /// 成功时返回包含图书摘要列表（按图书 Id 升序）的 <see cref="ReadAuthorDetailDto"/>；
    /// 作者不存在时返回 NotFound 类型的错误。
    /// </returns>
    /// <remarks>只读查询，不修改任何数据。</remarks>
    Task<ErrorOr<ReadAuthorDetailDto>> GetByIdAsync(int id);

    /// <summary>
    /// 分页查询作者摘要列表。
    /// </summary>
    /// <param name="pagination">分页参数，页码和页大小已由分页参数类型规范化到有效范围。</param>
    /// <returns>
    /// 返回按作者 Id 升序排列的分页结果，包含当前页的 <see cref="ReadAuthorDto"/>、总记录数及分页参数。
    /// </returns>
    /// <remarks>
    /// 正常业务下没有错误分支，分页元数据由调用方（控制器）写入响应头或组合为 HTTP 响应。
    /// </remarks>
    Task<ErrorOr<PagedResult<ReadAuthorDto>>> GetAllAsync(
        PaginationParameters pagination);

    /// <summary>
    /// 创建新作者。
    /// </summary>
    /// <param name="createDto">作者姓名和可选出生年份，格式规则由 DTO 数据注解在 API 层验证。</param>
    /// <returns>成功时返回新建作者的详情 DTO，Id 已由数据库生成，Books 为空集合。</returns>
    /// <remarks>作者姓名没有唯一性约束，服务层不做重名检查。</remarks>
    Task<ErrorOr<ReadAuthorDetailDto>> CreateAsync(CreateAuthorDto createDto);

    /// <summary>
    /// 全量更新指定作者的可写字段。
    /// </summary>
    /// <param name="id">作者主键 Id。</param>
    /// <param name="updateDto">新的姓名和出生年份。</param>
    /// <returns>
    /// 成功时返回更新后的作者详情（含按 Id 升序的图书列表）；
    /// 作者不存在时返回 NotFound 类型的错误。
    /// </returns>
    /// <remarks>不会修改作者 Id 或其图书关联关系。</remarks>
    Task<ErrorOr<ReadAuthorDetailDto>> UpdateAsync(int id, UpdateAuthorDto updateDto);

    /// <summary>
    /// 对指定作者应用 JSON Patch 局部更新。
    /// </summary>
    /// <param name="id">作者主键 Id。</param>
    /// <param name="patchDocument">针对 PatchAuthorDto 的 JSON Patch 文档。</param>
    /// <returns>
    /// 成功时返回更新后的作者详情；
    /// 作者不存在时返回 NotFound 类型的错误。
    /// </returns>
    /// <remarks>
    /// 调用方应先校验补丁文档格式及补丁结果的数据注解约束；
    /// 服务只负责在已存在作者上应用补丁并保存。
    /// </remarks>
    Task<ErrorOr<ReadAuthorDetailDto>> PatchAsync(
        int id,
        JsonPatchDocument<PatchAuthorDto> patchDocument);

    /// <summary>
    /// 删除没有任何图书关联的作者。
    /// </summary>
    /// <param name="id">作者主键 Id。</param>
    /// <returns>
    /// 成功时返回 <see cref="Deleted"/>；
    /// 作者不存在时返回 NotFound 类型的错误；
    /// 作者仍被图书引用时返回 Conflict 类型的 AuthorHasBooks 错误。
    /// </returns>
    /// <remarks>存在图书关联时拒绝删除，不会级联删除图书或关联记录。</remarks>
    Task<ErrorOr<Deleted>> DeleteAsync(int id);
}
