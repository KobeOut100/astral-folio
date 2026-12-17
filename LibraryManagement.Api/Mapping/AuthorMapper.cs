using LibraryManagement.Api.DTOs.Authors;
using LibraryManagement.Api.Entities;
using Riok.Mapperly.Abstractions;

namespace LibraryManagement.Api.Mapping;

// RequiredMappingStrategy.Target 只约束目标成员映射完整性，不改变源成员裁剪规则。
/// <summary>
/// 作者领域模型与作者 DTO 之间的 Mapperly 映射器。
/// </summary>
/// <remarks>
/// 源生成器根据特性在编译期生成各 <c>partial</c> 方法实现。类级别配置
/// <c>RequiredMappingStrategy.Target</c>，要求目标的每个可写成员都必须有来源或显式忽略，
/// 但允许源对象存在额外成员（例如实体上的导航属性或主键在部分目标中不需要）。
/// </remarks>
[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target)]
public partial class AuthorMapper
{
    /// <summary>
    /// 将作者实体映射为作者详情 DTO。
    /// </summary>
    /// <param name="source">要读取的作者实体，其导航属性 <c>Books</c> 应已由服务层加载并排序。</param>
    /// <returns>包含 <c>Id</c>、<c>FirstName</c>、<c>LastName</c>、<c>YearOfBirth</c> 以及逐项映射后的 <c>Books</c> 的作者详情 DTO。</returns>
    /// <remarks>
    /// 每个 <c>Book</c> 映射为 <c>AuthorBookDto</c>，复制图书的 <c>Id</c> 和 <c>Title</c>，忽略其他图书字段。
    /// 映射本身不执行排序、过滤或分页；<c>Books</c> 的顺序取决于服务层查询的 <c>OrderBy(book =&gt; book.Id)</c>。
    /// </remarks>
    public partial ReadAuthorDetailDto ToReadDetailDto(Author source);

    /// <summary>
    /// 将作者实体映射为作者列表项 DTO。
    /// </summary>
    /// <param name="source">要读取的作者实体。</param>
    /// <returns>仅包含 <c>Id</c>、<c>FirstName</c>、<c>LastName</c>、<c>YearOfBirth</c> 的作者列表项 DTO。</returns>
    /// <remarks>
    /// 目标没有 <c>Books</c> 成员，因此忽略实体的 <c>Books</c> 导航属性，不会加载或复制图书摘要。
    /// </remarks>
    public partial ReadAuthorDto ToReadDto(Author source);

    /// <summary>
    /// 将创建作者的请求 DTO 映射为新的作者实体。
    /// </summary>
    /// <param name="source">已通过验证的创建作者请求数据。</param>
    /// <returns>仅填充了可编辑字段的新 <c>Author</c> 实例。</returns>
    /// <remarks>
    /// 复制 <c>FirstName</c>、<c>LastName</c>、<c>YearOfBirth</c>；忽略目标 <c>Id</c>（保持默认值 0，由数据库生成）
    /// 和 <c>Books</c>（保持实体初始化的空集合）。
    /// </remarks>
    [MapperIgnoreTarget(nameof(Author.Id))]
    [MapperIgnoreTarget(nameof(Author.Books))]
    public partial Author ToEntity(CreateAuthorDto source);

    /// <summary>
    /// 使用全量更新 DTO 覆盖已有作者实体的可编辑字段。
    /// </summary>
    /// <param name="source">已通过验证的更新作者请求数据。</param>
    /// <param name="target">从数据库加载并跟踪的待更新作者实体。</param>
    /// <remarks>
    /// 复制 <c>FirstName</c>、<c>LastName</c>、<c>YearOfBirth</c>，其中 <c>YearOfBirth</c> 为 <c>null</c> 时也会覆盖到目标，
    /// 因此 PUT 省略出生年份会清空原值；忽略目标 <c>Id</c> 与 <c>Books</c>，不改变主键和既有图书关联。
    /// </remarks>
    [MapperIgnoreTarget(nameof(Author.Id))]
    [MapperIgnoreTarget(nameof(Author.Books))]
    public partial void UpdateEntity(UpdateAuthorDto source, Author target);

    /// <summary>
    /// 从已有作者实体提取可编辑字段，生成供 JSON Patch 应用和校验使用的底稿 DTO。
    /// </summary>
    /// <param name="source">当前作者实体。</param>
    /// <returns>包含当前 <c>FirstName</c>、<c>LastName</c>、<c>YearOfBirth</c> 的 <c>PatchAuthorDto</c>。</returns>
    /// <remarks>
    /// 实体的 <c>Id</c> 和 <c>Books</c> 不属于目标成员，不会被复制；以当前值初始化底稿后，补丁未涉及的属性自然保持原值。
    /// </remarks>
    public partial PatchAuthorDto ToPatchDto(Author source);

    /// <summary>
    /// 将应用 JSON Patch 后的补丁 DTO 写回已有作者实体。
    /// </summary>
    /// <param name="source">已应用 JSON Patch 操作的补丁 DTO。</param>
    /// <param name="target">从数据库加载并跟踪的待更新作者实体。</param>
    /// <remarks>
    /// 复制 <c>FirstName</c>、<c>LastName</c>、<c>YearOfBirth</c> 中可写回的字段；忽略 <c>Id</c> 和 <c>Books</c>，
    /// 从而保留主键及作者与图书的既有关系。对于可空源属性，空值表示补丁未提供该值，具体写回规则由 Mapperly 生成的更新映射处理。
    /// </remarks>
    [MapperIgnoreTarget(nameof(Author.Id))]
    [MapperIgnoreTarget(nameof(Author.Books))]
    public partial void UpdateEntity(PatchAuthorDto source, Author target);
}

