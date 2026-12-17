using LibraryManagement.Api.Middleware;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using System.Text.Json;

namespace LibraryManagement.UnitTests.Middleware;

/// <summary>
/// 验证全局异常处理器的 HTTP 兜底行为：未处理异常应被标记为已处理、响应状态为 500，
/// 且写出的 <c>ProblemDetails</c> 只包含通用错误信息，不回显可能含敏感内容的异常消息。
/// </summary>
[TestFixture]
internal class GlobalExceptionHandlerTests
{
    // 故意在异常消息中放入疑似连接串与主机名的伪造内容，用于检查错误响应不会把异常细节泄露给客户端。
    private const string ExceptionMessage = "Connection string: Host=secret";

    // 使用 NullLogger 隔离真实日志输出，测试只关注 HttpContext 上的状态码与响应体。
    private readonly GlobalExceptionHandler _cut =
        new(NullLogger<GlobalExceptionHandler>.Instance);

    /// <summary>
    /// 处理器收到未处理异常时，<c>TryHandleAsync</c> 应返回 <c>true</c> 表示异常已被处理，
    /// 并把 HTTP 响应状态码设置为 500。
    /// </summary>
    [Test]
    public async Task ShouldHandleException_AndReturnInternalServerError()
    {
        var httpContext = CreateHttpContext();

        // 通过自定义响应体承接写出的 JSON，验证处理器接管异常并设置服务器错误状态码。
        var handled = await _cut.TryHandleAsync(
            httpContext, new InvalidOperationException(ExceptionMessage), CancellationToken.None);

        Assert.That(handled, Is.True);
        Assert.That(httpContext.Response.StatusCode,
            Is.EqualTo(StatusCodes.Status500InternalServerError));
    }

    /// <summary>
    /// 处理器写出的 <c>ProblemDetails</c> 应包含 500 状态与固定标题 “Internal Server Error”，
    /// 且 Detail 不得包含传入的异常消息，从而避免把连接串等敏感异常信息返回给调用方。
    /// </summary>
    [Test]
    public async Task ShouldWriteGenericProblemDetails_WithoutExceptionDetails()
    {
        var httpContext = CreateHttpContext();

        // 该用例不止检查状态码，还要回读响应流解析 ProblemDetails，确认返回给客户端的是脱敏文案。
        await _cut.TryHandleAsync(
            httpContext, new InvalidOperationException(ExceptionMessage), CancellationToken.None);

        var problemDetails = await ReadProblemDetailsAsync(httpContext);

        Assert.That(problemDetails, Is.Not.Null);
        Assert.That(problemDetails.Status, Is.EqualTo(StatusCodes.Status500InternalServerError));
        Assert.That(problemDetails.Title, Is.EqualTo("Internal Server Error"));
        // 断言 Detail 不包含完整异常消息，确保响应没有直接复述异常内容或其携带的敏感文本。
        Assert.That(problemDetails.Detail, Does.Not.Contain(ExceptionMessage));
    }

    /// <summary>
    /// 创建使用内存响应流的默认 <c>HttpContext</c>，使处理器写出的 JSON 可以被测试重新读取并反序列化。
    /// </summary>
    /// <returns>响应体为可寻址 <c>MemoryStream</c> 的 HTTP 上下文。</returns>
    private static DefaultHttpContext CreateHttpContext()
    {
        var httpContext = new DefaultHttpContext();
        // 替换默认的不可回读响应流，以便在断言阶段把流位置复位后读取 ProblemDetails。
        httpContext.Response.Body = new MemoryStream();

        return httpContext;
    }

    /// <summary>
    /// 从头读取当前 HTTP 响应体，并按 Web 默认的 JSON 约定反序列化为 <c>ProblemDetails</c>。
    /// </summary>
    /// <param name="httpContext">响应体中已写入 ProblemDetails JSON 的 HTTP 上下文。</param>
    /// <returns>反序列化得到的 <c>ProblemDetails</c>；响应体为空或为 JSON null 时返回 <c>null</c>。</returns>
    private static async Task<ProblemDetails?> ReadProblemDetailsAsync(HttpContext httpContext)
    {
        // WriteAsJsonAsync 已把流位置写到末尾，读取前必须复位到起点。
        httpContext.Response.Body.Position = 0;

        // 使用 JsonSerializerOptions.Web 匹配 ASP.NET Core 写出 JSON 时的 Web 约定（如 camelCase 属性名）。
        return await JsonSerializer.DeserializeAsync<ProblemDetails>(
            httpContext.Response.Body,
            JsonSerializerOptions.Web);
    }
}
