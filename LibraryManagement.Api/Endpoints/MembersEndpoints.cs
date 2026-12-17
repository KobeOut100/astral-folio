using LibraryManagement.Api.DataAccess;
using LibraryManagement.Api.DTOs.Loans;
using LibraryManagement.Api.DTOs.Members;
using LibraryManagement.Api.Entities;
using LibraryManagement.Api.Errors;
using LibraryManagement.Api.Extensions;
using LibraryManagement.Api.Filters;
using LibraryManagement.Api.Mapping;
using LibraryManagement.Api.RequestParameters;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace LibraryManagement.Api.Endpoints;

/// <summary>
/// 会员资源的 Minimal API 端点映射与处理逻辑，路由前缀为 /api/members。
/// </summary>
/// <remarks>
/// 采用 Minimal API 风格：处理函数直接使用 <see cref="LibraryDbContext"/> 与映射器，返回 TypedResults/Results 联合类型；
/// PUT 通过 <see cref="ValidationFilter{T}"/> 执行 FluentValidation 校验，各端点通过 RequireAuthorization 单独配置授权。
/// 除 GET /api/members/{id:int}/loans 仅要求已认证、并在处理函数内按 Librarian 或本人规则校验外，其余端点均要求 Librarian 角色。
/// 会员注册由 AuthenticationController 的 register 端点完成；本类负责会员档案的查询、姓名更新、停用（软删除）与恢复。
/// 业务错误由 <see cref="MemberErrors"/> 返回 ProblemHttpResult（404、409、403），校验失败返回 400 ValidationProblemDetails。
/// </remarks>
public static class MembersEndpoints
{
    /// <summary>
    /// 注册会员资源的所有 HTTP 端点，并配置路由名称、授权策略与 OpenAPI 问题响应元数据。
    /// </summary>
    /// <param name="app">用于注册路由的端点路由构建器。</param>
    /// <returns>无返回值；端点直接映射到应用的请求管道。</returns>
    /// <remarks>
    /// 映射内容：GET /api/members/{id:int}（命名路由 GetMemberById，Librarian，404 问题响应）；
    /// GET /api/members/（Librarian，分页）；GET /api/members/{id:int}/loans（仅要求已认证，处理函数内再判断 Librarian 或本人）；
    /// PUT /api/members/{id:int}（ValidationFilter&lt;UpdateMemberDto&gt;，Librarian）；
    /// DELETE /api/members/{id:int}（Librarian，检查在借后停用）；
    /// PATCH /api/members/{id:int}/restore（Librarian，重新启用）。
    /// 命名路由 GetMemberById 同时被认证控制器的会员注册端点用于生成 Location 响应头。
    /// </remarks>
    public static void MapMemberEndpoints(
        this IEndpointRouteBuilder app)
    {
        // MapGroup 只统一路由前缀与 OpenAPI 标签，不附加授权；每个端点通过 RequireAuthorization 单独声明访问策略。
        var group = app
            .MapGroup("/api/members")
            .WithTags("Members");

        // 命名路由 GetMemberById 供注册接口的 CreatedAtRoute 生成 Location 头，并配置为仅 Librarian 可访问。
        group.MapGet("/{id:int}", GetById)
            .WithName("GetMemberById")
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(Roles.Librarian);

        // 会员列表仅 Librarian 可访问，响应分页元数据通过响应头返回。
        group.MapGet("/", GetAll)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .RequireAuthorization(Roles.Librarian);

        // 借阅记录查询只要求登录：Librarian 可查看任意会员，其他角色只能在处理函数中访问与当前用户关联的本人记录。
        group.MapGet("/{id:int}/loans", GetLoans)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization();

        // PUT 需要请求体，挂载 FluentValidation 端点过滤器校验 UpdateMemberDto，并要求 Librarian 角色。
        group.MapPut("/{id:int}", Update)
            .AddEndpointFilter<ValidationFilter<UpdateMemberDto>>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(Roles.Librarian);

        // DELETE 执行的是停用（软删除）而非物理删除；处理函数会在存在未归还借阅时返回 409。
        group.MapDelete("/{id:int}", Delete)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireAuthorization(Roles.Librarian);

        // PATCH /restore 不接收请求体也不使用 JSON Patch，仅把 IsActive 重新设为 true，并要求 Librarian 角色。
        group.MapPatch("/{id:int}/restore", Restore)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(Roles.Librarian);
    }

