using LibraryManagement.Api.DTOs.Loans;
using LibraryManagement.Api.Entities;
using LibraryManagement.Api.Extensions;
using LibraryManagement.Api.RequestParameters;
using LibraryManagement.Api.RequestParameters.Enums;
using LibraryManagement.Api.Services.Contracts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LibraryManagement.Api.Controllers;

/// <summary>
/// 借阅控制器：面向图书管理员提供借阅记录的查询、筛选分页、创建借阅以及归还操作。
/// </summary>
/// <param name="loansService">借阅业务服务，负责借阅查询、创建时的日期/图书/会员/库存校验、可用副本扣减以及归还时的副本恢复。</param>
/// <remarks>
/// 路由模板为 api/[controller]，对应 /api/loans。类级 [Authorize(Roles = Roles.Librarian)] 对所有 action 生效，
/// 未认证请求返回 401，已认证但非 Librarian 角色的用户返回 403；本控制器没有匿名端点。
/// 控制器继承 <see cref="WebApiController"/>，通过基类 Problem 方法将服务层 ErrorOr 错误统一转换为 ProblemDetails。
/// </remarks>
[Authorize(Roles = Roles.Librarian)]
[ApiController]
[Route("api/[controller]")]
public class LoansController(
    ILoansService loansService) : WebApiController
{
    /// <summary>
    /// 按主键获取借阅记录详情。
    /// </summary>
    /// <param name="id">借阅记录主键；路由约束 {id:int} 要求其为整数。</param>
    /// <returns>
    /// 成功时返回 200 OK 及 <see cref="ReadLoanDto"/>；
    /// 借阅记录不存在时返回 404 Not Found 的 ProblemDetails。
    /// </returns>
    /// <remarks>
    /// 路由：GET /api/loans/{id:int}；仅已认证的 Librarian 角色可访问。
    /// 服务层加载关联的会员和图书，映射出的 DTO 包含图书标题、会员姓名、借阅/到期/归还日期，
    /// 以及根据 ReturnDate 和 DueDate 动态计算出的 Active、Returned 或 Overdue 状态。
    /// </remarks>
    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(ReadLoanDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ReadLoanDto>> GetById(int id)
    {
        // 类级授权要求已认证的 Librarian；服务层加载借阅记录及其会员、图书引用。
        var result = await loansService.GetByIdAsync(id);

        if (result.IsError)
        {
            // LoanNotFound 为 NotFound 类型，经基类映射为 404 ProblemDetails。
            return Problem(result.FirstError);
        }

        return Ok(result.Value);
    }

    /// <summary>
    /// 按条件筛选、排序并分页获取借阅记录列表。
    /// </summary>
    /// <param name="pagination">分页参数：pageNumber 默认 1 且最小为 1；pageSize 默认 10，并被钳制在 1 到 50 之间。</param>
    /// <param name="filteringParameters">可选过滤条件：loanStatus 按借阅状态筛选（Active、Returned、Overdue），bookId 按图书 Id 筛选，memberId 按会员 Id 筛选。</param>
    /// <param name="sortingParameters">可选排序条件：sortBy 支持 LoanDate 与 DueDate，未指定时按 Id 排序；sortDirection 默认为 Asc。</param>
    /// <returns>
    /// 成功时返回 200 OK 及当前页的 <see cref="ReadLoanDto"/> 列表；
    /// 响应头 X-Total-Count 与 X-Total-Pages 分别提供总记录数和总页数。
    /// </returns>
    /// <remarks>
    /// 路由：GET /api/loans；仅已认证的 Librarian 角色可访问。
    /// 服务层加载会员与图书导航属性，并应用过滤、排序（相同排序值时按借阅 Id 升序）与分页。
    /// 状态过滤以服务器当天日期为基准：Returned 表示已有归还日期；Overdue 表示未归还且到期日早于今天；
    /// Active 表示未归还且到期日不早于今天。
    /// </remarks>
    [HttpGet]
    [ProducesResponseType(typeof(List<ReadLoanDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<List<ReadLoanDto>>> GetAll(
        [FromQuery] PaginationParameters pagination,
        [FromQuery] LoanFilteringParameters filteringParameters,
        [FromQuery] SortingParameters<LoanSortBy> sortingParameters)
    {
        // 仅 Librarian 可访问；[FromQuery] 绑定分页、过滤与排序参数，PaginationParameters 的属性 setter 会自动钳制越界值。
        var result = await loansService.GetAllAsync(
            pagination,
            filteringParameters,
            sortingParameters);

        if (result.IsError)
        {
            return Problem(result.FirstError);
        }

        // 将总数和总页数写入 X-Total-Count / X-Total-Pages 响应头，响应体只返回当前页借阅记录。
        Response.AppendPaginationHeaders(result.Value);

        return Ok(result.Value.Items);
    }

    /// <summary>
    /// 为有效会员创建一笔图书借阅，并在成功时扣减一本可用副本。
    /// </summary>
    /// <param name="createDto">
    /// 借阅创建数据：BookId、MemberId、LoanDate、DueDate；DataAnnotations 或绑定校验失败时由 [ApiController] 自动返回 400。
    /// </param>
    /// <returns>
    /// 成功时返回 201 Created，响应体为 <see cref="ReadLoanDto"/>，Location 指向 GetById 路由；
    /// 借阅日期晚于到期日、图书不存在或会员不存在时返回 400 ProblemDetails；
    /// 图书无可借副本或会员已停用时返回 409 Conflict 的 ProblemDetails。
    /// </returns>
    /// <remarks>
    /// 路由：POST /api/loans；仅已认证的 Librarian 角色可访问。
    /// 服务层依次校验 LoanDate 不晚于 DueDate、图书存在、AvailableCopies 不为 0、会员存在且 IsActive 为 true，
    /// 随后创建借阅记录（ReturnDate 初始为 null）、将对应图书的 AvailableCopies 减一并保存。
    /// </remarks>
    [HttpPost]
    [ProducesResponseType(typeof(ReadLoanDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ReadLoanDto>> Create(CreateLoanDto createDto)
    {
        // 仅 Librarian 可访问；[ApiController] 先校验 DTO，服务层再按日期、图书、库存、会员、启用状态的顺序校验业务规则。
        var result = await loansService.CreateAsync(createDto);

        if (result.IsError)
        {
            // Validation 类错误（日期非法、图书或会员不存在）映射为 400；Conflict 类错误（无可用副本、会员停用）映射为 409。
            return Problem(result.FirstError);
        }

        // 使用当前控制器 GetById action 生成 Location 头，路由值为新借阅记录 Id，响应体为借阅详情。
        return CreatedAtAction(
            nameof(GetById),
            new { id = result.Value.Id },
            result.Value);
    }

    /// <summary>
    /// 归还指定借阅记录：将归还日期设为服务器当天日期，并恢复对应图书的一本可用副本。
    /// </summary>
    /// <param name="id">待归还借阅记录的主键。</param>
    /// <returns>
    /// 成功时返回 200 OK 及更新后的 <see cref="ReadLoanDto"/>（状态为 Returned）；
    /// 借阅记录不存在时返回 404 Not Found 的 ProblemDetails，已经归还时返回 409 Conflict 的 ProblemDetails。
    /// </returns>
    /// <remarks>
    /// 路由：PATCH /api/loans/{id:int}/return；仅已认证的 Librarian 角色可访问。
    /// 该 PATCH 是不接收请求体的状态迁移子资源操作，不使用 JSON Patch 文档。
    /// 服务层在记录未归还时写入 ReturnDate，并把对应图书的 AvailableCopies 加一；重复归还会被冲突错误拒绝。
    /// </remarks>
    [HttpPatch("{id:int}/return")]
    [ProducesResponseType(typeof(ReadLoanDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ReadLoanDto>> Return(int id)
    {
        // 仅 Librarian 可访问；该状态迁移端点不需要请求体，借阅记录 Id 来自路由。
        var result = await loansService.ReturnAsync(id);

        if (result.IsError)
        {
            // LoanNotFound 映射为 404；AlreadyReturned（Conflict 类型）映射为 409。
            return Problem(result.FirstError);
        }

        // 归还成功返回更新后的借阅详情，其中 Status 根据非空 ReturnDate 计算为 Returned。
        return Ok(result.Value);
    }
}
