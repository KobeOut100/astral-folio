namespace LibraryManagement.Api.Entities;

/// <summary>
/// 图书实体，记录书名、馆藏总册数与可借册数，并归属一个分类、可拥有多位作者。
/// </summary>
/// <remarks>
/// 不变量：正常情况下 0 &lt;= AvailableCopies &lt;= TotalCopies；新建时 AvailableCopies 被设为 TotalCopies，
/// 借出递减、归还递增，调整 TotalCopies 时服务按差值同步 AvailableCopies 并校验不低于未归还借阅数。
/// 数据库未配置 CHECK 约束；<see cref="TotalCopies"/> 上的 <c>required</c> 只要求初始化时显式赋值而不排除 0，
/// 非负范围由 DTO 上的 DataAnnotations（<c>[Range(0, int.MaxValue)]</c>）限制。
/// </remarks>
public class Book
{
    /// <summary>图书主键，由数据库自增生成。</summary>
    public int Id { get; set; }

    /// <summary>书名（必填）；请求校验最长 200 个字符，数据库列为 text。</summary>
    public required string Title { get; set; }

    /// <summary>当前可借册数；新建时等于 <see cref="TotalCopies"/>，随借阅/归还及总数调整而变化。</summary>
    public int AvailableCopies { get; set; }

    /// <summary>馆藏总册数（必填，非负）；缩减时不能低于该图书当前未归还的借阅数量。</summary>
    public required int TotalCopies { get; set; }

    /// <summary>所属分类的外键，必填并建立索引；删除分类时数据库约定为级联删除，但端点会先拦截有图书的分类。</summary>
    public required int CategoryId { get; set; }

    /// <summary>所属分类导航属性；未 Include 加载或未显式赋值时可能为 null。</summary>
    public Category? Category { get; set; }

    /// <summary>该书作者集合（多对多导航属性），通过 AuthorBook 连接表维护，默认初始化为空集合。</summary>
    public ICollection<Author> Authors { get; set; } = [];
}

