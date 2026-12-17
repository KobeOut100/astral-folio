using LibraryManagement.Api.Common;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using System.Net.Http.Json;

namespace LibraryManagement.IntegrationTests.Utils;

/// <summary>
/// <see cref="HttpResponseMessage"/> 的集成测试扩展方法集合：统一处理成功状态校验、
/// JSON 响应反序列化、<c>Location</c> 与自定义响应头读取，以及 ProblemDetails、
/// 验证错误和分页响应头的断言，减少各测试类中的重复解析与断言代码。
/// </summary>
internal static class HttpResponseMessageExtensions
{
    /// <summary>
    /// 检查响应是否处于成功状态码范围；若失败，读取响应正文并立即以包含状态码和正文的消息断言失败。
    /// </summary>
    /// <param name="httpResponseMessage">要检查的 HTTP 响应消息。</param>
    /// <returns>表示异步检查完成的 <see cref="Task"/>；成功时正常完成，失败时抛出 NUnit 断言异常。</returns>
    /// <remarks>
    /// 仅在失败路径读取并消费响应正文，不解析 JSON，也不负责释放响应。
    /// 注意方法名中的 <c>Wit</c> 是既有拼写，调用方需保持一致。
    /// </remarks>
    public static async Task EnsureSuccessStatusCodeWitDetailsAsync(
        this HttpResponseMessage httpResponseMessage)
    {
        if (!httpResponseMessage.IsSuccessStatusCode)
        {
            var content = await httpResponseMessage.Content.ReadAsStringAsync();
            Assert.Fail(
                $"Request failed with status {httpResponseMessage.StatusCode}: {content}");
        }
    }

    /// <summary>
    /// 将响应的 JSON 正文反序列化为指定类型 <typeparamref name="T"/>。
    /// </summary>
    /// <typeparam name="T">期望反序列化的载荷类型，如 DTO、列表或 ProblemDetails。</typeparam>
    /// <param name="httpResponseMessage">包含 JSON 正文的 HTTP 响应消息。</param>
    /// <returns>反序列化得到的对象；若正文为 JSON <c>null</c>，引用类型可能返回 <c>null</c>。</returns>
    /// <remarks>
    /// 不检查 HTTP 状态码，也不断言结果非空；调用方应先校验状态码，并按需对返回值做空值断言。
    /// 正文格式无效或内容类型不支持时，底层 JSON 反序列化会抛出异常。
    /// </remarks>
    public static async Task<T?> ReadPayloadAsync<T>(
        this HttpResponseMessage httpResponseMessage)
    {
        return await httpResponseMessage.Content.ReadFromJsonAsync<T>();
    }

    /// <summary>
    /// 读取响应 <c>Location</c> 头所表示 URI 的绝对路径部分，用于校验创建接口返回的资源地址。
    /// </summary>
    /// <param name="response">可能包含 <c>Location</c> 响应头的 HTTP 响应。</param>
    /// <returns><c>Location</c> 头的 <see cref="Uri.AbsolutePath"/>；响应缺少该头时返回 <c>null</c>。</returns>
    /// <remarks>
    /// 返回值只保留路径，不包含协议、主机、查询字符串或片段；
    /// 本方法不校验状态码，也不会主动确认目标资源是否真实存在。
    /// </remarks>
    public static string? GetLocation(this HttpResponseMessage response)
    {
        return response.Headers.Location?.AbsolutePath;
    }

    /// <summary>
    /// 将响应正文读取为 <see cref="ProblemDetails"/>，断言其非空且 <c>Detail</c> 包含指定文本片段。
    /// </summary>
    /// <param name="response">预期包含 ProblemDetails JSON 的错误响应。</param>
    /// <param name="message">期望在 <c>Detail</c> 中出现的字符串片段，如资源 ID 或错误关键词。</param>
    /// <returns>
    /// 表示异步断言的 <see cref="Task"/>；正文为 JSON <c>null</c>、<c>Detail</c> 为 <c>null</c>
    /// 或不含指定片段时断言失败；正文为空或不是有效 JSON 时抛出反序列化异常。
    /// </returns>
    /// <remarks>
    /// 仅验证 <c>Detail</c> 的子串匹配，不检查 HTTP 状态码、<c>Title</c>、<c>Status</c> 或内容类型；
    /// 调用方应先单独断言状态码再调用本方法。若响应正文不是有效 ProblemDetails JSON，将抛出反序列化异常。
    /// </remarks>
    public static async Task AssertThatProblemDetailsContain(
        this HttpResponseMessage response, string message)
    {
        var problemDetails = await response.ReadPayloadAsync<ProblemDetails>();

        Assert.That(problemDetails, Is.Not.Null);
        Assert.That(problemDetails!.Detail, Does.Contain(message));
    }