    /// <summary>
    /// 按主键查询会员档案。
    /// </summary>
    /// <param name="id">路由中的会员主键。</param>
    /// <param name="dbContext">EF Core 数据库上下文，从依赖注入解析。</param>
    /// <param name="mapper">会员实体到 <see cref="ReadMemberDto"/> 的映射器。</param>
    /// <returns>
    /// 找到会员时返回 200 OK 及 <see cref="ReadMemberDto"/>；
    /// 不存在时返回 404 Not Found 的 <see cref="ProblemHttpResult"/>。
    /// </returns>
    /// <remarks>
    /// 路由：GET /api/members/{id:int}，要求已认证的 Librarian 角色，命名路由为 GetMemberById。
    /// 返回的 <see cref="ReadMemberDto"/> 仅包含 Id、FirstName、LastName、IsActive，
    /// 不暴露 Identity 的 UserId、登录邮箱或借阅集合。
    /// </remarks>
    private static async Task<Results<Ok<ReadMemberDto>, ProblemHttpResult>> GetById(
        int id,
        LibraryDbContext dbContext,
        MemberMapper mapper)
    {
        // 按主键查找会员档案；未命中时返回 MemberErrors.NotFound 构造的 404 ProblemHttpResult。
        var member = await dbContext.Members.FindAsync(id);

        if (member is null)
        {
            return MemberErrors.NotFound(id);
        }

        // 映射为只读 DTO（不包含 UserId、登录邮箱与 Loans 导航集合）并返回 200 OK。
        return TypedResults.Ok(mapper.ToReadDto(member));
    }

    /// <summary>
    /// 分页获取会员档案列表，按会员 Id 升序排列。
    /// </summary>
    /// <param name="dbContext">EF Core 数据库上下文，从依赖注入解析。</param>
    /// <param name="httpContext">当前 HTTP 上下文，用于向响应头写入分页元数据。</param>
    /// <param name="mapper">会员实体到 <see cref="ReadMemberDto"/> 的映射器。</param>
    /// <param name="pageNumber">可选查询参数 pageNumber，未提供时默认为 1；构造分页参数后会被钳制为不小于 1。</param>
    /// <param name="pageSize">可选查询参数 pageSize，未提供时默认为 10；构造分页参数后会被钳制在 1 到 50 之间。</param>
    /// <returns>
    /// 返回 200 OK 及当前页的 <see cref="ReadMemberDto"/> 列表，
    /// 并在响应头附带 X-Total-Count 与 X-Total-Pages。
    /// </returns>
    /// <remarks>
    /// 路由：GET /api/members/，要求已认证的 Librarian 角色。
    /// 列表包含启用和已停用（软删除）的会员，按会员 Id 升序分页；响应体只返回当前页条目。
    /// </remarks>
    private static async Task<Ok<List<ReadMemberDto>>> GetAll(
        LibraryDbContext dbContext,
        HttpContext httpContext,
        MemberMapper mapper,
        int pageNumber = PaginationParameters.DefaultPageNumber,
        int pageSize = PaginationParameters.DefaultPageSize)
    {
        // pageNumber/pageSize 从查询字符串绑定，缺省时使用分页常量；构造分页参数对象时属性 setter 会钳制越界值。
        var pagination = new PaginationParameters
        {
            PageNumber = pageNumber,
            PageSize = pageSize
        };

        // 查询全部会员（包括已停用会员）并按 Id 升序排列，以稳定顺序执行分页和 DTO 映射。
        var query = dbContext
            .Members
            .OrderBy(member => member.Id);

        var pagedResult = await query.ToPagedResult(
            pagination,
            member => mapper.ToReadDto(member));

        // 将总数和总页数写入 X-Total-Count / X-Total-Pages 响应头，响应体只输出当前页会员。
        httpContext.Response.AppendPaginationHeaders(pagedResult);

        return TypedResults.Ok(pagedResult.Items);
    }

