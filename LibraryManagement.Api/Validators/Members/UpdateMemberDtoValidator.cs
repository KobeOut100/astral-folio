using FluentValidation;
using LibraryManagement.Api.DTOs.Members;

namespace LibraryManagement.Api.Validators.Members;

/// <summary>
/// 更新会员请求 DTO 的 FluentValidation 验证器。
/// </summary>
/// <remarks>
/// 在 <c>Program.cs</c> 中注册为 scoped 的 <c>IValidator&lt;UpdateMemberDto&gt;</c>，由会员更新端点上的
/// <c>ValidationFilter&lt;UpdateMemberDto&gt;</c> 执行；验证失败直接返回 400 验证问题响应。
/// 只校验名与姓，不涉及启用状态（会员停用与恢复由独立端点处理）。
/// </remarks>
public class UpdateMemberDtoValidator : AbstractValidator<UpdateMemberDto>
{
    /// <summary>
    /// 初始化验证规则：名与姓均不能为空或纯空白，且各自长度不超过 50 个字符。
    /// </summary>
    public UpdateMemberDtoValidator()
    {
        // 名：NotEmpty 拒绝 null、空字符串和纯空白；最大长度 50 含边界，即 50 个字符合法、51 个字符非法。
        RuleFor(dto => dto.FirstName)
            .NotEmpty()
            .MaximumLength(50);

        // 姓：与名采用相同的非空与最大长度边界，两项规则相互独立，可同时产生各自的错误消息。
        RuleFor(dto => dto.LastName)
            .NotEmpty()
            .MaximumLength(50);
    }
}