    /// <summary>
    /// 将响应正文读取为 <see cref="HttpValidationProblemDetails"/>，断言其非空且
    /// <c>Errors</c> 字典包含指定属性名的验证错误条目。
    /// </summary>
    /// <param name="response">预期由模型验证或端点验证过滤器生成的 400 错误响应。</param>
    /// <param name="propertyName">期望作为错误字典键出现的属性名，如 <c>FirstName</c> 或 <c>LoanStatus</c>。</param>
    /// <returns>
    /// 表示异步断言的 <see cref="Task"/>；正文为 JSON <c>null</c> 或 <c>Errors</c> 缺少指定键时断言失败；
    /// 正文为空或不是有效 JSON 时抛出反序列化异常。
    /// </returns>
    /// <remarks>
    /// 只检查 <c>Errors</c> 是否包含该键，不校验对应的错误消息内容、数量或 HTTP 状态码；
    /// 调用方仍需自行断言 400 BadRequest 等状态码。
    /// </remarks>
    public static async Task AssertThatValidationErrorsContain(
        this HttpResponseMessage response, string propertyName)
    {
        var validationProblem = await response.ReadPayloadAsync<HttpValidationProblemDetails>();

        Assert.That(validationProblem, Is.Not.Null);
        Assert.That(validationProblem!.Errors, Does.ContainKey(propertyName));
    }

    /// <summary>
    /// 读取指定响应头的第一个值。
    /// </summary>
    /// <param name="response">要读取响应头的 HTTP 响应消息。</param>
    /// <param name="key">响应头名称，如 <c>X-Response-Time-Ms</c> 或 <c>X-Total-Count</c>。</param>
    /// <returns>
    /// 该响应头的首个字符串值；可空签名来自 <c>FirstOrDefault()</c> 的结果类型，
    /// 并不表示响应头缺失时返回 <c>null</c>。
    /// </returns>
    /// <remarks>
    /// 仅从 <see cref="HttpResponseMessage.Headers"/> 读取，不查找内容头（Content Headers）。
    /// 若指定的响应头不存在，<see cref="HttpResponseHeaders.GetValues"/> 会抛出
    /// <see cref="InvalidOperationException"/>，而不是返回 <c>null</c>，因此可空返回类型不代表
    /// 对缺失响应头安全；调用方测试会以异常形式失败。
    /// </remarks>
    public static string? GetHeaderValue(this HttpResponseMessage response, string key)
    {
        return response.Headers.GetValues(key).FirstOrDefault();
    }

    /// <summary>
    /// 使用 <see cref="Assert.Multiple"/> 同时断言分页响应头 <c>X-Total-Count</c> 与
    /// <c>X-Total-Pages</c> 分别等于给定的总记录数和总页数。
    /// </summary>
    /// <param name="response">分页查询接口返回的 HTTP 响应消息。</param>
    /// <param name="totalCount">期望的总记录数，对应 <c>X-Total-Count</c> 的十进制字符串。</param>
    /// <param name="totalPages">期望的总页数，对应 <c>X-Total-Pages</c> 的十进制字符串；空结果时为 0。</param>
    /// <returns>无返回值；断言失败时抛出 NUnit 断言异常。</returns>
    /// <remarks>
    /// 只校验两个响应头，不检查状态码、响应体或分页参数本身。
    /// 任意一个头缺失都会由 <see cref="GetHeaderValue"/> 抛出 <see cref="InvalidOperationException"/>。
    /// </remarks>
    public static void AssertThatPaginationHeadersAre(
        this HttpResponseMessage response, int totalCount, int totalPages)
    {
        Assert.Multiple(() =>
        {
            Assert.That(response.GetHeaderValue(ResponseHeaders.TotalCount),
                Is.EqualTo(totalCount.ToString()));
            Assert.That(response.GetHeaderValue(ResponseHeaders.TotalPages),
                Is.EqualTo(totalPages.ToString()));
        });
    }
}