    /// <summary>
    /// 获取指定会员的全部借阅记录：Librarian 可查看任意会员，其他已认证用户只能查看与当前登录用户关联的本人记录。
    /// </summary>
    /// <param name="id">路由中的会员主键。</param>
    /// <param name="dbContext">EF Core 数据库上下文，从依赖注入解析。</param>
    /// <param name="mapper">借阅实体到 <see cref="ReadLoanDto"/> 的映射器。</param>
    /// <param name="claimsPrincipal">当前请求的认证主体，由框架从当前请求用户绑定。</param>
    /// <returns>
    /// 会员存在且调用者有权访问时，返回 200 OK 及该会员的 <see cref="ReadLoanDto"/> 列表
    /// （按借阅日期倒序，日期相同再按借阅 Id 倒序）；
    /// 会员不存在返回 404 Not Found 的 <see cref="ProblemHttpResult"/>；
    /// 已认证的非 Librarian 用户访问他人会员记录时返回 403 Forbidden 的 <see cref="ProblemHttpResult"/>。
    /// </returns>
    /// <remarks>
    /// 路由：GET /api/members/{id:int}/loans；RequireAuthorization() 仅要求已认证，未携带有效令牌时由框架返回 401。
    /// 权限规则：调用者拥有 Librarian 角色时可访问任意会员；否则从 ClaimTypes.NameIdentifier 读取当前用户 Id，
    /// 必须与 Member.UserId（关联的 Identity 用户 Id）相等。该列表不分页，响应不附加分页头。
    /// 实现先查询会员是否存在再校验归属，因此未授权用户访问存在与不存在的会员 Id 会分别得到 403 与 404。
    /// </remarks>
    private static async Task<Results<Ok<List<ReadLoanDto>>, ProblemHttpResult>> GetLoans(
        int id,
        LibraryDbContext dbContext,
        LoanMapper mapper,
        ClaimsPrincipal claimsPrincipal)
    {
        // 先确认会员档案存在，不存在时统一返回 404；随后再校验当前用户是否有权访问该会员的借阅记录。
        var member = await dbContext.Members.FindAsync(id);

        if (member is null)
        {
            return MemberErrors.NotFound(id);
        }

        // 当前登录用户 Id 从 ClaimTypes.NameIdentifier 声明读取，Member.UserId 是指向 Identity 用户的一对一外键。
        var currentUserId = claimsPrincipal.FindFirstValue(ClaimTypes.NameIdentifier);
        var isLibrarian = claimsPrincipal.IsInRole(Roles.Librarian);

        // Librarian 可查看任意会员；其他已认证用户只能查看 UserId 等于当前用户 Id 的会员，否则返回 403。
        if(!isLibrarian && member.UserId != currentUserId)
        {
            return MemberErrors.Forbidden();
        }

        // 加载该会员的借阅记录及关联图书、会员信息；按借阅日期倒序、同日再按借阅 Id 倒序，保证最新记录在前。
        var loans = await dbContext.Loans
            .Include(loan => loan.Book)
            .Include(loan => loan.Member)
            .Where(loan => loan.MemberId == id)
            .OrderByDescending(loan => loan.LoanDate)
            .ThenByDescending(loan => loan.Id)
            .ToListAsync();

        // 映射为 ReadLoanDto（含图书标题、会员姓名、日期及动态计算的借阅状态）并返回 200 OK，不附加分页头。
        var loanDtos = loans.Select(loan => mapper.ToReadDto(loan)).ToList();

        return TypedResults.Ok(loanDtos);
    }

    /// <summary>
    /// 全量更新指定会员的姓名信息；只修改 Member 档案，不修改登录邮箱、密码或启用状态。
    /// </summary>
    /// <param name="id">路由中的待更新会员主键。</param>
    /// <param name="updateDto">JSON 请求体中的会员更新数据；ValidationFilter&lt;UpdateMemberDto&gt; 先校验 FirstName 与 LastName 非空且不超过 50 个字符。</param>
    /// <param name="dbContext">EF Core 数据库上下文，从依赖注入解析。</param>
    /// <param name="mapper">会员映射器，用于把姓名写入实体并转换为只读 DTO。</param>
    /// <returns>
    /// 成功时返回 200 OK 及更新后的 <see cref="ReadMemberDto"/>；
    /// 会员不存在返回 404 Not Found 的 <see cref="ProblemHttpResult"/>；校验失败由端点过滤器返回 400。
    /// </returns>
    /// <remarks>
    /// 路由：PUT /api/members/{id:int}；需要已认证的 Librarian 角色，并在处理函数前经过 ValidationFilter&lt;UpdateMemberDto&gt; 校验。
    /// 映射器更新实体时忽略 Id、IsActive、Loans 与 UserId，因此不会改变会员启用状态或与 Identity 用户的关联。
    /// </remarks>
    private static async Task<Results<Ok<ReadMemberDto>, ProblemHttpResult>> Update(
        int id,
        UpdateMemberDto updateDto,
        LibraryDbContext dbContext,
        MemberMapper mapper)
    {
        // 按主键加载会员档案；不存在时返回 404，而不是新增会员。
        var existingMember = await dbContext.Members.FindAsync(id);

        if (existingMember is null)
        {
            return MemberErrors.NotFound(id);
        }

        // 仅把 FirstName 与 LastName 写入已跟踪实体（Mapper 忽略 Id、IsActive、Loans、UserId），保存后返回 200 与最新 DTO。
        mapper.UpdateEntity(updateDto, existingMember);

        await dbContext.SaveChangesAsync();

        return TypedResults.Ok(mapper.ToReadDto(existingMember));
    }

