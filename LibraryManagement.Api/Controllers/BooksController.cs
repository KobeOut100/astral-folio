using LibraryManagement.Api.DTOs.Books;
using LibraryManagement.Api.Entities;
using LibraryManagement.Api.Extensions;
using LibraryManagement.Api.RequestParameters;
using LibraryManagement.Api.RequestParameters.Enums;
using LibraryManagement.Api.Services.Contracts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LibraryManagement.Api.Controllers;

/// <summary>
/// 图书控制器：提供图书详情与分页列表的匿名查询，以及仅限图书管理员的新增、全量更新和删除接口。
/// </summary>
/// <param name="booksService">图书业务服务，负责图书查询、过滤/排序/分页、写入时的分类与作者校验、可用副本调整以及删除前的借阅记录检查。</param>
/// <remarks>
/// 路由模板为 api/[controller]，对应 /api/books。类级 [Authorize(Roles = Roles.Librarian)] 要求已认证的 Librarian 角色；
/// GetById 与 GetAll 上的 [AllowAnonymous] 会覆盖类级授权要求，允许匿名访问。
/// 控制器继承 <see cref="WebApiController"/>，通过基类 Problem 方法将服务层 ErrorOr 错误统一转换为 ProblemDetails。
/// </remarks>
[Authorize(Roles = Roles.Librarian)]
[ApiController]
[Route("api/[controller]")]
public class BooksController(
    IBooksService booksService) : WebApiController
{
    /// <summary>
    /// 按主键获取图书详情，包含分类名称和按作者 Id 升序排列的作者列表。
    /// </summary>
    /// <param name="id">图书主键；路由约束 {id:int} 要求其为整数。</param>
    /// <returns>
    /// 成功时返回 200 OK 及 <see cref="ReadBookDto"/>；
    /// 图书不存在时返回 404 Not Found 的 ProblemDetails。
    /// </returns>
    /// <remarks>
    /// 路由：GET /api/books/{id:int}；[AllowAnonymous] 覆盖类级授权要求，允许匿名访问。
    /// 服务层加载图书的分类与作者导航属性，图书不存在时返回 BookNotFound（NotFound 类型）。
    /// </remarks>
    [AllowAnonymous]
    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(ReadBookDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ReadBookDto>> GetById(int id)
    {
        // [AllowAnonymous] 覆盖类级授权要求，该查询不要求携带 JWT。
        var result = await booksService.GetByIdAsync(id);

        if (result.IsError)
        {
            // 图书不存在时服务层返回 NotFound 类型错误，映射为 404 ProblemDetails。
            return Problem(result.FirstError);
        }

        return Ok(result.Value);
    }

    /// <summary>
    /// 按条件筛选、排序并分页获取图书列表。
    /// </summary>
    /// <param name="pagination">分页参数：pageNumber 默认 1 且最小为 1；pageSize 默认 10，并被钳制在 1 到 50 之间。</param>
    /// <param name="filteringParameters">可选过滤条件：title 按标题做大小写不敏感的包含匹配，categoryId 按分类 Id 筛选，authorId 按作者 Id 筛选。</param>
    /// <param name="sortingParameters">可选排序条件：sortBy 支持 AvailableCopies 与 Title，未指定时按 Id 排序；sortDirection 默认为 Asc。</param>
    /// <returns>
    /// 成功时返回 200 OK 及当前页的 <see cref="ReadBookDto"/> 列表；
    /// 响应头 X-Total-Count 与 X-Total-Pages 分别提供总记录数和总页数。
    /// </returns>
    /// <remarks>
    /// 路由：GET /api/books；[AllowAnonymous] 允许匿名访问。
    /// 服务层加载分类和按作者 Id 排序的作者集合，应用过滤、排序（相同排序值时按图书 Id 升序）与分页；
    /// 响应体只包含当前页条目，不返回分页包装对象。
    /// </remarks>
    [AllowAnonymous]
    [HttpGet]
    [ProducesResponseType(typeof(List<ReadBookDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<List<ReadBookDto>>> GetAll(
        [FromQuery] PaginationParameters pagination,
        [FromQuery] BookFilteringParameters filteringParameters,
        [FromQuery] SortingParameters<BookSortBy> sortingParameters)
    {
        // 匿名可访问；[FromQuery] 分别绑定分页、过滤与排序参数，PaginationParameters 的属性 setter 会自动钳制越界值。
        var result = await booksService.GetAllAsync(
            pagination,
            filteringParameters,
            sortingParameters);

        if (result.IsError)
        {
            return Problem(result.FirstError);
        }

        // 将总数和总页数写入 X-Total-Count / X-Total-Pages 响应头，响应体仅返回当前页图书列表。
        Response.AppendPaginationHeaders(result.Value);
        return Ok(result.Value.Items);
    }

    /// <summary>
    /// 新增图书，并将可用副本数初始化为总副本数。
    /// </summary>
    /// <param name="createDto">
    /// 图书创建数据：Title 必填且最大长度为 200，TotalCopies 范围为 0 到 int.MaxValue，CategoryId 至少为 1，
    /// AuthorIds 至少包含一个作者 Id；DataAnnotations 校验失败时由 [ApiController] 自动返回 400。
    /// </param>
    /// <returns>
    /// 成功时返回 201 Created，响应体为 <see cref="ReadBookDto"/>，Location 指向 GetById 路由；
    /// 分类不存在或作者 Id 无效时返回 400 ProblemDetails，其他服务层错误按类型映射。
    /// </returns>
    /// <remarks>
    /// 路由：POST /api/books；要求已认证的 Librarian 角色。
    /// 服务层校验分类存在，并对 AuthorIds 去重后校验所有作者均存在；创建时 AvailableCopies 等于 TotalCopies，
    /// 并关联已加载的作者集合（按作者 Id 升序）。
    /// </remarks>
    [HttpPost]
    [ProducesResponseType(typeof(ReadBookDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<ReadBookDto>> Create(CreateBookDto createDto)
    {
        // 受类级 Librarian 角色授权保护；请求 DTO 的 DataAnnotations 校验由 [ApiController] 在进入方法前完成。
        var result = await booksService.CreateAsync(createDto);

        if(result.IsError)
        {
            // 分类不存在或作者 Id 无效会返回 Validation 类型错误，经基类映射为 400 ProblemDetails。
            return Problem(result.FirstError);
        }

        // 根据当前控制器 GetById action 的路由生成 Location 头，路由值为新图书 Id，响应体为图书详情。
        return CreatedAtAction(
            nameof(GetById),
            new { id = result.Value.Id },
            result.Value);
    }

    /// <summary>
    /// 全量更新指定图书的标题、分类、作者和总副本数。
    /// </summary>
    /// <param name="id">待更新图书的主键。</param>
    /// <param name="updateDto">
    /// 图书更新数据：Title 必填且最大长度为 200，TotalCopies 范围为 0 到 int.MaxValue，CategoryId 至少为 1，
    /// AuthorIds 至少包含一个作者 Id；DataAnnotations 校验失败时由 [ApiController] 自动返回 400。
    /// </param>
    /// <returns>
    /// 成功时返回 200 OK 及更新后的 <see cref="ReadBookDto"/>；
    /// 图书不存在返回 404 ProblemDetails，分类或作者无效返回 400 ProblemDetails，
    /// 缩减总副本数低于当前在借数量时返回 409 ProblemDetails，其他服务层错误按类型映射。
    /// </returns>
    /// <remarks>
    /// 路由：PUT /api/books/{id:int}；要求已认证的 Librarian 角色。
    /// 服务层校验新分类与作者集合，并按新旧总副本数差值调整 AvailableCopies：增加时直接增加可用副本，
    /// 减少时统计未归还借阅（ReturnDate 为 null）数量，若新总数小于在借数量则返回 NotEnoughAvailableCopies（Conflict 类型）。
    /// 注意：当前 action 的 ProducesResponseType 未声明 409，但服务层实际可能返回该冲突。
    /// </remarks>
    [HttpPut("{id:int}")]
    [ProducesResponseType(typeof(ReadBookDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ReadBookDto>> Update(int id, UpdateBookDto updateDto)
    {
        // 受类级 Librarian 角色授权保护；[ApiController] 会先根据 DataAnnotations 校验 updateDto。
        var result = await booksService.UpdateAsync(id, updateDto);

        if (result.IsError)
        {
            // 服务层可能返回 NotFound（404）、Validation（400）或 NotEnoughAvailableCopies（409），均由基类映射。
            return Problem(result.FirstError);
        }

        return Ok(result.Value);
    }

    /// <summary>
    /// 删除指定图书；仅当该图书没有任何借阅记录时允许删除。
    /// </summary>
    /// <param name="id">待删除图书的主键。</param>
    /// <returns>
    /// 成功时返回 204 No Content；
    /// 图书不存在返回 404 Not Found 的 ProblemDetails，存在关联借阅记录返回 409 Conflict 的 ProblemDetails。
    /// </returns>
    /// <remarks>
    /// 路由：DELETE /api/books/{id:int}；要求已认证的 Librarian 角色。
    /// 服务层先检查是否存在 BookId 等于该图书 Id 的借阅记录，存在则返回 HasLoans（Conflict 类型），
    /// 以保留借阅历史并避免外键约束失败；确认无借阅后才移除图书并保存。
    /// 注意：当前 action 的 409 ProducesResponseType 未指定 ProblemDetails 类型，实际冲突响应由基类返回 ProblemDetails。
    /// </remarks>
    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult> Delete(int id)
    {
        // 受类级 Librarian 角色授权保护；服务层负责判断图书不存在（404）与仍有关联借阅记录（409）。
        var result = await booksService.DeleteAsync(id);

        if(result.IsError)
        {
            // BookNotFound 映射为 404，HasLoans 映射为 409，均由基类 Problem 转换为 ProblemDetails。
            return Problem(result.FirstError);
        }

        // 删除成功后返回不含响应体的 204 No Content。
        return NoContent();
    }
}
