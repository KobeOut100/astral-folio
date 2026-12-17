using LibraryManagement.Api.DTOs.Members;
using LibraryManagement.Api.Validators.Members;

namespace LibraryManagement.UnitTests.Validators.Members;

/// <summary>
/// 验证 <c>UpdateMemberDtoValidator</c> 对更新会员 DTO 中 FirstName 与 LastName 的校验规则：
/// 两个字段均须非空（拒绝空串与纯空白）且长度不超过 50。
/// 测试同时检查 <c>IsValid</c> 和出错的 <c>PropertyName</c> 集合，确保单字段非法时不误报另一字段，
/// 双字段均非法时两个属性错误都会被收集。
/// </summary>
[TestFixture]
internal class UpdateMemberDtoValidatorTests
{
    // 单字段失败用例复用这组合法姓名，保证 IsValid 为 false 只可能是被刻意改坏的那个字段导致。
    private const string ValidFirstName = "Jane";
    private const string ValidLastName = "Smith";
    // 与校验器中 MaximumLength(50) 对应的长度上限，用于精确构造恰好 50 与超出一位的 51 字符输入。
    private const int MaximalNameLength = 50;

    private readonly UpdateMemberDtoValidator _cut = new();

    /// <summary>
    /// 当 FirstName 与 LastName 都是非空且长度远小于上限的普通姓名时，校验结果应为有效。
    /// </summary>
    [Test]
    public void ShouldReturnTrue_IfNamesAreCorrect()
    {
        var dto = new UpdateMemberDto
        {
            FirstName = ValidFirstName,
            LastName = ValidLastName
        };

        var result = _cut.Validate(dto);

        Assert.That(result.IsValid, Is.True);
    }

    /// <summary>
    /// 长度上限是包含边界的：FirstName 与 LastName 恰好各为 50 个字符时，两项都应通过校验。
    /// </summary>
    [Test]
    public void ShouldReturnTrue_IfNamesHaveMaximalLength()
    {
        // 两个字段分别用不同字符填充到正好 50 个字符，验证上限本身允许通过而非必须小于 50。
        var dto = new UpdateMemberDto
        {
            FirstName = new string('a', MaximalNameLength),
            LastName = new string('b', MaximalNameLength)
        };

        var result = _cut.Validate(dto);

        Assert.That(result.IsValid, Is.True);
    }

    // 覆盖空字符串与仅含空格的字符串两种空白输入，LastName 保持合法以隔离 FirstName 的错误。
    /// <summary>
    /// 当 FirstName 为空字符串或仅含空白字符时，应触发非空规则使校验失败，
    /// 且错误集合只包含 <c>FirstName</c> 一个属性，不牵连合法的 LastName。
    /// </summary>
    /// <param name="firstName">待验证的非法名字输入，覆盖空串与全空白字符串。</param>
    [TestCase("")]
    [TestCase("   ")]
    public void ShouldReturnFalse_IfFirstNameIsEmpty(string firstName)
    {
        var dto = new UpdateMemberDto
        {
            FirstName = firstName,
            LastName = ValidLastName
        };

        var result = _cut.Validate(dto);

        Assert.That(result.IsValid, Is.False);
        // 断言错误 PropertyName 集合与仅含 FirstName 的单项集合等价，确认没有误报 LastName。
        Assert.That(
            result.Errors.Select(error => error.PropertyName),
            Is.EquivalentTo([nameof(UpdateMemberDto.FirstName)]));
    }

    /// <summary>
    /// 当 FirstName 为 51 个字符（比 50 的上限多 1 位）且 LastName 合法时，应触发长度校验失败，
    /// 且错误集合只报告 <c>FirstName</c>。
    /// </summary>
    [Test]
    public void ShouldReturnFalse_IfFirstNameIsTooLong()
    {
        var dto = new UpdateMemberDto
        {
            FirstName = new string('a', MaximalNameLength + 1),
            LastName = ValidLastName
        };

        var result = _cut.Validate(dto);

        Assert.That(result.IsValid, Is.False);
        // 51 个字符正好越过包含式上限，应仅在 FirstName 上产生校验错误。
        Assert.That(
            result.Errors.Select(error => error.PropertyName),
            Is.EquivalentTo([nameof(UpdateMemberDto.FirstName)]));
    }

    // 同样覆盖空字符串与仅含空格的字符串，FirstName 保持合法以隔离 LastName 的错误。
    /// <summary>
    /// 当 LastName 为空字符串或仅含空白字符时，应触发非空规则使校验失败，
    /// 且错误集合只包含 <c>LastName</c> 一个属性，不牵连合法的 FirstName。
    /// </summary>
    /// <param name="lastName">待验证的非法姓氏输入，覆盖空串与全空白字符串。</param>
    [TestCase("")]
    [TestCase("   ")]
    public void ShouldReturnFalse_IfLastNameIsEmpty(string lastName)
    {
        var dto = new UpdateMemberDto
        {
            FirstName = ValidFirstName,
            LastName = lastName
        };

        var result = _cut.Validate(dto);

        Assert.That(result.IsValid, Is.False);
        // 断言错误 PropertyName 集合与仅含 LastName 的单项集合等价，确认没有误报 FirstName。
        Assert.That(
            result.Errors.Select(error => error.PropertyName),
            Is.EquivalentTo([nameof(UpdateMemberDto.LastName)]));
    }

    /// <summary>
    /// 当 LastName 为 51 个字符（比 50 的上限多 1 位）且 FirstName 合法时，应触发长度校验失败，
    /// 且错误集合只报告 <c>LastName</c>。
    /// </summary>
    [Test]
    public void ShouldReturnFalse_IfLastNameIsTooLong()
    {
        var dto = new UpdateMemberDto
        {
            FirstName = ValidFirstName,
            LastName = new string('b', MaximalNameLength + 1)
        };

        var result = _cut.Validate(dto);

        Assert.That(result.IsValid, Is.False);
        // 51 个字符正好越过包含式上限，应仅在 LastName 上产生校验错误。
        Assert.That(
            result.Errors.Select(error => error.PropertyName),
            Is.EquivalentTo([nameof(UpdateMemberDto.LastName)]));
    }

    /// <summary>
    /// 当 FirstName 与 LastName 同时为空字符串时，两个字段各自的非空校验都应失败，
    /// 错误集合应同时包含 <c>FirstName</c> 和 <c>LastName</c> 两个属性，而不是只报告第一个错误。
    /// </summary>
    [Test]
    public void ShouldReportBothProperties_IfBothNamesAreInvalid()
    {
        var dto = new UpdateMemberDto
        {
            FirstName = string.Empty,
            LastName = string.Empty
        };

        var result = _cut.Validate(dto);

        Assert.That(result.IsValid, Is.False);
        // EquivalentTo 忽略错误顺序，只要求两个属性各出现一次，验证校验器会汇总双方字段错误。
        Assert.That(
            result.Errors.Select(error => error.PropertyName),
            Is.EquivalentTo([
                nameof(UpdateMemberDto.FirstName),
                nameof(UpdateMemberDto.LastName)]));
    }
}
