using LibraryManagement.Api.DTOs.Loans;
using LibraryManagement.Api.Entities;
using Riok.Mapperly.Abstractions;

namespace LibraryManagement.Api.Mapping;

// 读模型中的图书标题和会员姓名来自关联实体，服务层查询时必须预加载 Book、Member，映射器不执行额外查询。
/// <summary>
/// 借阅实体与借阅 DTO 之间的 Mapperly 映射器。
/// </summary>
/// <remarks>
/// 类级别使用 <c>RequiredMappingStrategy.Target</c>，要求 <c>ReadLoanDto</c> 和 <c>Loan</c> 的每个可写成员都有映射来源
/// 或显式忽略。映射器只负责字段转换；日期顺序、库存扣减、会员启用状态以及导航属性的加载均由服务层负责。
/// </remarks>
[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target)]
public partial class LoanMapper
{
    /// <summary>
    /// 将借阅实体映射为借阅响应 DTO。
    /// </summary>
    /// <param name="source">已加载 <c>Book</c> 和 <c>Member</c> 导航属性的借阅实体。</param>
    /// <returns>包含借阅基本字段、图书标题、会员姓名及推导状态的 <c>ReadLoanDto</c>。</returns>
    /// <remarks>
    /// 复制 <c>Id</c>、<c>BookId</c>、<c>MemberId</c>、<c>LoanDate</c>、<c>DueDate</c>、<c>ReturnDate</c>；
    /// 通过嵌套成员映射得到 <c>BookTitle</c>（源 <c>Book.Title</c>）、<c>MemberFirstName</c>（源 <c>Member.FirstName</c>）
    /// 和 <c>MemberLastName</c>（源 <c>Member.LastName</c>）；<c>Status</c> 直接读取源实体实时计算的只读属性
    /// <c>Loan.Status</c>，不进行持久化或额外改写。
    /// </remarks>
    public partial ReadLoanDto ToReadDto(Loan source);

    /// <summary>
    /// 将创建借阅的请求 DTO 映射为新的借阅实体。
    /// </summary>
    /// <param name="source">已通过模型验证的创建借阅请求数据。</param>
    /// <returns>仅填充外键和日期字段的新 <c>Loan</c> 实例。</returns>
    /// <remarks>
    /// 复制 <c>BookId</c>、<c>MemberId</c>、<c>LoanDate</c>、<c>DueDate</c>；忽略目标 <c>Id</c>（保持 0 由数据库生成）、
    /// <c>Book</c> 与 <c>Member</c>（由服务层绑定已校验的实体）以及 <c>ReturnDate</c>（保持 <c>null</c>，表示新借阅尚未归还）。
    /// 状态为实体只读派生属性，不在此处赋值。
    /// </remarks>
    [MapperIgnoreTarget(nameof(Loan.Id))]
    [MapperIgnoreTarget(nameof(Loan.Book))]
    [MapperIgnoreTarget(nameof(Loan.Member))]
    [MapperIgnoreTarget(nameof(Loan.ReturnDate))]
    public partial Loan ToEntity(CreateLoanDto source);
}