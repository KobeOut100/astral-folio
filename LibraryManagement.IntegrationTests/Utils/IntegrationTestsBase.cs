using LibraryManagement.Api.DataAccess;
using LibraryManagement.Api.DTOs.Users;
using LibraryManagement.Api.Entities;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace LibraryManagement.IntegrationTests.Utils;

/// <summary>
/// API 集成测试的公共基类：启动真实 <c>Program</c> 管线并提供内存宿主、测试专用 InMemory 数据库、
/// 预置馆员账号与常用 HTTP 辅助方法。每个派生测试夹具共享一个 <c>WebApplicationFactory</c>，
/// 但通过独立 <see cref="DatabaseName"/> 隔离数据库，并在每个测试的 <c>SetUp</c> 中清空重建数据。
/// </summary>
internal abstract class IntegrationTestsBase
{
    /// <summary>
    /// 获取当前测试夹具使用的 EF Core InMemory 数据库名称。
    /// </summary>
    /// <value>派生类返回的数据库名称；通常直接取测试类名，确保不同夹具不共享同一内存存储。</value>
    /// <remarks>在 <c>OneTimeSetUp</c> 注册 <c>UseInMemoryDatabase</c> 时读取一次。</remarks>
    protected abstract string DatabaseName { get; }

    /// <summary>
    /// 获取当前测试夹具的基础相对路由，例如 <c>/api/books</c> 或 <c>/api/loans</c>。
    /// </summary>
    /// <value>默认值为空字符串；派生类按被测控制器路由覆盖，供通用 HTTP 辅助方法拼接完整路径。</value>
    /// <remarks>该属性只影响基类辅助方法生成的 URL，不修改 <c>Client.BaseAddress</c>。</remarks>
    protected virtual string BaseUrl => string.Empty;

    // WebApplicationFactory 承载真实应用管线；端口为 0，由 TestServer 在内存中处理 HTTP 请求。
    protected WebApplicationFactory<Program> Factory;

    // 所有测试共用的默认客户端；SetUp 会把它配置为馆员 Bearer 认证，需匿名或会员身份时另建客户端。
    protected HttpClient Client;

    // 针对默认馆员客户端封装的测试数据构造工具，用于通过公开 HTTP API 准备前置数据。
    protected TestDataFactory TestDataFactory;

    // 每个测试前创建的内置馆员登录账号，仅用于集成测试，与生产种子数据无关。
    private const string LibrarianEmail = "librarian@library.com";
    private const string LibrarianPassword = "Librarian567@";

