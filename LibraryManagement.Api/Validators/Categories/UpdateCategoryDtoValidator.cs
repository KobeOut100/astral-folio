using FluentValidation;
using LibraryManagement.Api.DTOs.Categories;

namespace LibraryManagement.Api.Validators.Categories;

/// <summary>
/// 更新分类请求 DTO 的 FluentValidation 验证器。
/// </summary>
/// <remarks>
/// 在 <c>Program.cs</c> 中注册为 scoped 的 <c>IValidator&lt;UpdateCategoryDto&gt;</c>，由分类更新端点上的
/// <c>ValidationFilter&lt;UpdateCategoryDto&gt;</c> 执行；验证失败直接返回 400。
/// 由于更新是整体替换名称，规则与新增保持一致；名称唯一性由端点结合当前分类与其他分类查库判断，重名时返回 409。
/// </remarks>
public class UpdateCategoryDtoValidator : AbstractValidator<UpdateCategoryDto>
{
    /// <summary>
    /// 初始化验证规则：分类名称不能为空或纯空白，且长度不超过 50 个字符。
    /// </summary>
    public UpdateCategoryDtoValidator()
    {
        // NotEmpty 拒绝 null、空字符串和纯空白；MaximumLength(50) 以包含边界为准允许 50 个字符、拒绝 51 个字符。
        RuleFor(dto => dto.Name)
            .NotEmpty()
            .MaximumLength(50);
    }
}
