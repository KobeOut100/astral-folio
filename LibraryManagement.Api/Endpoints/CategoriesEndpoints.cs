using FluentValidation;
using LibraryManagement.Api.DataAccess;
using LibraryManagement.Api.DTOs.Books;
using LibraryManagement.Api.DTOs.Categories;
using LibraryManagement.Api.Entities;
using LibraryManagement.Api.Errors;
using LibraryManagement.Api.Extensions;
using LibraryManagement.Api.Filters;
using LibraryManagement.Api.Mapping;
using LibraryManagement.Api.RequestParameters;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace LibraryManagement.Api.Endpoints;

/// <summary>
/// 分类资源的 Minimal API 端点映射与处理逻辑，路由前缀为 /api/categories。
/// </summary>
/// <remarks>
/// 采用 Minimal API 风格：处理函数直接依赖 <see cref="LibraryDbContext"/> 与映射器，
/// 返回结果使用 TypedResults/Results 联合类型（如 Results&lt;Ok&lt;ReadCategoryDto&gt;, ProblemHttpResult&gt;），
/// 写操作通过端点过滤器 <see cref="ValidationFilter{T}"/> 执行 FluentValidation 校验，并通过 RequireAuthorization 配置角色授权。
/// 三个 GET 端点未配置授权要求，允许匿名访问；POST、PUT、DELETE 要求已认证的 Librarian 角色。
/// 业务错误由 <see cref="CategoryErrors"/> 返回 ProblemHttpResult，校验过滤器失败则返回 400 ValidationProblemDetails。
/// </remarks>
public static class CategoriesEndpoints
{
    /// <summary>
    /// 注册分类资源的所有 HTTP 端点，并配置路由名称、OpenAPI 元数据、验证过滤器与授权策略。
    /// </summary>
    /// <param name="app">用于注册路由的端点路由构建器。</param>
    /// <returns>无返回值；端点直接映射到应用的请求管道。</returns>
    /// <remarks>
    /// 映射内容：GET /api/categories/{id:int}（命名路由 GetCategoryById，匿名，声明 404 问题响应）；
    /// GET /api/categories/（匿名）；GET /api/categories/{id:int}/books（匿名分页，声明 404 问题响应）；
    /// POST /api/categories/（ValidationFilter&lt;CreateCategoryDto&gt;，声明 400/401/403/409，要求 Librarian）；
    /// PUT /api/categories/{id:int}（ValidationFilter&lt;UpdateCategoryDto&gt;，声明 400/401/403/404/409，要求 Librarian）；
    /// DELETE /api/categories/{id:int}（声明 401/403/404/409，要求 Librarian）。
    /// RequireAuthorization(Roles.Librarian) 使用 Program.cs 中注册的同名授权策略，该策略要求调用者属于 Librarian 角色。
    /// </remarks>
    public static void MapCategoryEndpoints(
        this IEndpointRouteBuilder app)
    {
        // MapGroup 只统一路由前缀与 OpenAPI 标签；标签本身不施加授权，因此未单独配置授权的 GET 端点允许匿名访问。
        var group = app
            .MapGroup("/api/categories")
            .WithTags("Categories");

        // 命名路由 GetCategoryById 既用于 OpenAPI 文档，也供创建端点的 CreatedAtRoute 生成 Location 响应头。
        group.MapGet("/{id:int}", GetById)
            .WithName("GetCategoryById")
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapGet("/", GetAll);

        // 分类下的图书记录查询需要先确认分类存在，因此声明 404 问题响应元数据。
        group.MapGet("/{id:int}/books", GetBooksByCategory)
            .ProducesProblem(StatusCodes.Status404NotFound);

        // 写操作仅允许 Librarian；POST 请求体先经过 FluentValidation 端点过滤器，未通过时直接返回 400。
        group.MapPost("/", Create)
            .AddEndpointFilter<ValidationFilter<CreateCategoryDto>>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireAuthorization(Roles.Librarian);

        // PUT 同时挂载请求体校验过滤器与 Librarian 授权策略，并声明名称冲突等可能的问题响应。
        group.MapPut("/{id:int}", Update)
            .AddEndpointFilter<ValidationFilter<UpdateCategoryDto>>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireAuthorization(Roles.Librarian);

        // DELETE 没有请求体，因此不挂验证过滤器，仅配置 Librarian 授权及问题响应元数据。
        group.MapDelete("/{id:int}", Delete)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireAuthorization(Roles.Librarian);
    }

