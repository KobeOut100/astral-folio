using FluentValidation;
using LibraryManagement.Api.Common;
using LibraryManagement.Api.DataAccess;
using LibraryManagement.Api.DTOs.Categories;
using LibraryManagement.Api.DTOs.Members;
using LibraryManagement.Api.Endpoints;
using LibraryManagement.Api.Entities;
using LibraryManagement.Api.Filters;
using LibraryManagement.Api.Mapping;
using LibraryManagement.Api.Middleware;
using LibraryManagement.Api.Services;
using LibraryManagement.Api.Services.Contracts;
using LibraryManagement.Api.Validators.Categories;
using LibraryManagement.Api.Validators.Members;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Scalar.AspNetCore;
using System.Text;

// 应用程序的组合根（composition root）：创建主机构建器，集中注册依赖注入服务、
// 认证/授权、中间件管道与端点映射。配置来源包括 appsettings、环境变量、用户机密
// 以及 Aspire AppHost 在编排时注入的连接串等设置。
var builder = WebApplication.CreateBuilder(args);

// 接入 Aspire ServiceDefaults：OpenTelemetry 日志/指标/链路（存在 OTLP 端点时导出）、
// 服务发现、HTTP 客户端默认弹性处理，以及带 "live" 标签的默认存活健康检查 "self"。
builder.AddServiceDefaults();

// 注册 OpenAPI 文档生成服务；仅在 Development 环境下由下方 MapOpenApi 暴露文档端点。
builder.Services.AddOpenApi();
// 注册 MVC 控制器及 [ApiController] 约定；控制器使用特性路由，与 Minimal API 端点并存。
builder.Services.AddControllers();
// 启用小写 URL 生成（影响 CreatedAtAction/CreatedAtRoute 等生成链接的大小写）；
// 路由匹配本身不区分大小写。
builder.Services.AddRouting(options => options.LowercaseUrls = true);
// 注册 scoped 的 EF Core 上下文，使用 Npgsql 连接 PostgreSQL；
// 连接串 "LibraryDb" 在本地开发由 appsettings.Development.json 提供，
// 在 Aspire 编排下由 AppHost 通过 WithReference 注入并覆盖。
builder.Services.AddDbContext<LibraryDbContext>(options =>
    options.UseNpgsql(
        builder.Configuration.GetConnectionString("LibraryDb")));
// 注册名为 "librarydb" 的数据库健康检查：/health 会探测数据库连通性，
// 而 /alive 只执行带 "live" 标签的检查（ServiceDefaults 注册的 "self"）。
builder.Services.AddHealthChecks()
    .AddDbContextCheck<LibraryDbContext>("librarydb");
// 注册 ASP.NET Core Identity 核心服务（UserManager、RoleManager、角色校验与 EF Core 存储），
// 用户和角色分别持久化到 IdentityDbContext 的 AspNetUsers/AspNetRoles 等表。
// 这里使用 AddIdentityCore 而非 AddIdentity，不会注册 Cookie 认证方案，认证由 JWT Bearer 负责；
// 也未注册默认令牌提供程序（未使用邮件确认、密码重置等令牌功能）。
builder.Services
    .AddIdentityCore<ApplicationUser>()
    .AddRoles<IdentityRole>()
    .AddEntityFrameworkStores<LibraryDbContext>();
// 注册 Mapperly 生成的映射器；它们无状态，按请求作用域解析即可。
builder.Services.AddScoped<AuthorMapper>();
builder.Services.AddScoped<BookMapper>();
builder.Services.AddScoped<CategoryMapper>();
builder.Services.AddScoped<MemberMapper>();
builder.Services.AddScoped<LoanMapper>();
// 注册 FluentValidation 验证器，供 Minimal API 的 ValidationFilter<T> 从请求服务中解析；
// 当前覆盖分类新增/更新与会员更新，其余 DTO 由 [ApiController] 的 DataAnnotations 模型校验负责。
builder.Services.AddScoped<IValidator<CreateCategoryDto>, CreateCategoryDtoValidator>();
builder.Services.AddScoped<IValidator<UpdateCategoryDto>, UpdateCategoryDtoValidator>();
builder.Services.AddScoped<IValidator<UpdateMemberDto>, UpdateMemberDtoValidator>();
// 注册 ProblemDetails 服务，用于统一生成 RFC 7807 格式的错误响应（模型校验、验证过滤器等）。
builder.Services.AddProblemDetails();
// 注册全局异常处理器，由下方 UseExceptionHandler 调用，将未处理异常转换为 500 响应。
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
// 注册操作日志过滤器，供 AuthorsController 通过 [ServiceFilter(typeof(LogActionFilter))] 使用。
builder.Services.AddScoped<LogActionFilter>();
// 注册业务服务；它们依赖 scoped 的 DbContext 与映射器，因此同样为 scoped。
builder.Services.AddScoped<IAuthorsService, AuthorsService>();
builder.Services.AddScoped<IBooksService, BooksService>();
builder.Services.AddScoped<ILoansService, LoansService>();
builder.Services.AddScoped<IAuthenticationService, AuthenticationService>();
// 将 "JwtSettings" 配置节绑定为 IOptions<JwtSettings>，供 AuthenticationService 签发令牌时读取。
builder.Services.Configure<JwtSettings>(
    builder.Configuration.GetSection("JwtSettings"));

