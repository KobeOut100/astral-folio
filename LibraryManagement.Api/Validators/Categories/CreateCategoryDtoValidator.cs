using FluentValidation;
using LibraryManagement.Api.DTOs.Categories;

namespace LibraryManagement.Api.Validators.Categories;

/// <summary>
/// 新增分类请求 DTO 的 FluentValidation 验证器。
/// </summary>
/// <remarks>
/// 在 <c>Program.cs</c> 中注册为 scoped 的 <c>IValidator&lt;CreateCategoryDto&gt;</c>，由分类新增端点上的
/// <c>ValidationFilter&lt;CreateCategoryDto&gt;</c> 在进入处理逻辑前执行；验证失败会直接返回 400 验证问题响应。
/// 本验证器只负责字段级格式约束，不检查分类名称是否已被占用（唯一性由端点查询数据库并以 409 处理）。
/// </remarks>
public class CreateCategoryDtoValidator : AbstractValidator<CreateCategoryDto>
{
    /// <summary>
    /// 初始化验证规则：分类名称不能为空或纯空白，且长度不超过 50 个字符。
    /// </summary>
    public CreateCategoryDtoValidator()
    {
        // NotEmpty 拒绝 null、空字符串和仅由空白字符组成的名称；MaximumLength(50) 允许恰好 50 个字符，51 个即失败。
        RuleFor(dto => dto.Name)
            .NotEmpty()
            .MaximumLength(50);
    }
}
