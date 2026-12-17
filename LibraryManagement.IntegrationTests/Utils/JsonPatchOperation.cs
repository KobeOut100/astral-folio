using System.Text.Json.Serialization;

namespace LibraryManagement.IntegrationTests.Utils;

/// <summary>
/// 表示 RFC 6902 JSON Patch 中的单个操作，供集成测试通过 HTTP PATCH 提交
/// <c>application/json-patch+json</c> 请求时序列化使用。
/// </summary>
/// <param name="Op">操作的名称（对应 JSON 字段 <c>op</c>），如 <c>replace</c>、<c>add</c> 或 <c>remove</c>。</param>
/// <param name="Path">目标属性的 JSON Pointer 路径（对应 JSON 字段 <c>path</c>），例如 <c>/firstName</c>。</param>
/// <param name="Value">操作携带的值（对应 JSON 字段 <c>value</c>）；移除等不需要值的操作可留空。</param>
internal record JsonPatchOperation(
    [property: JsonPropertyName("op")] string Op,
    [property: JsonPropertyName("path")] string Path,
    [property: JsonPropertyName("value")] object? Value = null)
{
    /// <summary>
    /// 创建一条将目标路径现有值替换为新值的 <c>replace</c> 操作。
    /// </summary>
    /// <param name="path">要替换的已存在属性的 JSON Pointer 路径。</param>
    /// <param name="value">替换后的属性值。</param>
    /// <returns>一条尚未序列化的 JSON Patch 操作记录。</returns>
    /// <remarks>
    /// 仅构造请求载荷，不发起 HTTP 调用也不修改服务端状态；按 JSON Patch 语义，
    /// <c>replace</c> 要求目标路径在文档中已经存在。
    /// </remarks>
    public static JsonPatchOperation Replace(string path, object? value) =>
        new("replace", path, value);
}