    /// <summary>
    /// 按主键查询分类。
    /// </summary>
    /// <param name="id">路由中的分类主键。</param>
    /// <param name="dbContext">EF Core 数据库上下文，从依赖注入解析。</param>
    /// <param name="mapper">分类实体到 <see cref="ReadCategoryDto"/> 的映射器。</param>
    /// <returns>
    /// 找到分类时返回 200 OK 及 <see cref="ReadCategoryDto"/>；
    /// 不存在时返回 404 Not Found 的 <see cref="ProblemHttpResult"/>。
    /// </returns>
    /// <remarks>
    /// 路由：GET /api/categories/{id:int}，匿名可访问，命名路由为 GetCategoryById。
    /// 使用 FindAsync 按主键查找实体；未找到时返回 CategoryErrors.NotFound 构造的问题响应。
    /// </remarks>
    private static async Task<Results<Ok<ReadCategoryDto>, ProblemHttpResult>> GetById(
        int id,
        LibraryDbContext dbContext,
        CategoryMapper mapper)
    {
        // FindAsync 优先按主键定位分类；未命中时返回 CategoryErrors.NotFound 构造的 404 ProblemHttpResult。
        var category = await dbContext.Categories.FindAsync(id);

        if (category is null)
        {
            return CategoryErrors.NotFound(id);
        }

        // 命中后将已跟踪的分类实体映射为只读 DTO，并返回 200 OK。
        return TypedResults.Ok(mapper.ToReadDto(category));
    }

    /// <summary>
    /// 获取全部分类，按分类名称升序排列。
    /// </summary>
    /// <param name="dbContext">EF Core 数据库上下文，从依赖注入解析。</param>
    /// <param name="mapper">分类实体到 <see cref="ReadCategoryDto"/> 的映射器。</param>
    /// <returns>返回 200 OK 及按分类名称排序的 <see cref="ReadCategoryDto"/> 列表。</returns>
    /// <remarks>
    /// 路由：GET /api/categories/，匿名可访问；该端点不分页，直接返回全部分类。
    /// </remarks>
    private static async Task<Ok<List<ReadCategoryDto>>> GetAll(
        LibraryDbContext dbContext,
        CategoryMapper mapper)
    {
        // 在数据库中按名称升序加载全部分类，再在内存中逐个映射为只读 DTO；该端点不进行分页。
        var categories = await dbContext
            .Categories
            .OrderBy(category => category.Name)
            .ToListAsync();

        var readDtos = categories
            .Select(mapper.ToReadDto)
            .ToList();

        return TypedResults.Ok(readDtos);
    }