// 启动时直接读取一次 JwtSettings 用于配置 JwtBearer 令牌校验参数；
// 若配置节缺失导致绑定结果为 null，则抛异常快速失败，而不是在首个请求时才发现配置错误。
var jwtSettings = builder.Configuration.GetSection("JwtSettings")
    .Get<JwtSettings>();
if(jwtSettings is null)
{
    throw new InvalidOperationException("JwtSettings section is not configured.");
}
// 注册认证服务并将 JWT Bearer 设为默认认证方案（负责解析 Authorization: Bearer 令牌）。
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        // 令牌校验规则：签发者、受众、有效期、签名密钥全部校验。
        // 签名密钥与 AuthenticationService 签发时使用的 HMAC-SHA256 对称密钥一致。
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwtSettings.Issuer,
            ValidAudience = jwtSettings.Audience,
            IssuerSigningKey = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(jwtSettings.Key)),
            // 取消默认 5 分钟的时钟偏移容忍，令牌到达 exp 时刻即视为过期。
            ClockSkew = TimeSpan.Zero
        };
        // 仅覆盖 Challenge 事件（认证失败需要返回 401 时触发）；Forbidden（403）保持框架默认行为。
        options.Events = new JwtBearerEvents
        {
            OnChallenge = context =>
            {
                // 接管默认的 401 响应，阻止框架写出空的响应体与 WWW-Authenticate 头。
                context.HandleResponse();
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                
                // 输出与控制器/端点一致的 ProblemDetails JSON，Instance 指向当前请求路径；
                // Detail 只说明需要认证，不暴露令牌缺失、过期或签名错误等具体原因。
                var problemDetails = new ProblemDetails
                {
                    Status = StatusCodes.Status401Unauthorized,
                    Title = "Unauthorized",
                    Detail = "Authentication is required to access this resource.",
                    Instance = context.Request.Path
                };

                // 以 application/problem+json 写出并返回任务，确保响应体写完后再结束挑战流程。
                return context.Response.WriteAsJsonAsync(
                    problemDetails,
                    options: null,
                    contentType: "application/problem+json");
            }
        };
    });
// 注册名为 "Librarian" 的授权策略，要求用户属于 Librarian 角色。
// Minimal API 端点通过 RequireAuthorization(Roles.Librarian) 按策略名引用该策略，
// 控制器则通过 [Authorize(Roles = ...)] 直接按角色校验；两者最终都检查 JWT 中的角色声明。
builder.Services.AddAuthorization(options =>
{
    options.AddPolicy(Roles.Librarian, policy => policy.RequireRole(Roles.Librarian));
});

// 构建 WebApplication，完成服务提供程序创建与中间件/端点管线的基础初始化。
var app = builder.Build();

// HTTP 请求管道按注册顺序由外向内执行，异常处理位于最外层。
// 捕获其后中间件与端点抛出的未处理异常，交由 GlobalExceptionHandler 记录日志并输出 500 ProblemDetails。
app.UseExceptionHandler();
// 将 HTTP 请求重定向到 HTTPS（实际是否重定向取决于 HTTPS 端口/代理配置）。
app.UseHttpsRedirection();
// 解析 Bearer 令牌并填充 HttpContext.User；此步骤不会因未认证而直接中断请求。
app.UseAuthentication();
// 根据端点的授权元数据校验当前用户：未认证触发 JwtBearer Challenge（自定义 401），
// 已认证但角色不满足返回 403，并在此处短路，不再进入后续中间件与端点。
app.UseAuthorization();
// 请求耗时中间件位于认证/授权之后，仅包裹真正进入端点的请求；
// 它在响应开始发送前通过 OnStarting 写入 X-Response-Time-Ms 响应头（毫秒）。
// 因此被认证/授权提前短路的 401/403 响应不会带有该响应头。
app.UseMiddleware<RequestTimingMiddleware>();

// 仅在开发环境暴露 API 文档并在启动时初始化数据库，避免生产环境自动迁移/写入种子数据。
if (app.Environment.IsDevelopment())
{
    // 映射 OpenAPI 文档端点（默认 /openapi/v1.json）。
    app.MapOpenApi();
    // 映射 Scalar 交互式 API 文档界面（默认 /scalar/v1）。
    app.MapScalarApiReference();
    // 等待迁移与幂等种子数据写入完成后再继续启动；种子逻辑内部自行创建服务作用域。
    await DataSeeder.SeedAsync(app.Services);
}

// 映射 Minimal API 端点组：分类端点（/api/categories）。
app.MapCategoryEndpoints();
// 映射 Minimal API 端点组：会员端点（/api/members）。
app.MapMemberEndpoints();
// 映射 MVC 特性路由控制器（Authors、Books、Loans、Authentication）。
app.MapControllers();
// 映射 ServiceDefaults 提供的健康检查端点；它内部同样只在 Development 下映射
// /health（全部检查）与 /alive（仅 "live" 标签检查）。
app.MapDefaultEndpoints();

// 启动主机并开始处理请求，阻塞当前线程直到应用关闭。
app.Run();
