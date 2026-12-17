using LibraryManagement.Api.DTOs.Authors;
using LibraryManagement.Api.Entities;
using LibraryManagement.Api.Extensions;
using LibraryManagement.Api.Filters;
using LibraryManagement.Api.RequestParameters;
using LibraryManagement.Api.Services.Contracts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.JsonPatch.SystemTextJson;
using Microsoft.AspNetCore.Mvc;

namespace LibraryManagement.Api.Controllers;

/// <summary>
/// 作者控制器：提供作者详情与分页列表的匿名查询，以及仅限图书管理员的新增、全量更新、JSON Patch 局部更新和删除接口。
/// </summary>
/// <param name="authorsService">作者业务服务，负责作者查询、写入、补丁应用以及删除前的图书关联检查。</param>
/// <remarks>
/// 路由模板为 api/[controller]，对应 /api/authors。类级 [Authorize(Roles = Roles.Librarian)] 要求已认证的 Librarian 角色；
/// GetById 与 GetAll 上的 [AllowAnonymous] 会覆盖类级授权要求，允许匿名访问。
/// [ServiceFilter(typeof(LogActionFilter))] 为所有 action（包括匿名查询）启用日志过滤器，在执行前后记录 action 名称、参数和状态码。
/// 控制器继承 <see cref="WebApiController"/>，通过基类 Problem 方法把服务层返回的 ErrorOr 错误转换为 ProblemDetails。
/// </remarks>
[Authorize(Roles = Roles.Librarian)]
[ServiceFilter(typeof(LogActionFilter))]
[ApiController]
[Route("api/[controller]")]
public class AuthorsController(
    IAuthorsService authorsService) : WebApiController
{
    /// <summary>
    /// 按主键获取作者详情，响应中包含该作者名下的图书列表。
    /// </summary>
    /// <param name="id">作者主键；路由约束 {id:int} 要求其为整数。</param>
    /// <returns>
    /// 成功时返回 200 OK 及 <see cref="ReadAuthorDetailDto"/>；
    /// 作者不存在时返回 404 Not Found 的 ProblemDetails。
    /// </returns>
    /// <remarks>
    /// 路由：GET /api/authors/{id:int}；[AllowAnonymous] 覆盖类级 Librarian 授权要求，允许匿名访问。
    /// 服务层加载作者及其名下图书（按图书 Id 升序），作者不存在时返回 AuthorNotFound（NotFound 类型）。
    /// </remarks>
    [AllowAnonymous]
    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(ReadAuthorDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ReadAuthorDetailDto>> GetById(int id)
    {
        // [AllowAnonymous] 覆盖类级授权要求，该查询不要求携带 JWT。
        var result = await authorsService.GetByIdAsync(id);

        if (result.IsError)
        {
            // 作者不存在时服务层返回 NotFound 类型错误，经基类映射为 404 ProblemDetails。
            return Problem(result.FirstError);
        }

        return Ok(result.Value);
    }

    /// <summary>
    /// 分页获取作者列表，列表项不包含作者名下的图书集合。
    /// </summary>
    /// <param name="pagination">
    /// 从查询字符串绑定的分页参数：pageNumber 默认为 1 且小于 1 时被钳制为 1；
    /// pageSize 默认为 10，并被钳制在 1 到 50 之间。
    /// </param>
    /// <returns>
    /// 成功时返回 200 OK 及当前页的 <see cref="ReadAuthorDto"/> 列表；
    /// 响应头 X-Total-Count 和 X-Total-Pages 分别给出总记录数与总页数。
    /// </returns>
    /// <remarks>
    /// 路由：GET /api/authors；[AllowAnonymous] 允许匿名访问。
    /// 服务层按作者 Id 升序排序并分页；响应体只包含当前页条目，不额外包装分页元数据。
    /// </remarks>
    [AllowAnonymous]
    [HttpGet]
    [ProducesResponseType(typeof(List<ReadAuthorDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<List<ReadAuthorDto>>> GetAll(
        [FromQuery] PaginationParameters pagination)
    {
        // 匿名可访问；[FromQuery] 绑定分页参数，PaginationParameters 的属性 setter 会自动钳制越界值。
        var result = await authorsService.GetAllAsync(pagination);

        if (result.IsError)
        {
            return Problem(result.FirstError);
        }

        // 将总数与总页数写入 X-Total-Count / X-Total-Pages 响应头，响应体只输出当前页作者条目。
        Response.AppendPaginationHeaders(result.Value);

        return Ok(result.Value.Items);
    }

    /// <summary>
    /// 新增作者。
    /// </summary>
    /// <param name="createDto">
    /// 作者创建数据：FirstName 与 LastName 必填且最大长度为 50，YearOfBirth 可选且范围为 -2000 到 2026；
    /// DataAnnotations 校验失败时由 [ApiController] 自动返回 400。
    /// </param>
    /// <returns>
    /// 成功时返回 201 Created，响应体为新建作者的 <see cref="ReadAuthorDetailDto"/>（Books 为空集合），
    /// Location 头指向 GetById 路由；服务层返回错误时转换为对应 ProblemDetails。
    /// </returns>
    /// <remarks>
    /// 路由：POST /api/authors；类级授权要求已认证的 Librarian 角色，未认证返回 401，其他角色返回 403。
    /// 创建操作只写入作者本身，不关联图书。
    /// </remarks>
    [HttpPost]
    [ProducesResponseType(typeof(ReadAuthorDetailDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<ReadAuthorDetailDto>> Create(CreateAuthorDto createDto)
    {
        // 受类级 Librarian 角色授权保护；请求 DTO 的 DataAnnotations 校验由 [ApiController] 在进入方法前完成。
        var result = await authorsService.CreateAsync(createDto);

        if (result.IsError)
        {
            return Problem(result.FirstError);
        }

        // 根据当前控制器 GetById action 的路由生成 Location 头，路由值为新作者 Id，响应体为作者详情。
        return CreatedAtAction(
            nameof(GetById),
            new { id = result.Value.Id },
            result.Value);
    }

    /// <summary>
    /// 全量更新指定作者的基本信息。
    /// </summary>
    /// <param name="id">待更新作者的主键。</param>
    /// <param name="updateDto">
    /// 作者更新数据：FirstName 与 LastName 必填且最大长度为 50，YearOfBirth 可选且范围为 -2000 到 2026；
    /// DataAnnotations 校验失败时由 [ApiController] 自动返回 400。
    /// </param>
    /// <returns>
    /// 成功时返回 200 OK 及更新后的 <see cref="ReadAuthorDetailDto"/>；
    /// 作者不存在时返回 404 Not Found 的 ProblemDetails，其他服务层错误按类型映射。
    /// </returns>
    /// <remarks>
    /// 路由：PUT /api/authors/{id:int}；要求已认证的 Librarian 角色。
    /// 服务层加载作者及其图书（按 Id 升序），将 DTO 字段映射到作者实体后保存并返回详情，不修改作者 Id 与图书集合。
    /// </remarks>
    [HttpPut("{id:int}")]
    [ProducesResponseType(typeof(ReadAuthorDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ReadAuthorDetailDto>> Update(
        int id,
        UpdateAuthorDto updateDto)
    {
        // 受类级 Librarian 角色授权保护；[ApiController] 会先根据 DataAnnotations 校验 updateDto。
        var result = await authorsService.UpdateAsync(id, updateDto);

        if (result.IsError)
        {
            // 作者不存在时服务层返回 NotFound 类型错误，映射为 404 ProblemDetails。
            return Problem(result.FirstError);
        }

        return Ok(result.Value);
    }

    /// <summary>
    /// 使用 JSON Patch 文档对指定作者执行局部更新。
    /// </summary>
    /// <param name="id">待局部更新作者的主键。</param>
    /// <param name="patchDocument">
    /// JSON Patch 操作文档，路径需指向 <see cref="PatchAuthorDto"/> 的属性（例如 /firstName、/lastName、/yearOfBirth）。
    /// </param>
    /// <returns>
    /// 成功时返回 200 OK 及更新后的 <see cref="ReadAuthorDetailDto"/>；
    /// 补丁无法应用或应用结果不符合 DTO 约束时返回 400 ValidationProblemDetails；
    /// 作者不存在返回 404 Not Found，其他服务层错误返回对应 ProblemDetails。
    /// </returns>
    /// <remarks>
    /// 路由：PATCH /api/authors/{id:int}；要求已认证的 Librarian 角色，且 [Consumes] 限定请求 Content-Type 为 application/json-patch+json。
    /// 进入 action 后先校验补丁文档，再交由服务层加载现有作者（含按 Id 排序的图书），把补丁应用到当前值的 PatchAuthorDto 副本，
    /// 映射回实体并保存；支持 JSON Patch 的增删改、移动、复制与测试等标准操作语义。
    /// </remarks>
    [HttpPatch("{id:int}")]
    [Consumes("application/json-patch+json")]
    [ProducesResponseType(typeof(ReadAuthorDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ReadAuthorDetailDto>> Patch(
       int id,
       JsonPatchDocument<PatchAuthorDto> patchDocument)
    {
        // 补丁文档可能包含非法路径、无法执行的操作，或应用后产生不满足 DataAnnotations 的字段值，先在默认 DTO 上试应用并校验。
        if(!IsPatchDocumentValid(patchDocument))
        {
            // ModelState 中已包含 JSON Patch 错误和 DataAnnotations 校验错误，返回 400 ValidationProblemDetails。
            return ValidationProblem(ModelState);
        }

        // 校验通过后由服务层对现有作者执行补丁；作者不存在或保存出错时按 ErrorOr 映射错误。
        var result = await authorsService.PatchAsync(id, patchDocument);

        if (result.IsError)
        {
            return Problem(result.FirstError);
        }

        return Ok(result.Value);
    }

    /// <summary>
    /// 删除指定作者；仅当该作者名下没有任何图书时允许删除。
    /// </summary>
    /// <param name="id">待删除作者的主键。</param>
    /// <returns>
    /// 成功时返回 204 No Content；
    /// 作者不存在返回 404 Not Found 的 ProblemDetails，存在关联图书时返回 409 Conflict 的 ProblemDetails。
    /// </returns>
    /// <remarks>
    /// 路由：DELETE /api/authors/{id:int}；要求已认证的 Librarian 角色。
    /// 服务层先加载作者及其图书；若 Books 非空则返回 AuthorHasBooks（Conflict 类型），避免破坏图书-作者关联或触发外键约束失败，
    /// 确认无关联后才移除作者并保存。
    /// </remarks>
    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult> Delete(int id)
    {
        // 受类级 Librarian 角色授权保护；服务层负责判断作者是否存在以及是否仍有关联图书。
        var result = await authorsService.DeleteAsync(id);

        if (result.IsError)
        {
            // AuthorNotFound 映射为 404，AuthorHasBooks 映射为 409，均由基类 Problem 转换为 ProblemDetails。
            return Problem(result.FirstError);
        }

        // 删除成功后返回不含响应体的 204 No Content。
        return NoContent();
    }

    /// <summary>
    /// 校验 JSON Patch 文档能否应用到 <see cref="PatchAuthorDto"/>，并验证应用后的 DTO 是否满足 DataAnnotations 约束。
    /// </summary>
    /// <param name="patchDocument">待校验的 JSON Patch 文档。</param>
    /// <returns>
    /// 补丁应用与模型校验均通过时返回 true；
    /// 否则将错误写入 <see cref="ControllerBase.ModelState"/> 并返回 false。
    /// </returns>
    /// <remarks>
    /// 该方法在全新的空 <see cref="PatchAuthorDto"/> 上试应用补丁，而不是在作者现有数据上应用：
    /// ApplyTo 的错误回调会把 JSON Patch 自身错误按受影响对象的类型名加入 ModelState，
    /// 随后 TryValidateModel 触发 DTO 上的 DataAnnotations 校验并把校验错误合并到 ModelState，
    /// 调用方据此通过 ValidationProblem 返回完整的 400 错误信息。
    /// </remarks>
    private bool IsPatchDocumentValid(JsonPatchDocument<PatchAuthorDto> patchDocument)
    {
        var patchDto = new PatchAuthorDto();
        // 先在新建的默认 DTO 上应用补丁，并将 JSON Patch 产生的错误以受影响对象的类型名作为键加入 ModelState。
        patchDocument.ApplyTo(
            patchDto,
            jsonPatchError => ModelState.AddModelError(
                jsonPatchError.AffectedObject.GetType().Name,
                jsonPatchError.ErrorMessage));

        // 再执行 DataAnnotations 校验；其校验错误同样写入 ModelState，最终结果决定补丁文档是否有效。
        return TryValidateModel(patchDto);
    }
}