    /// <summary>
    /// 分页获取指定分类下的图书列表。
    /// </summary>
    /// <param name="id">路由中的分类主键。</param>
    /// <param name="dbContext">EF Core 数据库上下文，从依赖注入解析。</param>
    /// <param name="httpContext">当前 HTTP 上下文，用于向响应头写入分页元数据。</param>
    /// <param name="mapper">图书实体到 <see cref="ReadBookDto"/> 的映射器。</param>
    /// <param name="pageNumber">可选查询参数 pageNumber，未提供时默认为 1；构造分页参数后会被钳制为不小于 1。</param>
    /// <param name="pageSize">可选查询参数 pageSize，未提供时默认为 10；构造分页参数后会被钳制在 1 到 50 之间。</param>
    /// <returns>
    /// 分类存在时返回 200 OK 及当前页的 <see cref="ReadBookDto"/> 列表，并在响应头附带 X-Total-Count 与 X-Total-Pages；
    /// 分类不存在时返回 404 Not Found 的 <see cref="ProblemHttpResult"/>。
    /// </returns>
    /// <remarks>
    /// 路由：GET /api/categories/{id:int}/books，匿名可访问。
    /// 先确认分类存在，再加载该分类下的图书及其分类、按作者 Id 升序的作者集合，按图书 Id 升序分页；
    /// 响应体只包含当前页条目，分页元数据通过响应头返回。
    /// </remarks>
    private static async Task<Results<Ok<List<ReadBookDto>>, ProblemHttpResult>> GetBooksByCategory(
        int id,
        LibraryDbContext dbContext,
        HttpContext httpContext,
        BookMapper mapper,
        int pageNumber = PaginationParameters.DefaultPageNumber,
        int pageSize = PaginationParameters.DefaultPageSize)
    {
        // pageNumber/pageSize 从查询字符串绑定，缺省时使用分页常量；构造分页参数对象时属性 setter 会钳制越界值。
        var pagination = new PaginationParameters
        {
            PageNumber = pageNumber,
            PageSize = pageSize
        };

        // 先确认分类存在：不存在时返回 404，避免与“分类存在但暂无图书”的空列表响应混淆。
        var category = await dbContext.Categories.FindAsync(id);

        if (category is null)
        {
            return CategoryErrors.NotFound(id);
        }

        // 仅筛选属于该分类的图书，预加载分类及按 Id 升序的作者集合以完成 DTO 映射，并按图书 Id 升序保证分页顺序稳定。
        var query = dbContext.Books
            .Include(book => book.Category)
            .Include(book => book.Authors.OrderBy(author => author.Id))
            .Where(book => book.CategoryId == id)
            .OrderBy(book => book.Id);

        var pagedResult = await query.ToPagedResult(
            pagination,
            book => mapper.ToReadDto(book));

        // ToPagedResult 已计算总数和总页数，这里将元数据写入响应头，响应体只输出当前页图书。
        httpContext.Response.AppendPaginationHeaders(pagedResult);

        return TypedResults.Ok(pagedResult.Items);
    }

    /// <summary>
    /// 新建分类。
    /// </summary>
    /// <param name="createDto">JSON 请求体中的分类创建数据；ValidationFilter&lt;CreateCategoryDto&gt; 先校验 Name 非空且不超过 50 个字符。</param>
    /// <param name="dbContext">EF Core 数据库上下文，从依赖注入解析。</param>
    /// <param name="mapper">用于把创建 DTO 映射为实体、把实体映射为只读 DTO 的分类映射器。</param>
    /// <returns>
    /// 成功时返回 201 Created，响应体为 <see cref="ReadCategoryDto"/>，Location 指向命名路由 GetCategoryById；
    /// 名称已存在时返回 409 Conflict 的 <see cref="ProblemHttpResult"/>；校验失败由端点过滤器返回 400。
    /// </returns>
    /// <remarks>
    /// 路由：POST /api/categories/；需要已认证的 Librarian 角色，并在处理函数前经过 ValidationFilter&lt;CreateCategoryDto&gt; 校验。
    /// 处理函数先检查同名分类是否存在，再创建实体并保存；SaveChangesAsync 生成主键后用于填充 Location 路由值。
    /// </remarks>
    private static async Task<Results<CreatedAtRoute<ReadCategoryDto>, ProblemHttpResult>> Create(
        CreateCategoryDto createDto,
        LibraryDbContext dbContext,
        CategoryMapper mapper)
    {
        // 新增前检查名称唯一性：存在完全同名分类时返回 409 冲突，不进行写入。
        if (await dbContext.Categories.AnyAsync(
            existingCategory => existingCategory.Name == createDto.Name))
        {
            return CategoryErrors.NameAlreadyTaken(createDto.Name);
        }

        // 将已通过校验的 DTO 映射为实体，加入 DbSet 并持久化，以便获得数据库生成的主键。
        var category = mapper.ToEntity(createDto);

        dbContext.Categories.Add(category);
        await dbContext.SaveChangesAsync();

        // 使用命名路由 GetCategoryById 和新生成的主键构造 Location 头，返回 201 及新建分类 DTO。
        return TypedResults.CreatedAtRoute(
            mapper.ToReadDto(category),
            "GetCategoryById",
            new { id = category.Id });
    }

