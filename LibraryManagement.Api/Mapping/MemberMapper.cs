using LibraryManagement.Api.DTOs.Members;
using LibraryManagement.Api.Entities;
using Riok.Mapperly.Abstractions;

namespace LibraryManagement.Api.Mapping;

// ToReadDto 显式忽略源端 Loans/UserId；UpdateEntity 显式忽略目标端 Id/IsActive/Loans/UserId，避免更新接口改动非编辑字段。
/// <summary>
/// 会员实体与会员 DTO 之间的 Mapperly 映射器。
/// </summary>
/// <remarks>
/// 由源生成器在编译期生成各 <c>partial</c> 方法实现。映射只覆盖会员公开的姓名与启用状态，
/// 不转换内部 Identity 关联或借阅导航集合。
/// </remarks>
[Mapper]
public partial class MemberMapper
{
    /// <summary>
    /// 将会员实体映射为会员响应 DTO。
    /// </summary>
    /// <param name="source">要读取的会员实体。</param>
    /// <returns>包含 <c>Id</c>、<c>FirstName</c>、<c>LastName</c>、<c>IsActive</c> 的 <c>ReadMemberDto</c>。</returns>
    /// <remarks>
    /// 复制 <c>Id</c>、<c>FirstName</c>、<c>LastName</c>、<c>IsActive</c>；通过 <c>[MapperIgnoreSource]</c>
    /// 显式忽略源端 <c>Loans</c> 与 <c>UserId</c>，避免把借阅明细或 Identity 用户主键暴露到响应中。
    /// </remarks>
    [MapperIgnoreSource(nameof(Member.Loans))]
    [MapperIgnoreSource(nameof(Member.UserId))]
    public partial ReadMemberDto ToReadDto(Member source);

    /// <summary>
    /// 使用更新会员 DTO 覆盖已有会员实体的姓名字段。
    /// </summary>
    /// <param name="source">已通过 FluentValidation 校验的更新会员请求数据。</param>
    /// <param name="target">从数据库加载并跟踪的待更新会员实体。</param>
    /// <remarks>
    /// 只复制 <c>FirstName</c> 和 <c>LastName</c>；忽略目标 <c>Id</c>、<c>IsActive</c>、<c>Loans</c> 与 <c>UserId</c>，
    /// 因此更新姓名不会改变主键、会员启用/停用状态、借阅记录或与 Identity 用户的一对一关联。
    /// </remarks>
    [MapperIgnoreTarget(nameof(Member.Id))]
    [MapperIgnoreTarget(nameof(Member.IsActive))]
    [MapperIgnoreTarget(nameof(Member.Loans))]
    [MapperIgnoreTarget(nameof(Member.UserId))]
    public partial void UpdateEntity(UpdateMemberDto source, Member target);
}
