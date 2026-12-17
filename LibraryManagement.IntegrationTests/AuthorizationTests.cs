using LibraryManagement.IntegrationTests.Utils;
using System.Net;

namespace LibraryManagement.IntegrationTests;

/// <summary>
/// 授权集成测试：以数据驱动方式遍历受保护端点，区分匿名访问（401 Unauthorized）
/// 与已认证但角色不足的会员访问（403 Forbidden），验证认证和馆员角色策略在业务处理前生效。
/// </summary>
[TestFixture]
internal class AuthorizationTests : IntegrationTestsBase
{
    // 与其他夹具隔离的 InMemory 数据库名称；每个测试仍由基类 SetUp 重置并创建默认馆员。
    protected override string DatabaseName => nameof(AuthorizationTests);

    /// <summary>
    /// 不携带任何认证凭据访问受保护端点，验证返回 401 Unauthorized，表示缺少有效身份认证。
    /// </summary>
    /// <param name="httpMethod">受保护端点要求的 HTTP 方法。</param>
    /// <param name="url">受保护端点的相对路径，其中的资源 ID 仅为占位值。</param>
    /// <remarks>
    /// 仅为每个用例创建独立匿名客户端，不修改基类 Client 的默认馆员认证头。
    /// 断言仅检查状态码，不校验 JWT Bearer 挑战生成的 ProblemDetails 正文；
    /// 由于授权在端点业务执行前发生，请求无需携带有效请求体或真实存在的资源 ID。
    /// </remarks>
    [TestCaseSource(nameof(ProtectedEndpoints))]
    public async Task ProtectedEndpoint_ShouldReturnUnauthorized_WhenNotAuthenticated(
        HttpMethod httpMethod, string url)
    {
        // 独立创建未配置 Authorization 请求头的客户端，明确模拟匿名请求。
        var anonymousClient = Factory.CreateClient();

        var response = await anonymousClient.SendAsync(
            new HttpRequestMessage(httpMethod, url));

        Assert.That(
            response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    /// <summary>
    /// 使用新注册的 Member 角色账号登录并访问受保护端点，验证返回 403 Forbidden，
    /// 表示身份认证成功但该会员不具备端点要求的 Librarian 角色。
    /// </summary>
    /// <param name="httpMethod">受保护端点要求的 HTTP 方法。</param>
    /// <param name="url">受保护端点的相对路径，其中的资源 ID 仅为占位值。</param>
    /// <remarks>
    /// 注册接口固定为账号分配 Member 角色；登录得到的 JWT 带有 Member 角色声明，
    /// 因此请求能通过认证环节，但会被要求 Librarian 角色的授权策略拒绝。
    /// 断言仅检查 403 状态码，不检查响应正文或端点内部的资源归属校验。
    /// </remarks>
    [TestCaseSource(nameof(ProtectedEndpoints))]
    public async Task ProtectedEndpoint_ShouldReturnForbidden_WhenAuthenticatedAsMember(
        HttpMethod httpMethod, string url)
    {
        const string MemberEmail = "member@test.com";
        const string Password = "Pwd123!";
        var member = await TestDataFactory.CreateMemberAsync(
            email: MemberEmail, password: Password);

        // CreateAuthenticatedClientAsync 通过登录端点取得 Member 角色的 JWT，
        // 并返回带有该 Bearer token 的新客户端；它不会覆盖基类 Client 的馆员认证头。
        var memberClient = await CreateAuthenticatedClientAsync(MemberEmail, Password);

        var response = await memberClient.SendAsync(
            new HttpRequestMessage(httpMethod, url));

        Assert.That(
            response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
    }

    /// <summary>
    /// 提供所有需要 Librarian 角色或馆员授权的受保护端点测试数据，
    /// 每项包含请求方法与相对路径，供 401 和 403 两组授权测试复用。
    /// </summary>
    /// <returns>可枚举的 <see cref="TestCaseData"/> 集合，每项包含 <see cref="HttpMethod"/> 与 URL。</returns>
    /// <remarks>
    /// 路径中的 <c>1</c> 和 <c>99</c> 均为占位资源 ID，测试只验证授权阶段结果，
    /// 不会创建对应资源或提交有效载荷；向受保护端点新增接口时应同步维护本列表。
    /// </remarks>
    private static IEnumerable<TestCaseData> ProtectedEndpoints()
    {
        // 分类管理：新增、更新、删除仅馆员可操作。
        yield return new TestCaseData(HttpMethod.Post, "/api/categories");
        yield return new TestCaseData(HttpMethod.Put, "/api/categories/1");
        yield return new TestCaseData(HttpMethod.Delete, "/api/categories/1");

        // 图书管理：新增、更新、删除仅馆员可操作。
        yield return new TestCaseData(HttpMethod.Post, "/api/books");
        yield return new TestCaseData(HttpMethod.Put, "/api/books/1");
        yield return new TestCaseData(HttpMethod.Delete, "/api/books/1");

        // 作者管理：新增、更新、JSON Patch、删除均仅馆员可操作。
        yield return new TestCaseData(HttpMethod.Post, "/api/authors");
        yield return new TestCaseData(HttpMethod.Put, "/api/authors/1");
        yield return new TestCaseData(HttpMethod.Patch, "/api/authors/1");
        yield return new TestCaseData(HttpMethod.Delete, "/api/authors/1");

        // 会员管理：列表、详情、更新、停用与恢复均仅馆员可操作。
        yield return new TestCaseData(HttpMethod.Get, "/api/members");
        yield return new TestCaseData(HttpMethod.Get, "/api/members/1");
        yield return new TestCaseData(HttpMethod.Put, "/api/members/1");
        yield return new TestCaseData(HttpMethod.Delete, "/api/members/1");
        yield return new TestCaseData(HttpMethod.Patch, "/api/members/1/restore");

        // 借阅管理：查询、创建与归还均仅馆员可操作。
        yield return new TestCaseData(HttpMethod.Get, "/api/loans");
        yield return new TestCaseData(HttpMethod.Get, "/api/loans/1");
        yield return new TestCaseData(HttpMethod.Post, "/api/loans");
        yield return new TestCaseData(HttpMethod.Patch, "/api/loans/1/return");

        // 馆员注册：仅已有馆员可操作，避免匿名用户或普通会员创建高权限账号。
        yield return new TestCaseData(HttpMethod.Post, "/api/authentication/register-librarian");

    }
}
