using LibraryManagement.Api.DTOs.Categories;
using LibraryManagement.Api.Entities;
using LibraryManagement.Api.Mapping;

namespace LibraryManagement.UnitTests.Mapping;

/// <summary>
/// 验证 Mapperly 生成的 <c>CategoryMapper</c> 在类别实体与 DTO 之间的映射契约：
/// 读取映射完整传递 Id 与 Name，创建映射只复制 Name 并保留默认 Id，更新映射原地修改 Name 且不覆盖主键。
/// </summary>
[TestFixture]
internal class CategoryMapperTests
{
    private readonly CategoryMapper _cut = new();

    /// <summary>
    /// 将带有非默认主键和名称的类别实体映射为 <c>ReadCategoryDto</c> 时，
    /// 结果应完整包含源实体的 Id 与 Name。
    /// </summary>
    [Test]
    public void ToReadDto_ShouldMapAllProperties()
    {
        var category = new Category { Id = 7, Name = "History" };

        var result = _cut.ToReadDto(category);

        // 使用属性完整的期望 DTO 做相等比较，可同时确认 Id 与 Name 都正确映射且没有意外差异。
        Assert.That(result, Is.EqualTo(new ReadCategoryDto { Id = 7, Name = "History" }));
    }

    /// <summary>
    /// 从只有 Name 的 <c>CreateCategoryDto</c> 创建类别实体时，应映射名称，
    /// 同时忽略主键目标，使新实体的 Id 保持默认值 0，交由持久化层生成。
    /// </summary>
    [Test]
    public void ToEntity_ShouldMapName_AndLeaveIdAtDefault()
    {
        var dto = new CreateCategoryDto { Name = "History" };

        var result = _cut.ToEntity(dto);

        // ToEntity 配置了 MapperIgnoreTarget(Category.Id)，新实例不应携带 DTO 之外的主键值。
        Assert.That(result.Name, Is.EqualTo("History"));
        Assert.That(result.Id, Is.Zero);
    }

    /// <summary>
    /// 用更新 DTO 修改已有类别实体时，应只把 Name 覆盖为新值，
    /// 原有实体的 Id 必须保持不变，以避免更新操作意外改动主键。
    /// </summary>
    [Test]
    public void UpdateEntity_ShouldUpdateName_AndKeepId()
    {
        var category = new Category { Id = 7, Name = "History" };
        var dto = new UpdateCategoryDto { Name = "Biography" };

        // UpdateEntity 原地修改目标对象并忽略 Id 目标属性，因此更新后名称变化而主键仍为 7。
        _cut.UpdateEntity(dto, category);

        Assert.That(category.Name, Is.EqualTo("Biography"));
        Assert.That(category.Id, Is.EqualTo(7));
    }
}
