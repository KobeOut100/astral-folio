using LibraryManagement.Api.DTOs.Books;
using LibraryManagement.Api.Entities;
using Riok.Mapperly.Abstractions;

namespace LibraryManagement.Api.Mapping;

// 映射器只负责标量与嵌套摘要转换，不承担库存不变量、实体加载或作者关联的校验。
/// <summary>
/// 图书领域模型与图书 DTO 之间的 Mapperly 映射器。
/// </summary>
/// <remarks>
/// 类级别使用 <c>RequiredMappingStrategy.Target</c>，要求目标的所有可写成员都被映射或显式忽略，
/// 同时允许源成员多于目标。库存派生值、导航属性和作者 Id 集合不由映射器直接复制，而由服务层维护。
/// </remarks>
[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target)]
public partial class BookMapper
{
    /// <summary>
    /// 将图书实体映射为图书响应 DTO。
    /// </summary>
    /// <param name="source">已加载 <c>Category</c> 和 <c>Authors</c> 导航属性的图书实体。</param>
    /// <returns>包含图书基本字段、分类名称和作者摘要集合的 <c>ReadBookDto</c>。</returns>
    /// <remarks>
    /// 复制 <c>Id</c>、<c>Title</c>、<c>AvailableCopies</c>、<c>TotalCopies</c>、<c>CategoryId</c>；
    /// <c>CategoryName</c> 由嵌套导航属性 <c>Category.Name</c> 映射得到，<c>Authors</c> 逐项将 <c>Author</c>
    /// 映射为 <c>BookAuthorDto</c>，仅复制作者的 <c>Id</c>、<c>FirstName</c>、<c>LastName</c>。
    /// 映射本身不排序作者；服务层通过 <c>Include(book =&gt; book.Authors.OrderBy(author =&gt; author.Id))</c> 提供稳定顺序。
    /// </remarks>
    public partial ReadBookDto ToReadDto(Book source);

    /// <summary>
    /// 将创建图书的请求 DTO 映射为新的图书实体。
    /// </summary>
    /// <param name="source">已通过验证的创建图书请求数据。</param>
    /// <returns>仅填充标量可编辑字段的新 <c>Book</c> 实体。</returns>
    /// <remarks>
    /// 复制 <c>Title</c>、<c>TotalCopies</c>、<c>CategoryId</c>；忽略目标 <c>Id</c>（由数据库生成）、
    /// <c>AvailableCopies</c>（服务层随后初始化为 <c>TotalCopies</c>）、<c>Category</c> 与 <c>Authors</c>
    /// （服务层校验后赋已加载的实体）。源 <c>AuthorIds</c> 没有对应目标属性，不由映射器转换为作者关联。
    /// </remarks>
    [MapperIgnoreTarget(nameof(Book.Id))]
    [MapperIgnoreTarget(nameof(Book.AvailableCopies))]
    [MapperIgnoreTarget(nameof(Book.Category))]
    [MapperIgnoreTarget(nameof(Book.Authors))]
    public partial Book ToEntity(CreateBookDto source);

    /// <summary>
    /// 使用全量更新 DTO 覆盖已有图书实体的标量可编辑字段。
    /// </summary>
    /// <param name="source">已通过验证的更新图书请求数据。</param>
    /// <param name="target">从数据库加载并跟踪的待更新图书实体。</param>
    /// <remarks>
    /// 复制 <c>Title</c>、<c>TotalCopies</c>、<c>CategoryId</c>；忽略目标 <c>Id</c>、<c>AvailableCopies</c>、
    /// <c>Category</c> 与 <c>Authors</c>。服务层必须在调用本方法前读取旧 <c>TotalCopies</c>，以便随后按新旧差值
    /// 调整 <c>AvailableCopies</c>；分类、作者关联和源 <c>AuthorIds</c> 也由服务层单独校验和替换。
    /// </remarks>
    [MapperIgnoreTarget(nameof(Book.Id))]
    [MapperIgnoreTarget(nameof(Book.AvailableCopies))]
    [MapperIgnoreTarget(nameof(Book.Category))]
    [MapperIgnoreTarget(nameof(Book.Authors))]
    public partial void UpdateEntity(UpdateBookDto source, Book target);
}