    /// <summary>
    /// 为整个测试夹具创建并配置 <c>WebApplicationFactory&lt;Program&gt;</c> 及其测试服务和默认 HTTP 客户端。
    /// </summary>
    /// <returns>无返回值（一次性测试夹具初始化钩子）。</returns>
    /// <remarks>
    /// 使用 <c>WebApplicationFactory</c> 在内存 TestServer 上启动真实入口管线，可覆盖路由、模型验证、
    /// 认证授权、异常处理和序列化，而无需监听真实端口或连接 PostgreSQL。<c>UseEnvironment("Testing")</c>
    /// 使应用不进入 Development 分支，从而避免执行仅在开发环境运行的种子数据逻辑，保持测试数据可控。
    /// <c>ConfigureServices</c> 中先移除原有的 DbContext 配置注册与 <see cref="LibraryDbContext"/> 注册，
    /// 再改用派生类专属名称的 InMemory 数据库；InMemory 不支持真实事务，故忽略
    /// <c>InMemoryEventId.TransactionIgnoredWarning</c>，使注册流程中开启事务的代码不会产生警告噪音或失败
    /// （事务实际为空操作，测试隔离由每个测试的 <c>SetUp</c> 重建数据库保证）。
    /// 将 <c>PasswordHasherOptions.IterationCount</c> 降为 1，仅用于避免测试中反复注册/登录时执行高成本迭代，
    /// 不得用于生产。通过 <c>UseSetting</c> 注入至少 32 字节的测试 JWT 签名密钥，供登录签发与认证校验共用；
    /// 非 Development 环境的环境配置不含 <c>JwtSettings:Key</c>，因此这里显式提供测试专用值。
    /// 最后创建默认客户端并初始化 <see cref="TestDataFactory"/>；此时尚未登录，认证头由 <c>SetUp</c> 配置。
    /// </remarks>
    [OneTimeSetUp]
    public void OneTimeSetUp()
    {
        Factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                // 屏蔽 Development 专用种子数据与开发配置，让测试显式控制每个用例的数据前置条件。
                builder.UseEnvironment("Testing");
                builder.ConfigureServices(services =>
                {
                    // 移除生产环境 UseNpgsql 注册，防止真实 PostgreSQL 连接及数据库副作用。
                    services.RemoveAll<IDbContextOptionsConfiguration<LibraryDbContext>>();
                    services.RemoveAll<LibraryDbContext>();

                    // InMemory 服务器不支持事务；忽略事务警告，注册等流程中的事务调用将成为空操作。
                    services.AddDbContext<LibraryDbContext>(options =>
                        options
                        .UseInMemoryDatabase(DatabaseName)
                        .ConfigureWarnings(warning => 
                            warning.Ignore(InMemoryEventId.TransactionIgnoredWarning)));

                    // 将密码哈希迭代降为 1，仅加速测试账号的注册和登录，不影响被测业务规则。
                    services.Configure<PasswordHasherOptions>(
                        options => options.IterationCount = 1);
                });
                // 测试专用 HMAC-SHA256 签名密钥，足够 32 字节；签发 JWT 与 Bearer 验证使用同一配置。
                builder.UseSetting(
                    "JwtSettings:Key",
                    "integration-tests-signing-key-at-least-32-bytes-long");
            });

        Client = Factory.CreateClient();

        TestDataFactory = new TestDataFactory(Client);
    }

    /// <summary>
    /// 释放测试夹具创建的默认 <see cref="HttpClient"/> 与 <c>WebApplicationFactory</c> 宿主及其服务资源。
    /// </summary>
    /// <returns>无返回值（一次性测试夹具清理钩子）。</returns>
    /// <remarks>
    /// 与 <c>OneTimeSetUp</c> 配对，在所有测试结束后调用；共享的内存数据库存储与 DI 容器随工厂一起释放，
    /// 不再额外删除数据。必须保留同步清理调用，避免测试进程残留内存宿主。
    /// </remarks>
    [OneTimeTearDown]
    public void OneTimeTearDown()
    {
        Client.Dispose();
        Factory.Dispose();
    }

    /// <summary>
    /// 在每个测试开始前清空并重建 InMemory 数据库，创建默认馆员账号并登录，将馆员 Bearer token 写入共享客户端。
    /// </summary>
    /// <returns>表示异步初始化过程的 <see cref="Task"/>；完成后默认 <see cref="Client"/> 已具备馆员身份。</returns>
    /// <remarks>
    /// <c>EnsureDeletedAsync</c> 后接 <c>EnsureCreatedAsync</c> 会删除并重新创建数据库模型及 Identity 角色种子，
    /// 防止前一个测试的图书、会员、借阅等数据污染当前测试（也是 InMemory 忽略事务回滚后的兜底隔离）。
    /// 随后通过 <c>CreateLibrarianAsync</c> 准备馆员账号，再调用登录接口取得 JWT 并设置为
    /// <c>Authorization: Bearer ...</c>。需要匿名或会员身份的测试会另建客户端，避免覆盖这个默认馆员认证头。
    /// </remarks>
    [SetUp]
    public async Task SetUp()
    {
        using var scope = Factory.Services.CreateScope();

        var dbContext = scope.ServiceProvider.GetRequiredService<LibraryDbContext>();

        await dbContext.Database.EnsureDeletedAsync();
        await dbContext.Database.EnsureCreatedAsync();

        await CreateLibrarianAsync();
        var librarianToken = await LoginAsync(LibrarianEmail, LibrarianPassword);
        Client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", librarianToken);
    }

    /// <summary>
    /// 使用默认认证客户端发送 GET 请求，读取由 <see cref="BaseUrl"/> 与指定 <paramref name="id"/> 拼接的资源。
    /// </summary>
    /// <param name="id">资源主键，追加在 <see cref="BaseUrl"/> 后形成 <c>{BaseUrl}/{id}</c>。</param>
    /// <returns>端点原始 HTTP 响应；不自动断言状态码，也不读取或消费正文。</returns>
    /// <remarks>只读操作，无数据库副作用；可能因资源不存在、角色不足等返回 404 或 403，交由测试断言。</remarks>
    protected async Task<HttpResponseMessage> GetByIdAsync(int id)
    {
        return await Client.GetAsync($"{BaseUrl}/{id}");
    }

    /// <summary>
    /// 使用默认认证客户端向 <see cref="BaseUrl"/> 发送 GET 请求，获取资源列表。
    /// </summary>
    /// <returns>端点原始 HTTP 响应；不解析查询参数、状态码或分页响应头。</returns>
    /// <remarks>无副作用；真实分页、筛选和排序通过 <c>GetWithQuery</c> 或直接构造请求覆盖。</remarks>
    protected async Task<HttpResponseMessage> GetAllAsync()
    {
        return await Client.GetAsync(BaseUrl);
    }

    /// <summary>
    /// 将查询参数字典编码并追加到指定相对 URI 后，使用默认认证客户端发送 GET 请求。
    /// </summary>
    /// <param name="uri">基础请求 URI，可已是带 <see cref="BaseUrl"/> 的完整相对路径。</param>
    /// <param name="queryParameters">参数名到字符串值的映射；空值按 <see cref="QueryHelpers.AddQueryString"/> 规则编码。</param>
    /// <returns>带查询字符串的 GET 原始 HTTP 响应，正文和状态码未断言。</returns>
    /// <remarks>无副作用；本方法不直接拼接查询串，避免参数值含特殊字符时编码错误。</remarks>
    protected async Task<HttpResponseMessage> GetWithQuery(
        string uri,
        Dictionary<string, string?> queryParameters)
    {
        var url = QueryHelpers.AddQueryString(uri, queryParameters);

        return await Client.GetAsync(url);
    }

    /// <summary>
    /// 通过 <c>POST {BaseUrl}</c> 创建资源，要求请求成功，并将响应 JSON 反序列化为读取 DTO 返回。
    /// </summary>
    /// <typeparam name="TCreateDto">作为 JSON 请求体发送的创建 DTO 类型。</typeparam>
    /// <typeparam name="TReadDto">资源创建成功后响应正文对应的读取 DTO 类型。</typeparam>
    /// <param name="createDto">要提交的创建数据。</param>
    /// <returns>反序列化后的 <typeparamref name="TReadDto"/>；若 2xx 响应正文为 JSON <c>null</c> 则返回 <c>null!</c>。</returns>
    /// <remarks>
    /// 非 2xx 时由 <see cref="HttpResponseMessageExtensions.EnsureSuccessStatusCodeWitDetailsAsync"/>
    /// 读取正文并以包含状态码和详情的断言失败。成功时有创建资源的数据库副作用；
    /// 不校验 <c>Location</c> 头；方法不主动释放响应，响应由调用方按需管理。
    /// </remarks>
    protected async Task<TReadDto> CreateAsync<TCreateDto, TReadDto>(
        TCreateDto createDto)
    {
        var createResponse = await PostAsync(createDto);

        await createResponse.EnsureSuccessStatusCodeWitDetailsAsync();

        return (await createResponse.ReadPayloadAsync<TReadDto>())!;
    }

    /// <summary>
    /// 使用默认认证客户端将 <paramref name="createDto"/> 序列化为 JSON，并 POST 到 <see cref="BaseUrl"/>。
    /// </summary>
    /// <typeparam name="T">创建请求体类型。</typeparam>
    /// <param name="createDto">要作为请求体发送的对象。</param>
    /// <returns>原始 HTTP 响应，适用于需要自行断言 400/409 等失败状态或检查响应头的场景。</returns>
    /// <remarks>端点成功时会产生资源写入副作用；本方法不校验状态码、不读取正文。</remarks>
    protected async Task<HttpResponseMessage> PostAsync<T>(T createDto)
    {
        return await Client.PostAsJsonAsync(BaseUrl, createDto);
    }

    /// <summary>
    /// 使用默认认证客户端向 <c>{BaseUrl}/{id}</c> 发送带 JSON 请求体的 PUT 请求，用于整体更新资源。
    /// </summary>
    /// <typeparam name="T">更新请求体类型。</typeparam>
    /// <param name="updateDto">作为 JSON 请求体发送的完整更新数据。</param>
    /// <param name="id">要更新的资源主键。</param>
    /// <returns>原始 HTTP 响应，未自动断言状态码或反序列化。</returns>
    /// <remarks>端点成功时修改数据库记录并可能返回 204；资源不存在或校验失败时响应交测试判断。</remarks>
    protected async Task<HttpResponseMessage> PutAsync<T>(T updateDto, int id)
    {
        return await Client.PutAsJsonAsync($"{BaseUrl}/{id}", updateDto);
    }

    /// <summary>
    /// 使用默认认证客户端向指定 URI 发送不带请求体的 PATCH 请求，用于归还借阅、恢复会员等动作端点。
    /// </summary>
    /// <param name="uri">完整相对 URI；本方法不拼接 <see cref="BaseUrl"/>，也不追加额外路径，调用方传入完整相对路径。</param>
    /// <returns>端点原始 HTTP 响应，不自动检查状态码或正文。</returns>
    /// <remarks>成功时可能改变资源状态（如设置归还日期或恢复会员）；空响应正文是预期常见形态。</remarks>
    protected async Task<HttpResponseMessage> PatchWithoutBodyAsync(string uri)
    {
        return await Client.PatchAsync(uri, null);
    }

    /// <summary>
    /// 将一组 JSON Patch 操作序列化为 <c>application/json-patch+json</c> 请求体，PATCH 到 <c>{BaseUrl}/{id}</c>。
    /// </summary>
    /// <param name="id">要执行局部更新的资源主键。</param>
    /// <param name="operations">按顺序应用的 JSON Patch 操作数组，每项含小写 <c>op</c>、<c>path</c> 等字段。</param>
    /// <returns>原始 HTTP 响应；成功应用、路径无效或索引越界均由调用测试根据状态码与正文断言。</returns>
    /// <remarks>
    /// 使用专用媒体类型以满足 ASP.NET Core JSON Patch 模型绑定要求；请求的写入副作用取决于各操作，
    /// 本方法自身不检查成功与否。
    /// </remarks>
    protected async Task<HttpResponseMessage> JsonPatchAsync(
        int id,
        params JsonPatchOperation[] operations)
    {
        var content = JsonContent.Create(
            operations,
            new MediaTypeHeaderValue("application/json-patch+json"));

        return await Client.PatchAsync($"{BaseUrl}/{id}", content);
    }

    /// <summary>
    /// 使用默认认证客户端向 <c>{BaseUrl}/{id}</c> 发送 DELETE 请求。
    /// </summary>
    /// <param name="id">要删除的资源主键。</param>
    /// <returns>原始 HTTP 响应，便于断言 204、404 或业务冲突（如仍有未归还借阅）等不同结果。</returns>
    /// <remarks>端点可能执行软删除（停用会员）或物理删除等持久化变更，本方法不校验状态码。</remarks>
    protected async Task<HttpResponseMessage> DeleteAsync(int id)
    {
        return await Client.DeleteAsync($"{BaseUrl}/{id}");
    }

    /// <summary>
    /// 以指定账号调用登录接口获取 JWT，并返回一个携带该 Bearer 凭据的独立 <see cref="HttpClient"/>。
    /// </summary>
    /// <param name="email">已注册账号的邮箱。</param>
    /// <param name="password">该账号的明文密码，仅用于测试登录请求。</param>
    /// <returns>新创建并预置 <c>Authorization: Bearer</c> 头的认证客户端；调用方负责按需释放。</returns>
    /// <remarks>
    /// 登录请求复用共享默认 <see cref="Client"/>，但新令牌只写入新建客户端，不修改共享客户端的认证头，
    /// 因此可同时保留默认馆员客户端并模拟 Member 或其他已认证用户；账号不存在或密码错误会由
    /// <c>LoginAsync</c> 的断言快速失败。本方法本身不产生业务数据写入。
    /// </remarks>
    protected async Task<HttpClient> CreateAuthenticatedClientAsync(
        string email, string password)
    {
        var token = await LoginAsync(email, password);

        var authenticatedClient = Factory.CreateClient();
        authenticatedClient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", token);

        return authenticatedClient;
    }

    /// <summary>
    /// 在独立 DI 作用域内确保 Member、Librarian 角色存在，创建内置的馆员测试账号并将其加入 Librarian 角色。
    /// </summary>
    /// <returns>表示异步账号与角色准备过程的 <see cref="Task"/>。</returns>
    /// <remarks>
    /// 每次 <c>SetUp</c> 重建数据库后调用；角色可能已由模型种子创建，因此这里重复调用 <c>CreateAsync</c>
    /// 的 <c>IdentityResult</c> 未被检查，但用户创建成功与否会由随后 <c>LoginAsync</c> 的登录结果间接检验。
    /// 账号邮箱与用户名均为 <see cref="LibrarianEmail"/>，密码为 <see cref="LibrarianPassword"/>，
    /// 具有 Librarian 角色，供默认客户端执行馆员接口测试。写入仅发生在测试 InMemory 数据库中。
    /// </remarks>
    private async Task CreateLibrarianAsync()
    {
        using var scope = Factory.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();

        await roleManager.CreateAsync(new IdentityRole(Roles.Librarian));
        await roleManager.CreateAsync(new IdentityRole(Roles.Member));

        var librarian = new ApplicationUser
        {
            Email = LibrarianEmail,
            UserName = LibrarianEmail
        };

        await userManager.CreateAsync(librarian, LibrarianPassword);
        await userManager.AddToRoleAsync(librarian, Roles.Librarian);
    }

    /// <summary>
    /// 使用默认客户端向 <c>/api/authentication/login</c> 提交邮箱和密码，要求成功并返回响应正文中的 JWT。
    /// </summary>
    /// <param name="email">登录邮箱。</param>
    /// <param name="password">登录密码。</param>
    /// <returns>登录响应正文文本，即后续直接放入 Bearer 认证头的 JWT 字符串。</returns>
    /// <remarks>
    /// 以 <see cref="LoginDto"/> 作为 JSON 请求体；非 2xx 时由
    /// <see cref="HttpResponseMessageExtensions.EnsureSuccessStatusCodeWitDetailsAsync"/> 读取正文并断言失败。
    /// 成功时直接读取正文而不做二次 JSON 解析，也未在方法内校验 token 格式；该方法只验证登录请求是否成功，
    /// 不直接写业务数据库。
    /// </remarks>
    private async Task<string> LoginAsync(string email, string password)
    {
        var loginDto = new LoginDto
        {
            Email = email,
            Password = password
        };

        var loginResponse = await Client.PostAsJsonAsync(
            "/api/authentication/login", loginDto);

        await loginResponse.EnsureSuccessStatusCodeWitDetailsAsync();

        var token = await loginResponse.Content.ReadAsStringAsync();
        return token;
    }
}
