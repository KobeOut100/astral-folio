namespace LibraryManagement.Api.Entities;

/// <summary>
/// 图书分类实体，对应 Books 表的外键目标；分类名称的唯一性由端点层查询检查而非数据库唯一索引保证。
/// </summary>
public class Category
{
    /// <summary>分类主键，由数据库自增生成。</summary>
    public int Id { get; set; }

    /// <summary>分类名称（必填）；请求校验非空且最长 50 个字符，数据库列为 text。</summary>
    public required string Name { get; set; }
}