    /// <summary>
    /// 停用指定会员（软删除）：确认没有未归还借阅后，将 IsActive 设为 false，而不是物理删除会员或其 Identity 用户。
    /// </summary>
    /// <param name="id">路由中的待停用会员主键。</param>
    /// <param name="dbContext">EF Core 数据库上下文，从依赖注入解析。</param>
    /// <returns>
    /// 成功停用返回 204 No Content；
    /// 存在未归还借阅（ReturnDate 为 null）时返回 409 Conflict 的 <see cref="ProblemHttpResult"/>；
    /// 会员不存在时返回 404 Not Found 的 <see cref="ProblemHttpResult"/>。
    /// </returns>
    /// <remarks>
    /// 路由：DELETE /api/members/{id:int}；需要已认证的 Librarian 角色。
    /// 处理函数先检查该会员是否存在任何未归还借阅（不区分是否已逾期），存在则拒绝停用；否则复用 SetMemberActiveStatus 写入 IsActive=false。
    /// 停用不会删除 Identity 用户或取消其角色，但会阻止后续为该会员创建新借阅；在无未归还借阅的前提下，对已停用会员再次调用仍返回 204。
    /// </remarks>
    private static async Task<Results<NoContent, ProblemHttpResult>> Delete(
        int id,
        LibraryDbContext dbContext)
    {
        // 仅当会员没有任何未归还借阅（ReturnDate 为 null）时才允许停用；有在借记录时返回 409。
        var hasActiveLoans = await dbContext.Loans.AnyAsync(
            loan => loan.MemberId == id &&
                    loan.ReturnDate == null);  

        if(hasActiveLoans)
        {
            return MemberErrors.HasActiveLoans(id);
        }

        // 没有未归还借阅时复用状态设置方法：会员不存在会由该方法返回 404，否则把 IsActive 设为 false 并返回 204。
        return await SetMemberActiveStatus(id, false, dbContext);
    }

    /// <summary>
    /// 重新启用指定会员：将 IsActive 设为 true。
    /// </summary>
    /// <param name="id">路由中的待恢复会员主键。</param>
    /// <param name="dbContext">EF Core 数据库上下文，从依赖注入解析。</param>
    /// <returns>
    /// 成功返回 204 No Content；
    /// 会员不存在返回 404 Not Found 的 <see cref="ProblemHttpResult"/>。
    /// </returns>
    /// <remarks>
    /// 路由：PATCH /api/members/{id:int}/restore；需要已认证的 Librarian 角色。
    /// 该 PATCH 是不接收请求体的状态恢复子资源操作，不使用 JSON Patch 文档；对已启用会员重复调用同样会保存并返回 204。
    /// </remarks>
    private static async Task<Results<NoContent, ProblemHttpResult>> Restore(
        int id,
        LibraryDbContext dbContext)
    {
        // 复用共享辅助方法将会员 IsActive 设为 true；会员不存在时返回 404，成功则返回 204。
        return await SetMemberActiveStatus(id, true, dbContext);
    }

    /// <summary>
    /// 更新指定会员的启用状态并持久化，是 Delete（停用）与 Restore（恢复）共享的私有辅助方法。
    /// </summary>
    /// <param name="id">目标会员主键。</param>
    /// <param name="isActive">目标启用状态：false 表示停用，true 表示重新启用。</param>
    /// <param name="dbContext">EF Core 数据库上下文。</param>
    /// <returns>
    /// 会员存在并成功保存时返回 204 No Content；
    /// 会员不存在时返回 404 Not Found 的 <see cref="ProblemHttpResult"/>。
    /// </returns>
    /// <remarks>
    /// 仅修改 Member.IsActive 字段并调用 SaveChangesAsync，不触碰 Identity 用户、角色、借阅记录或会员与 Identity 用户的一对一关联。
    /// </remarks>
    private static async Task<Results<NoContent, ProblemHttpResult>> SetMemberActiveStatus(
        int id,
        bool isActive,
        LibraryDbContext dbContext)
    {
        // 加载已跟踪的会员实体；不存在时返回 404，不再继续修改。
        var member = await dbContext.Members.FindAsync(id);

        if (member is null)
        {
            return MemberErrors.NotFound(id);
        }

        // 设置目标启用状态并保存变更，最后返回不含响应体的 204 No Content。
        member.IsActive = isActive;
        await dbContext.SaveChangesAsync();

        return TypedResults.NoContent();
    }
}
