namespace LibraryManagement.Api.Entities;

/// <summary>
/// 图书作者实体，与 <see cref="Book"/> 构成多对多关系（EF Core 隐式连接表 AuthorBook）。
/// </summary>
/// <remarks>
/// 属性上的 <c>required</c> 仅约束 C# 对象初始化器必须赋值；数据库列均为必填（YearOfBirth 可空），
/// 字符串长度校验由 API 层 DTO 负责，数据库列类型为 PostgreSQL 的 text。删除作者前服务会检查是否仍关联图书。
/// </remarks>
public class Author
{
    /// <summary>作者主键，由数据库自增生成（PostgreSQL identity 列）。</summary>
    public int Id { get; set; }

    /// <summary>名（必填）。</summary>
    public required string FirstName { get; set; }

    /// <summary>姓（必填）。</summary>
    public required string LastName { get; set; }

    /// <summary>出生年份（可空）；请求校验允许的范围为 -2000 到 2026。</summary>
    public int? YearOfBirth { get; set; }

    /// <summary>该作者撰写的图书集合（多对多导航属性），默认初始化为空集合。</summary>
    public ICollection<Book> Books { get; set; } = [];
}