    /// <summary>
    /// 全量更新指定分类的名称。
    /// </summary>
    /// <param name="id">路由中的待更新分类主键。</param>
    /// <param name="updateDto">JSON 请求体中的分类更新数据；ValidationFilter&lt;UpdateCategoryDto&gt; 先校验名称非空且不超过 50 个字符。</param>
    /// <param name="dbContext">EF Core 数据库上下文，从依赖注入解析。</param>
    /// <param name="mapper">分类映射器，用于把更新数据写入实体并转换为只读 DTO。</param>
    /// <returns>
    /// 成功时返回 200 OK 及更新后的 <see cref="ReadCategoryDto"/>；
    /// 分类不存在返回 404 Not Found 的 <see cref="ProblemHttpResult"/>；
    /// 新名称被其他分类占用返回 409 Conflict 的 <see cref="ProblemHttpResult"/>；校验失败由端点过滤器返回 400。
    /// </returns>
    /// <remarks>
    /// 路由：PUT /api/categories/{id:int}；需要已认证的 Librarian 角色，并在处理函数前经过 ValidationFilter&lt;UpdateCategoryDto&gt; 校验。
    /// 名称唯一性检查排除了当前分类自身 id，因此保持原名不会与本条记录冲突。
    /// </remarks>
    private static async Task<Results<Ok<ReadCategoryDto>, ProblemHttpResult>> Update(
        int id,
        UpdateCategoryDto updateDto,
        LibraryDbContext dbContext,
        CategoryMapper mapper)
    {
        // 先按主键加载待更新分类；不存在时返回 404，而不是创建新分类。
        var existingCategory = await dbContext.Categories.FindAsync(id);

        if (existingCategory is null)
        {
            return CategoryErrors.NotFound(id);
        }

        // 排除当前记录后检查目标名称是否已被其他分类占用，冲突时返回 409。
        if (await dbContext.Categories.AnyAsync(category =>
            category.Id != id &&
            category.Name == updateDto.Name))
        {
            return CategoryErrors.NameAlreadyTaken(updateDto.Name);
        }

        // 将更新 DTO 映射到已跟踪实体（mapper 忽略 Id），保存更改后返回 200 与最新 DTO。
        mapper.UpdateEntity(updateDto, existingCategory);

        await dbContext.SaveChangesAsync();

        return TypedResults.Ok(mapper.ToReadDto(existingCategory));
    }

    /// <summary>
    /// 删除指定分类；仅当该分类下没有任何图书时允许删除。
    /// </summary>
    /// <param name="id">路由中的待删除分类主键。</param>
    /// <param name="dbContext">EF Core 数据库上下文，从依赖注入解析。</param>
    /// <returns>
    /// 删除成功返回 204 No Content；
    /// 分类不存在返回 404 Not Found 的 <see cref="ProblemHttpResult"/>；
    /// 仍有图书引用该分类时返回 409 Conflict 的 <see cref="ProblemHttpResult"/>。
    /// </returns>
    /// <remarks>
    /// 路由：DELETE /api/categories/{id:int}；需要已认证的 Librarian 角色，请求没有请求体，因此不挂验证过滤器。
    /// 先确认分类存在，再检查 Books 中是否有 CategoryId 等于该 id 的记录；存在关联时返回 HasBooksAssigned 以避免破坏外键关系，
    /// 确认无关联后才移除并保存。
    /// </remarks>
    private static async Task<Results<NoContent, ProblemHttpResult>> Delete(
        int id,
        LibraryDbContext dbContext)
    {
        // 先加载待删除分类，未找到时返回 404。
        var categoryToBeDeleted = await dbContext.Categories.FindAsync(id);

        if (categoryToBeDeleted is null)
        {
            return CategoryErrors.NotFound(id);
        }

        // 删除前检查是否仍有图书引用该分类，避免悬空外键或数据库约束异常；存在关联时返回 409。
        var hasBooks = await dbContext.Books.AnyAsync(book => book.CategoryId == id);

        if(hasBooks)
        {
            return CategoryErrors.HasBooksAssigned(id);
        }

        // 确认无关联图书后移除已跟踪实体并保存，成功返回 204 No Content。
        dbContext.Categories.Remove(categoryToBeDeleted);
        await dbContext.SaveChangesAsync();

        return TypedResults.NoContent();
    }
}