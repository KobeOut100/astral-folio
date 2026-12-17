namespace LibraryManagement.Api.DTOs.Members;

/// <summary>
/// 会员响应 DTO，用于表示会员主键、姓名以及启用状态。
/// </summary>
/// <remarks>
/// 仅用于响应输出，不参与请求验证；<c>required</c> 约束映射生成代码为全部属性赋值。
/// 该 DTO 不暴露会员对应的 Identity 用户 Id 和借阅记录集合。
/// </remarks>
public record ReadMemberDto
{
    /// <summary>
    /// 会员主键。
    /// </summary>
    public required int Id { get; init; }

    /// <summary>
    /// 会员的名字（名）。
    /// </summary>
    public required string FirstName { get; init; }

    /// <summary>
    /// 会员的姓氏。
    /// </summary>
    public required string LastName { get; init; }

    /// <summary>
    /// 会员是否处于启用状态；<c>true</c> 表示启用，<c>false</c> 表示已停用（软删除）。
    /// </summary>
    /// <remarks>
    /// 该状态由会员注册、停用和恢复流程维护，不能通过 <c>UpdateMemberDto</c> 修改；停用会员不能新增借阅。
    /// </remarks>
    public required bool IsActive { get; init; }
}
