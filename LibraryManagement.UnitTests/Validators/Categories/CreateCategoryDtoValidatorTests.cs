
using LibraryManagement.Api.DTOs.Categories;
using LibraryManagement.Api.Validators.Categories;

namespace LibraryManagement.UnitTests.Validators.Categories;

/// <summary>
/// 验证 <c>CreateCategoryDtoValidator</c> 对 <c>CreateCategoryDto.Name</c> 的校验规则：
/// 名称必须非空且长度不超过 50；当前用例覆盖合法名称、空字符串和明显超长字符串三种结果，
/// 仅断言整体 <c>IsValid</c> 而不检查具体错误消息。
/// </summary>
[TestFixture]
internal class CreateCategoryDtoValidatorTests
{
    private readonly CreateCategoryDtoValidator _cut = new();

    /// <summary>
    /// 当创建类别请求的名称为非空且未超过最大长度的普通文本 “Fiction” 时，校验结果应为有效。
    /// </summary>
    [Test]
    public async Task ShouldReturnTrue_IfNameIsCorrect()
    {
        var dto = new CreateCategoryDto { Name = "Fiction" };

        var result = _cut.Validate(dto);

        Assert.That(result.IsValid, Is.True);
    }

    /// <summary>
    /// 当创建类别请求的名称为空字符串时，应违反非空规则并使校验结果为无效。
    /// </summary>
    [Test]
    public async Task ShouldReturnFalse_IfNameIsEmpty()
    {
        var dto = new CreateCategoryDto { Name = string.Empty };

        var result =  _cut.Validate(dto);

        Assert.That(result.IsValid, Is.False);
    }

    /// <summary>
    /// 当创建类别请求的名称明显超过 <c>MaximumLength(50)</c> 上限时，校验结果应为无效。
    /// </summary>
    [Test]
    public async Task ShouldReturnFalse_IfNameIsTooLong()
    {
        // 构造由普通单词加长串下划线组成的超长名称，触发器针对 50 字符上限的长度校验。
        var dto = new CreateCategoryDto
        {
            Name = "VeryLongName_________________________________________________________________________________"
        };

        var result = _cut.Validate(dto);

        Assert.That(result.IsValid, Is.False);
    }
}
