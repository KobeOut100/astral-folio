using LibraryManagement.Api.DTOs.Categories;
using LibraryManagement.Api.Entities;
using Riok.Mapperly.Abstractions;

namespace LibraryManagement.Api.Mapping;

/// <summary>
/// 分类实体与分类 DTO 之间的 Mapperly 映射器。
/// </summary>
/// <remarks>
/// 使用默认 <c>[Mapper]</c> 配置由源生成器在编译期生成实现；分类实体只有 <c>Id</c> 和 <c>Name</c> 两个属性，
/// 与各 DTO 成员一一对应，无需自定义字段转换或规范化。
/// </remarks>
[Mapper]
public partial class CategoryMapper
{
    /// <summary>
    /// 将分类实体映射为分类响应 DTO。
    /// </summary>
    /// <param name="source">要读取的分类实体。</param>
    /// <returns>包含 <c>Id</c> 和 <c>Name</c> 的 <c>ReadCategoryDto</c>。</returns>
    /// <remarks>
    /// 同名成员 <c>Id</c>、<c>Name</c> 均从源实体直接复制，不进行裁剪、规范化或派生计算。
    /// </remarks>
    public partial ReadCategoryDto ToReadDto(Category source);

    /// <summary>
    /// 将创建分类的请求 DTO 映射为新的分类实体。
    /// </summary>
    /// <param name="source">已通过 FluentValidation 校验的创建分类请求数据。</param>
    /// <returns>仅填充了 <c>Name</c> 的新 <c>Category</c> 实例。</returns>
    /// <remarks>
    /// 只复制 <c>Name</c>；显式忽略目标 <c>Id</c>，使其保持默认值 0 并由数据库生成自增主键。
    /// </remarks>
    [MapperIgnoreTarget(nameof(Category.Id))]
    public partial Category ToEntity(CreateCategoryDto source);

    /// <summary>
    /// 使用更新分类的请求 DTO 覆盖已有分类实体的名称。
    /// </summary>
    /// <param name="source">已通过 FluentValidation 校验的更新分类请求数据。</param>
    /// <param name="target">从数据库加载并跟踪的待更新分类实体。</param>
    /// <remarks>
    /// 只复制 <c>Name</c>；显式忽略目标 <c>Id</c>，因此全量更新不会改变分类主键，也不会影响通过外键引用该分类的图书。
    /// </remarks>
    [MapperIgnoreTarget(nameof(Category.Id))]
    public partial void UpdateEntity(UpdateCategoryDto source, Category target);
}

