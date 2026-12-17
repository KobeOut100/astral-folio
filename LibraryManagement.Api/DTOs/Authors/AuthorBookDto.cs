namespace LibraryManagement.Api.DTOs.Authors;

/// <summary>
/// 作者详情响应中嵌套的图书摘要 DTO，用于表示该作者参与创作的一本图书。
/// </summary>
/// <remarks>
/// 该类型仅作为响应输出模型，不参与请求绑定或输入验证；<c>required</c> 保证映射构造时必须设置其属性。
/// </remarks>
public class AuthorBookDto
{
    /// <summary>
    /// 图书主键（数据库生成的自增标识）。
    /// </summary>
    public required int Id { get; init; }

    /// <summary>
    /// 图书标题。
    /// </summary>
    public required string Title { get; init; }
}
