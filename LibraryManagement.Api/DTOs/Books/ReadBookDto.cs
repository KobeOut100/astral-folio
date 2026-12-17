namespace LibraryManagement.Api.DTOs.Books;

/// <summary>
/// 图书响应 DTO，包含图书基本字段、库存数量、所属分类名称以及作者摘要集合。
/// </summary>
/// <remarks>
/// 仅用于响应输出，不参与请求验证；<c>required</c> 要求映射生成代码为标量属性赋值。
/// </remarks>
public class ReadBookDto
{
    /// <summary>
    /// 图书主键。
    /// </summary>
    public required int Id { get; init; }

    /// <summary>
    /// 图书标题。
    /// </summary>
    public required string Title { get; init; }

    /// <summary>
    /// 当前可借册数，由服务层根据创建初始化和借阅、归还、调整总册数维护，而不是由请求直接提交。
    /// </summary>
    public required int AvailableCopies { get; init; }

    /// <summary>
    /// 馆藏总册数。
    /// </summary>
    public required int TotalCopies { get; init; }

    /// <summary>
    /// 所属分类的主键 Id。
    /// </summary>
    public required int CategoryId { get; init; }

    /// <summary>
    /// 所属分类的名称，映射自预加载的 <c>Book.Category.Name</c>。
    /// </summary>
    public required string CategoryName { get; init; }

    /// <summary>
    /// 参与创作该图书的作者摘要集合；没有作者时为空集合。
    /// </summary>
    /// <remarks>
    /// 默认初始化为空集合，避免产生 <c>null</c>；服务层查询作者时按作者主键升序加载，
    /// 映射器逐项复制作者的 <c>Id</c>、<c>FirstName</c>、<c>LastName</c>。
    /// </remarks>
    public ICollection<BookAuthorDto> Authors { get; init; } = [];
}

