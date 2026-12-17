using System.ComponentModel.DataAnnotations;

namespace LibraryManagement.Api.DTOs.Books;

/// <summary>
/// 创建图书的请求体 DTO，对应图书创建接口接收的 JSON 数据。
/// </summary>
/// <remarks>
/// 控制器带有 <c>[ApiController]</c>，自动执行 DataAnnotations 验证并在失败时返回 400；无 FluentValidation 验证器。
/// 除特性校验外，<c>BooksService.CreateAsync</c> 还负责验证分类和作者是否存在，调用方不能通过该 DTO 指定可用册数。
/// </remarks>
public class CreateBookDto
{
    /// <summary>
    /// 图书标题，必填且不能为空白字符串，最大长度 200 个字符。
    /// </summary>
    /// <remarks>
    /// 由 <c>[Required]</c> 与 <c>[MaxLength(200)]</c> 校验；通过 JSON 请求体绑定并映射到 <c>Book.Title</c>。
    /// </remarks>
    [Required]
    [MaxLength(200)]
    public required string Title { get; init; }

    /// <summary>
    /// 馆藏总册数，必填，取值范围为 0 到 <c>int.MaxValue</c>（含边界）。
    /// </summary>
    /// <remarks>
    /// 由 <c>[Range(0, int.MaxValue)]</c> 校验，允许为 0；映射到 <c>Book.TotalCopies</c>。
    /// 创建时服务会把可借册数 <c>AvailableCopies</c> 初始化为该值，因此请求中无需也不包含可用册数字段。
    /// </remarks>
    [Required]
    [Range(0, int.MaxValue)]
    public required int TotalCopies { get; init; }

    /// <summary>
    /// 所属分类的主键 Id，必填且必须大于或等于 1。
    /// </summary>
    /// <remarks>
    /// 由 <c>[Required]</c> 与 <c>[Range(1, int.MaxValue)]</c> 做基础范围校验；分类是否存在由
    /// <c>BooksService</c> 查询数据库确认，不存在时返回校验错误（HTTP 400）。映射到 <c>Book.CategoryId</c>。
    /// </remarks>
    [Required]
    [Range(1, int.MaxValue)]
    public required int CategoryId { get; init; }

    /// <summary>
    /// 参与创作该图书的作者 Id 集合，必填且至少包含一个元素。
    /// </summary>
    /// <remarks>
    /// <c>required</c> 与非空引用类型模型验证保证 JSON 中提供数组；<c>[MinLength(1)]</c> 要求元素个数不少于 1。
    /// 服务层会先去重，再确认每个 Id 都对应存在的作者，缺失任一作者时返回校验错误（HTTP 400）；
    /// 重复 Id 会被忽略，最终作者关联按作者 Id 升序建立。该集合不直接映射到 <c>Book</c> 的同名属性。
    /// </remarks>
    [MinLength(1)]
    public required ICollection<int> AuthorIds { get; init; }
}

