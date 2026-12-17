using LibraryManagement.IntegrationTests.Utils;
using System.Net;

namespace LibraryManagement.IntegrationTests;

/// <summary>
/// HTTP 请求管线集成测试：通过完整的 ASP.NET Core 中间件管线访问公开接口与不存在的资源，
/// 验证成功响应和未找到响应都带有 <c>RequestTimingMiddleware</c> 写入的非负整数耗时响应头。
/// </summary>
[TestFixture]
internal class PipelineTests : IntegrationTestsBase
{
    // 每个测试夹具使用独立的 InMemory 数据库名称，避免与其他测试类共享同一内存存储。
    protected override string DatabaseName => nameof(PipelineTests);

    // 请求耗时中间件在响应开始发送前写入的毫秒级耗时响应头。
    private const string ResponseTimeHeader = "X-Response-Time-Ms";

    /// <summary>
    /// 使用基类已登录馆员的默认客户端向指定 URI 发起 GET 请求，验证响应状态码符合预期，
    /// 且响应包含可解析为非负整数的 <c>X-Response-Time-Ms</c> 响应头。
    /// </summary>
    /// <param name="uri">要访问的相对请求路径，分别为分类列表、图书列表和不存在的图书详情。</param>
    /// <param name="expectedStatusCode">该请求预期返回的 HTTP 状态码（200 OK 或 404 NotFound）。</param>
    [TestCase("/api/categories", HttpStatusCode.OK)]
    [TestCase("/api/books", HttpStatusCode.OK)]
    [TestCase("/api/books/99", HttpStatusCode.NotFound)]
    public async Task AnyResponse_ShouldContainResponseTimeHeader(
        string uri, HttpStatusCode expectedStatusCode)
    {
        // 这里使用基类 SetUp 已配置馆员 Bearer token 的 Client；所选 GET 接口本身允许匿名访问，
        // 但请求仍完整经过认证、授权和 RequestTimingMiddleware 等管线组件。
        var response = await Client.GetAsync(uri);

        Assert.That(response.StatusCode, Is.EqualTo(expectedStatusCode));

        // RequestTimingMiddleware 在 OnStarting 回调中写入耗时；
        // 成功（200）与未找到（404）响应均应带有合法且非负的毫秒值，避免负值或缺失头漏检。
        Assert.That(
            int.TryParse(response.GetHeaderValue(ResponseTimeHeader), out var elapsedMs),
            Is.True);
        Assert.That(elapsedMs, Is.GreaterThanOrEqualTo(0));
    }
}
