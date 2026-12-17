namespace LibraryManagement.Api.DTOs.Books;

/// <summary>
/// 图书响应中嵌套的作者摘要 DTO，用于表示参与创作该图书的一位作者。
/// </summary>
/// <remarks>
/// 该类型仅用于响应输出，不参与请求绑定或输入校验；<c>required</c> 要求映射构造时设置所有属性。
/// </remarks>
public class BookAuthorDto
{
    /// <summary>
    /// 作者主键。
    /// </summary>
    public required int Id { get; init; }

    /// <summary>
    /// 作者的名字（名）。
    /// </summary>
    public required string FirstName { get; init; }

    /// <summary>
    /// 作者的姓氏。
    /// </summary>
    public required string LastName { get; init; }
}
