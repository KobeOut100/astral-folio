using System.ComponentModel.DataAnnotations;

namespace LibraryManagement.Api.DTOs.Books;

/// <summary>
/// 全量更新图书的请求体 DTO，对应 PUT 更新接口接收的 JSON 数据。
/// </summary>
/// <remarks>
/// 控制器带有 <c>[ApiController]</c>，自动执行 DataAnnotations 验证并在失败时返回 400；无 FluentValidation 验证器。
/// 更新为全量替换语义：标题、总册数、分类和作者集合都按请求覆盖，但可用册数不在 DTO 中，
/// 由服务层按新旧总册数的差值维护；总册数不能缩减到低于该图书未归还的借阅数量，否则返回 409。
/// </remarks>
public class UpdateBookDto
{
    /// <summary>
    /// 更新后的图书标题，必填且不能为空白字符串，最大长度 200 个字符。
    /// </summary>
    /// <remarks>
    /// 由 <c>[Required]</c> 与 <c>[MaxLength(200)]</c> 校验；通过 JSON 请求体绑定并覆盖 <c>Book.Title</c>。
    /// </remarks>
    [Required]
    [MaxLength(200)]
    public required string Title { get; init; }

    /// <summary>
    /// 更新后的馆藏总册数，必填，取值范围为 0 到 <c>int.MaxValue</c>（含边界）。
    /// </summary>
    /// <remarks>
    /// 由 <c>[Range(0, int.MaxValue)]</c> 校验，允许为 0；映射到 <c>Book.TotalCopies</c>。
    /// 服务层会在覆盖前记录旧总册数并按差值调整 <c>AvailableCopies</c>，若减少后的可用册数低于未归还借阅数则返回 409。
    /// </remarks>
    [Required]
    [Range(0, int.MaxValue)]
    public required int TotalCopies { get; init; }

    /// <summary>
    /// 更新后的所属分类主键 Id，必填且必须大于或等于 1。
    /// </summary>
    /// <remarks>
    /// 由 <c>[Required]</c> 与 <c>[Range(1, int.MaxValue)]</c> 做基础范围校验；分类是否存在由
    /// <c>BooksService</c> 查询确认，不存在时返回校验错误（HTTP 400）。覆盖 <c>Book.CategoryId</c>。
    /// </remarks>
    [Required]
    [Range(1, int.MaxValue)]
    public required int CategoryId { get; init; }

    /// <summary>
    /// 更新后的作者 Id 集合，必填且至少包含一个元素。
    /// </summary>
    /// <remarks>
    /// <c>required</c> 保证提供数组，<c>[MinLength(1)]</c> 要求至少一个 Id。服务层先去重并校验所有作者均存在，
    /// 任一 Id 无效时返回校验错误（HTTP 400）；校验成功后用该集合整体替换图书的作者关联，重复 Id 被忽略，
    /// 最终结果按作者 Id 升序建立。
    /// </remarks>
    [MinLength(1)]
    public required ICollection<int> AuthorIds { get; init; }
}

