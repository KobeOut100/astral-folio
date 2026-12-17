using LibraryManagement.Api.DTOs.Loans;
using LibraryManagement.Api.DTOs.Members;
using LibraryManagement.Api.Entities;
using LibraryManagement.IntegrationTests.Utils;
using System.Net;

namespace LibraryManagement.IntegrationTests;

/// <summary>
/// 会员（Members）集成测试：覆盖会员详情与列表查询（排序、空结果、停用会员展示、分页越界回退）、
/// 资料更新（成功持久化、不影响停用状态、未找到与字段校验失败）、软停用与恢复（幂等、404、未归还借阅冲突），
/// 以及会员借阅列表（存在性、空列表、仅限本人或馆员访问、日期倒序与包含已归还记录）。
/// </summary>
/// <remarks>
/// 每个测试前基类重建 InMemory 数据库并登录默认馆员，本类不额外预置会员；因此测试初始没有任何 Member 记录。
/// 删除接口为软停用：保留会员记录并将 <c>IsActive</c> 置为 <c>false</c>，可通过恢复接口重新激活，数据持久化通过 GET 详情间接验证。
/// </remarks>
[TestFixture]
internal class MembersTests : IntegrationTestsBase
{
    /// <summary>当前夹具专用的 InMemory 数据库名称，确保与其他测试类数据隔离。</summary>
    protected override string DatabaseName => nameof(MembersTests);

    /// <summary>会员控制器相对路由前缀，供基类 GET/POST/PUT/PATCH 辅助方法构造请求。</summary>
    protected override string BaseUrl => "/api/members";

    // 会员测试使用的固定姓名、成对的不同邮箱（避免注册接口的邮箱唯一约束冲突）及不存在的 ID。
    private const string FirstNameJane = "Jane";
    private const string LastNameSmith = "Smith";
    private const string FirstNameJohn = "John";
    private const string LastNameBrown = "Brown";
    private const string Email1 = "email1@gmail.com";
    private const string Email2 = "email2@gmail.com";
    private const int NonExistentMemberId = 99;

    /// <summary>
    /// 注册一个默认活跃会员（Jane Smith），再 GET 其详情，验证返回 200 OK 且响应 DTO 非空并与创建结果全字段相等
    /// （包括 Id、姓名及 <c>IsActive = true</c>）。
    /// </summary>
    [Test]
    public async Task GetById_ShouldReturnMember()
    {
        var createdMember = await TestDataFactory.CreateMemberAsync(
            firstName: FirstNameJane, lastName: LastNameSmith);

        var getResponse = await GetByIdAsync(createdMember.Id);

        Assert.That(getResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));

        var fetchedMember = await getResponse.ReadPayloadAsync<ReadMemberDto>();

        Assert.That(fetchedMember, Is.Not.Null);
        // createdMember 来自注册成功响应；详情读取值应与创建结果完全一致，包括活跃标志。
        Assert.That(fetchedMember, Is.EqualTo(createdMember));
    }

    /// <summary>
    /// 使用不存在的会员 ID（99）调用 GET 会员详情，验证返回 404 NotFound，且 ProblemDetails 的
    /// <c>Detail</c> 包含该 ID 文本。
    /// </summary>
    [Test]
    public async Task GetById_ShouldReturnNotFound_WhenTheMemberDoesNotExist()
    {
        var getResponse = await GetByIdAsync(NonExistentMemberId);

        Assert.That(getResponse.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        await getResponse.AssertThatProblemDetailsContain(
            NonExistentMemberId.ToString());
    }

    /// <summary>
    /// 依次注册两名不同邮箱的会员，获取全部会员列表，验证返回 200 OK、正文按 Id 升序为
    /// <c>[member1, member2]</c>，且分页头为总数 2、总页数 1。
    /// </summary>
    [Test]
    public async Task GetAll_ShouldReturnAllCreatedMembers_OrderedById()
    {
        var member1 = await TestDataFactory.CreateMemberAsync(
            FirstNameJane, LastNameSmith, Email1);
        var member2 = await TestDataFactory.CreateMemberAsync(
            FirstNameJohn, LastNameBrown, Email2);

        var response = await GetAllAsync();

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var members = await response.ReadPayloadAsync<List<ReadMemberDto>>();

        Assert.That(members, Is.Not.Null);
        // 未指定排序参数时会员列表默认按 Id 升序；先注册的 member1 应排在 member2 前。
        Assert.That(members, Is.EqualTo([member1, member2]));

        // 默认 pageSize=10，两条记录位于同一页，分页头按全部记录计算。
        response.AssertThatPaginationHeadersAre(totalCount: 2, totalPages: 1);
    }

    /// <summary>
    /// 在尚未注册任何会员的干净数据库上获取会员列表，验证返回 200 OK、正文为空集合，
    /// 且分页头为总数 0、总页数 0。
    /// </summary>
    [Test]
    public async Task GetAll_ShouldReturnEmptyCollection_WhenNoMembersExist()
    {
        // 基类 SetUp 仅创建馆员 Identity 用户与角色，不新增 Member 实体，故会员表初始为空。
        var response = await GetAllAsync();

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var members = await response.ReadPayloadAsync<List<ReadMemberDto>>();

        Assert.That(members, Is.Not.Null);
        Assert.That(members, Is.Empty);

        // 空结果不应分页为 1 页，总页数应为 0。
        response.AssertThatPaginationHeadersAre(totalCount: 0, totalPages: 0);
    }

    /// <summary>
    /// 准备一名活跃会员与一名已停用会员，获取全部会员列表，验证返回 200 OK 且按 Id 顺序投影的
    /// <c>(Id, IsActive)</c> 为 <c>[(活跃会员ID, true), (停用会员ID, false)]</c>，确认列表未过滤停用会员。
    /// </summary>
    [Test]
    public async Task GetAll_ShouldIncludeInactiveMembers()
    {
        var activeMember = await TestDataFactory.CreateMemberAsync(
            FirstNameJane, LastNameSmith, Email1);
        var inactiveMember = await TestDataFactory.CreateInactiveMemberAsync(
            FirstNameJohn, LastNameBrown, Email2);

        var response = await GetAllAsync();

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var members = await response.ReadPayloadAsync<List<ReadMemberDto>>();

        Assert.That(members, Is.Not.Null);
        // Delete 端点只将 IsActive 置为 false 而不物理删除记录，因此列表应同时包含两名会员并保留真实状态。
        Assert.That(
            members.Select(member => (member.Id, member.IsActive)),
            Is.EqualTo([(activeMember.Id, true), (inactiveMember.Id, false)]));
    }

    /// <summary>
    /// 注册 5 名姓氏依次为 <c>Member1</c> 至 <c>Member5</c> 的会员，请求第 2 页、每页 3 条，
    /// 验证返回 200 OK，正文姓氏为 <c>["Member4", "Member5"]</c>，且分页头为总数 5、总页数 2。
    /// </summary>
    [Test]
    public async Task GetAll_ShouldRespectPagination_AndSetResponseHeaders()
    {
        // 每次使用不同的姓氏与邮箱，模拟连续注册并产生递增 Id，确保按 Id 升序时次序可预测。
        for (int i = 1; i <= 5; ++i)
        {
            await TestDataFactory.CreateMemberAsync(
                lastName: $"Member{i}", email: $"email{i}@gmail.com");
        }

        var response = await GetWithQuery(BaseUrl, new()
        {
            ["pageNumber"] = "2",
            ["pageSize"] = "3"
        });

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var members = await response.ReadPayloadAsync<List<ReadMemberDto>>();

        Assert.That(members, Is.Not.Null);
        // 默认按 Id 升序，第 2 页跳过前 3 条，应只含第 4、5 条（Member4、Member5）。
        Assert.That(
            members.Select(member => member.LastName),
            Is.EqualTo(["Member4", "Member5"]));

        // 分页头返回完整结果集计数：共 5 条，每页 3 条向上取整为 2 页。
        response.AssertThatPaginationHeadersAre(totalCount: 5, totalPages: 2);
    }

    /// <summary>
    /// 注册 3 名会员（姓氏 Member1 至 Member3）后传入越界分页参数 <c>pageNumber=0</c>、<c>pageSize=0</c>，
    /// 验证接口回退到第 1 页每页 1 条并返回 200 OK，正文只含 <c>Member1</c>，分页头为总数 3、总页数 3。
    /// </summary>
    [Test]
    public async Task GetAll_ShouldFallBackToValidPagination_WhenParametersAreOutOfRange()
    {
        for (int i = 1; i <= 3; ++i)
        {
            await TestDataFactory.CreateMemberAsync(
                lastName: $"Member{i}", email: $"email{i}@gmail.com");
        }

        var response = await GetWithQuery(BaseUrl, new()
        {
            ["pageNumber"] = "0",
            ["pageSize"] = "0"
        });

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var members = await response.ReadPayloadAsync<List<ReadMemberDto>>();

        Assert.That(members, Is.Not.Null);
        // 分页参数 setter 将小于 1 的 PageNumber 和 PageSize 都夹为 1，故第 1 页每页 1 条只返回 Member1；
        // 不是返回 400，也不是把 pageSize=0 当作每页全部记录。
        Assert.That(
            members.Select(member => member.LastName),
            Is.EqualTo(["Member1"]));

        // 总数仍按全部 3 条统计，总页数为 ceil(3 / 1) = 3。
        response.AssertThatPaginationHeadersAre(totalCount: 3, totalPages: 3);
    }

    /// <summary>
    /// 注册活跃会员 Jane Smith，发送 PUT 请求将姓名更新为 John Brown，验证返回 200 OK，
    /// 响应 DTO 保留原 Id 与活跃状态且仅姓名字段变化，再读取详情确认更新结果已持久化。
    /// </summary>
    [Test]
    public async Task Update_ShouldReturnUpdatedMember()
    {
        var createdMember = await TestDataFactory.CreateMemberAsync(FirstNameJane, LastNameSmith);

        var updateDto = new UpdateMemberDto
        {
            FirstName = FirstNameJohn,
            LastName = LastNameBrown
        };
        var updateResponse = await PutAsync(updateDto, createdMember.Id);

        Assert.That(updateResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var updatedMember = await updateResponse.ReadPayloadAsync<ReadMemberDto>();

        // 以创建结果为基础只替换姓名，Id、IsActive=true 等其他字段应保持不变，避免更新意外重置状态。
        var expectedMember = createdMember with
        {
            FirstName = FirstNameJohn,
            LastName = LastNameBrown
        };

        Assert.That(updatedMember, Is.EqualTo(expectedMember));

        // 通过公开会员详情接口再次读取，确认 PUT 的修改已持久化且不是仅在写响应中返回新值。
        await AssertMemberExistsInTheDatabase(expectedMember);
    }

    /// <summary>
    /// 准备一名已停用会员，通过 PUT 仅更新其姓名为 John Brown，验证返回 200 OK，
    /// 响应正文非空且 <c>IsActive</c> 仍为 <c>false</c>；本用例不断言姓名结果或数据库回读。
    /// </summary>
    [Test]
    public async Task Update_ShouldNotChangeActiveStatus()
    {
        var inactiveMember = await TestDataFactory.CreateInactiveMemberAsync(FirstNameJane, LastNameSmith);

        var updateDto = new UpdateMemberDto
        {
            FirstName = FirstNameJohn,
            LastName = LastNameBrown
        };
        var updateResponse = await PutAsync(updateDto, inactiveMember.Id);

        Assert.That(updateResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var updatedMember = await updateResponse.ReadPayloadAsync<ReadMemberDto>();

        Assert.That(updatedMember, Is.Not.Null);
        // UpdateMemberDto 不含 IsActive，资料更新不应隐式重新激活已停用会员。
        Assert.That(updatedMember.IsActive, Is.False);
    }

    /// <summary>
    /// 使用合法的新姓名数据 PUT 更新不存在的会员 ID（99），验证返回 404 NotFound，
    /// 且 ProblemDetails 的 <c>Detail</c> 包含该 ID 文本。
    /// </summary>
    [Test]
    public async Task Update_ShouldReturnNotFound_WhenNoMemberWithTheGivenIdExists()
    {
        var updateDto = new UpdateMemberDto
        {
            FirstName = FirstNameJohn,
            LastName = LastNameBrown
        };
        var updateResponse = await PutAsync(updateDto, NonExistentMemberId);

        Assert.That(updateResponse.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        await updateResponse.AssertThatProblemDetailsContain(
            NonExistentMemberId.ToString());
    }

    /// <summary>
    /// 注册活跃会员后，以空字符串作为 <c>FirstName</c>（<c>LastName</c> 保持有效）提交 PUT 更新，
    /// 验证返回 400 BadRequest，验证错误字典包含 <c>FirstName</c> 键，并读取详情确认数据库中的会员资料未被修改。
    /// </summary>
    [Test]
    public async Task Update_ShouldReturnBadRequest_WhenNameIsInvalid()
    {
        var createdMember = await TestDataFactory.CreateMemberAsync(FirstNameJane, LastNameSmith);

        var updateDto = new UpdateMemberDto
        {
            FirstName = string.Empty,
            LastName = LastNameBrown
        };
        var updateResponse = await PutAsync(updateDto, createdMember.Id);

        Assert.That(updateResponse.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        // 端点上的 FluentValidation 验证过滤器按属性名生成 Errors 键，FirstName 为空触发该键的错误。
        await updateResponse.AssertThatValidationErrorsContain("FirstName");

        // 校验应发生在修改实体之前：重新 GET 应仍返回注册时的 Jane Smith 与 IsActive=true。
        await AssertMemberExistsInTheDatabase(createdMember);
    }

    /// <summary>
    /// 注册活跃会员后调用 DELETE，验证返回 204 NoContent，并读取详情确认记录仍存在且仅 <c>IsActive</c> 变为 <c>false</c>。
    /// </summary>
    [Test]
    public async Task Delete_ShouldReturnNoContent_AndDeactivateMember()
    {
        var createdMember = await TestDataFactory.CreateMemberAsync();

        var deleteResponse = await DeleteAsync(createdMember.Id);
        Assert.That(deleteResponse.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));

        // DELETE 是软停用：并非从会员表移除，故仍能 GET 到同一会员，只是 IsActive 已持久化为 false。
        await AssertMemberExistsInTheDatabase(createdMember with { IsActive = false });
    }

    /// <summary>
    /// 准备一名已停用会员后再次调用 DELETE，验证操作幂等：仍返回 204 NoContent，
    /// 且回读详情确认会员状态保持 <c>IsActive = false</c> 不变。
    /// </summary>
    [Test]
    public async Task Delete_ShouldReturnNoContent_WhenMemberIsAlreadyInactive()
    {
        // 工厂方法已注册并停用一次；再次 DELETE 不应因已停用而报错或改变其他字段。
        var inactiveMember = await TestDataFactory.CreateInactiveMemberAsync();

        var deleteResponse = await DeleteAsync(inactiveMember.Id);
        Assert.That(deleteResponse.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));

        await AssertMemberExistsInTheDatabase(inactiveMember);
    }

    /// <summary>
    /// 对不存在的会员 ID（99）调用 DELETE，验证返回 404 NotFound，且 ProblemDetails 的
    /// <c>Detail</c> 包含该 ID 文本。
    /// </summary>
    [Test]
    public async Task Delete_ShouldReturnNotFound_WhenNoMemberWithTheGivenIdExists()
    {
        var deleteResponse = await DeleteAsync(NonExistentMemberId);

        Assert.That(deleteResponse.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        await deleteResponse.AssertThatProblemDetailsContain(
            NonExistentMemberId.ToString());
    }

    /// <summary>
    /// 注册会员并为其创建一笔未归还借阅，随后尝试 DELETE 该会员，验证因存在活跃借阅返回 409 Conflict，
    /// ProblemDetails 的 <c>Detail</c> 包含会员 ID，且回读确认会员仍存在并保持 <c>IsActive = true</c>。
    /// </summary>
    [Test]
    public async Task Delete_ShouldReturnConflict_WhenMemberHasActiveLoans()
    {
        var createdMember = await TestDataFactory.CreateMemberAsync();
        // 无参工厂方法会自动准备默认图书（含作者和必要分类）并创建今天借出、未归还的借阅。
        await TestDataFactory.CreateLoanForMemberAsync(createdMember.Id);

        var deleteResponse = await DeleteAsync(createdMember.Id);

        Assert.That(deleteResponse.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
        // 冲突应阻止整个停用操作，而不是先停用再返回错误；因此会员仍为活跃且详情字段不变。
        await deleteResponse.AssertThatProblemDetailsContain(
            createdMember.Id.ToString());

        await AssertMemberExistsInTheDatabase(createdMember);
    }

    /// <summary>
    /// 注册会员并创建一笔已归还的借阅（存在 ReturnDate），随后 DELETE 该会员，
    /// 验证返回 204 NoContent，且回读确认会员仍存在但 <c>IsActive</c> 已变为 <c>false</c>。
    /// </summary>
    [Test]
    public async Task Delete_ShouldReturnNoContent_WhenAllLoansOfTheMemberWereReturned()
    {
        var createdMember = await TestDataFactory.CreateMemberAsync();
        // 该工厂方法先借出再归还，唯一借阅的 ReturnDate 非空，不构成活跃借阅冲突。
        await TestDataFactory.CreateReturnedLoanForMemberAsync(createdMember.Id);

        var deleteResponse = await DeleteAsync(createdMember.Id);

        Assert.That(deleteResponse.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));

        await AssertMemberExistsInTheDatabase(createdMember with { IsActive = false });
    }

    /// <summary>
    /// 准备待停用会员与另一名会员，仅为另一名会员创建一笔未归还借阅，再 DELETE 待停用会员，
    /// 验证返回 204 NoContent（其他会员的活跃借阅不会误阻止本次停用）；本用例未回读待停用会员状态。
    /// </summary>
    [Test]
    public async Task Delete_ShouldNotBeBlocked_ByActiveLoansOfOtherMembers()
    {
        var memberToDelete = await TestDataFactory.CreateMemberAsync(
            FirstNameJane, LastNameSmith, Email1);
        var otherMember = await TestDataFactory.CreateMemberAsync(
            FirstNameJohn, LastNameBrown, Email2);
        await TestDataFactory.CreateLoanForMemberAsync(otherMember.Id);

        var deleteResponse = await DeleteAsync(memberToDelete.Id);

        // 活跃借阅检查必须按路由中的会员 ID 过滤；只需断言请求成功，其他会员的借阅保留不受影响。
        // 本用例仅断言状态码，未通过详情接口额外核验 memberToDelete 的 IsActive。
        Assert.That(deleteResponse.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
    }

    /// <summary>
    /// 准备一名已停用会员，调用无请求体的恢复端点，验证返回 204 NoContent，
    /// 并读取详情确认记录保留原 Id、姓名且 <c>IsActive</c> 已恢复为 <c>true</c>。
    /// </summary>
    [Test]
    public async Task Restore_ShouldReturnNoContent_AndActivateMember()
    {
        // 工厂方法先注册活跃会员再通过 DELETE 停用，得到 IsActive=false 的前置状态。
        var inactiveMember = await TestDataFactory.CreateInactiveMemberAsync();

        var restoreResponse = await RestoreAsync(inactiveMember.Id);

        Assert.That(restoreResponse.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));

        // 恢复只切换活跃标志，不创建新会员或改变 Id、姓名，故以停用副本仅修改 IsActive 作为期望值。
        await AssertMemberExistsInTheDatabase(inactiveMember with { IsActive = true });
    }

    /// <summary>
    /// 对已处于活跃状态的会员调用恢复端点，验证操作幂等：返回 204 NoContent，
    /// 且回读详情确认会员 DTO（包括 <c>IsActive = true</c>）保持不变。
    /// </summary>
    [Test]
    public async Task Restore_ShouldReturnNoContent_WhenMemberIsAlreadyActive()
    {
        var createdMember = await TestDataFactory.CreateMemberAsync();

        var restoreResponse = await RestoreAsync(createdMember.Id);

        Assert.That(restoreResponse.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));

        // 重复恢复不应创建重复记录或改变其他字段。
        await AssertMemberExistsInTheDatabase(createdMember);
    }

    /// <summary>
    /// 对不存在的会员 ID（99）调用恢复端点，验证返回 404 NotFound，且 ProblemDetails 的
    /// <c>Detail</c> 包含该 ID 文本。
    /// </summary>
    [Test]
    public async Task Restore_ShouldReturnNotFound_WhenNoMemberWithTheGivenIdExists()
    {
        var restoreResponse = await RestoreAsync(NonExistentMemberId);

        Assert.That(restoreResponse.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        await restoreResponse.AssertThatProblemDetailsContain(
            NonExistentMemberId.ToString());
    }

    /// <summary>
    /// 使用默认馆员客户端 GET 不存在会员（ID 99）的借阅列表，验证返回 404 NotFound，
    /// 且 ProblemDetails 的 <c>Detail</c> 包含该会员 ID。
    /// </summary>
    [Test]
    public async Task GetLoans_ShouldReturnNotFound_WhenMemberDoesNotExist()
    {
        var getLoansResponse = await Client.GetAsync(
            $"{BaseUrl}/{NonExistentMemberId}/loans");

        Assert.That(getLoansResponse.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        await getLoansResponse.AssertThatProblemDetailsContain(
            NonExistentMemberId.ToString());
    }

    /// <summary>
    /// 注册一个尚无借阅的会员，使用默认馆员客户端 GET 其借阅列表，验证返回 200 OK、
    /// 正文非空且为空集合；本用例未断言分页响应头。
    /// </summary>
    [Test]
    public async Task GetLoans_ShouldReturnEmptyCollection_WhenMemberHasNoLoans()
    {
        var createdMember = await TestDataFactory.CreateMemberAsync();

        var getLoansResponse = await Client.GetAsync(
            $"{BaseUrl}/{createdMember.Id}/loans");

        Assert.That(getLoansResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var loans = await getLoansResponse.ReadPayloadAsync<List<ReadLoanDto>>();

        Assert.That(loans, Is.Not.Null);
        Assert.That(loans, Is.Empty);
    }

    /// <summary>
    /// 准备两名会员和一本 5 副本图书，为目标会员创建较早与今天两笔借阅、为另一会员创建一笔借阅，
    /// 使用默认馆员客户端查询目标会员的借阅列表，验证返回 200 OK，只包含目标会员的两笔记录且按
    /// <c>LoanDate</c> 降序为 <c>[较新借阅, 较早借阅]</c>，每条均展开目标会员姓名与图书标题。
    /// </summary>
    [Test]
    public async Task GetLoans_ShouldReturnLoans_ForThatMemberOnly_OrderedByLoanDateDescending()
    {
        var member = await TestDataFactory.CreateMemberAsync(
            FirstNameJane, LastNameSmith, Email1);
        var otherMember = await TestDataFactory.CreateMemberAsync(
            FirstNameJohn, LastNameBrown, Email2);
        // 总副本 5 足够覆盖三笔同时未归还的借阅，避免因库存不足影响准备流程。
        var book = await TestDataFactory.CreateBookAsync(totalCopies: 5);
        var today = DateOnly.FromDateTime(DateTime.Today);

        // 同一会员先创建借出日期较早的记录、再创建今天的记录，验证接口按 LoanDate 倒序而非按 Id 顺序。
        var olderLoan = await TestDataFactory.CreateLoanAsync(
            book.Id, member.Id, loanDate: today.AddDays(-10));
        var newerLoan = await TestDataFactory.CreateLoanAsync(
            book.Id, member.Id, loanDate: today);
        // 另一会员的借阅用于验证结果集按路由中的会员 ID 隔离，不得混入当前会员列表。
        await TestDataFactory.CreateLoanAsync(book.Id, otherMember.Id);

        var getLoansResponse = await Client.GetAsync(
            $"{BaseUrl}/{member.Id}/loans");

        Assert.That(getLoansResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var loans = await getLoansResponse.ReadPayloadAsync<List<ReadLoanDto>>();

        Assert.That(loans, Is.Not.Null);
        Assert.That(
            loans.Select(loan => loan.Id),
            Is.EqualTo([newerLoan.Id, olderLoan.Id]));
        // 除排序与过滤外，借阅 DTO 还应展开 MemberFirstName、MemberLastName 和 BookTitle 关联信息。
        Assert.That(
            loans.Select(loan => (loan.MemberFirstName, loan.MemberLastName, loan.BookTitle)),
            Has.All.EqualTo((FirstNameJane, LastNameSmith, book.Title)));
    }

    /// <summary>
    /// 为会员创建一笔已完成归还的历史借阅，使用默认馆员客户端 GET 其借阅列表，验证返回 200 OK，
    /// 正文恰有 1 条记录，其状态为 <c>Returned</c> 且 <c>ReturnDate</c> 非空（已归还记录不被排除）。
    /// </summary>
    [Test]
    public async Task GetLoans_ShouldIncludeReturnedLoans()
    {
        var member = await TestDataFactory.CreateMemberAsync();
        // 工厂方法先借出再归还，唯一记录具有 ReturnDate 与派生状态 Returned。
        await TestDataFactory.CreateReturnedLoanForMemberAsync(member.Id);

        var getLoansResponse = await Client.GetAsync(
            $"{BaseUrl}/{member.Id}/loans");

        Assert.That(getLoansResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var loans = await getLoansResponse.ReadPayloadAsync<List<ReadLoanDto>>();

        Assert.That(loans, Is.Not.Null);
        Assert.That(loans, Has.Count.EqualTo(1));
        Assert.That(loans[0].Status, Is.EqualTo(LoanStatus.Returned));
        Assert.That(loans[0].ReturnDate, Is.Not.Null);
    }

    /// <summary>
    /// 注册两名不同邮箱的会员，以第一名会员的账号登录并携带其 Bearer token 请求第二名会员的借阅列表，
    /// 验证已认证的 Member 访问他人借阅时返回 403 Forbidden。
    /// </summary>
    [Test]
    public async Task GetLoans_ShouldReturnForbidden_WhenMemberRequestsAnotherMembersLoans()
    {
        var member1 = await TestDataFactory.CreateMemberAsync(
            lastName: LastNameSmith,
            email: Email1);
        var member2 = await TestDataFactory.CreateMemberAsync(
            lastName: LastNameBrown,
            email: Email2);

        // 使用 Email1 和注册时的默认密码 Pa$$word123 登录，新建的 memberClient 携带 Member 角色 JWT。
        var memberClient = await CreateAuthenticatedClientAsync(Email1, "Pa$$word123");

        var getLoansResponse = await memberClient.GetAsync(
            $"{BaseUrl}/{member2.Id}/loans");

        // 端点只要求已认证，会员身份已通过认证与授权；随后按 JWT 的 NameIdentifier 与路由会员的
        // UserId 比对归属，他人访问被业务规则拒绝返回 403，而不是缺少凭据的 401。
        Assert.That(getLoansResponse.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
    }

    /// <summary>
    /// 注册一名会员并以该会员账号登录，请求携带其 Bearer token 访问会员本人的借阅列表，
    /// 验证本人访问通过归属校验并返回 200 OK（本用例仅断言状态码，不检查响应正文）。
    /// </summary>
    [Test]
    public async Task GetLoans_ShouldReturnOk_WhenMemberRequestsOwnLoans()
    {
        var member = await TestDataFactory.CreateMemberAsync(
            lastName: LastNameSmith,
            email: Email1);

        var memberClient = await CreateAuthenticatedClientAsync(Email1, "Pa$$word123");

        var getLoansResponse = await memberClient.GetAsync(
            $"{BaseUrl}/{member.Id}/loans");

        // JWT 的 NameIdentifier 与路由会员的 UserId 匹配，且 Member 已由普通授权策略放行，因此返回 200。
        Assert.That(getLoansResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));
    }

    /// <summary>
    /// 使用默认认证客户端向 <c>/api/members/{id}/restore</c> 发送无请求体 PATCH，模拟馆员恢复会员。
    /// </summary>
    /// <param name="id">要恢复的会员主键；不存在的 ID 也原样发送以覆盖 404 分支。</param>
    /// <returns>恢复端点的原始 HTTP 响应，不自动断言状态码或解析正文。</returns>
    /// <remarks>
    /// 成功时将会员 <c>IsActive</c> 置为 <c>true</c> 并返回 204 无正文；已活跃会员重复恢复保持 204 且状态不变，
    /// 会员不存在返回 404 ProblemDetails。端点无需请求体，因此通过基类无 body PATCH 辅助方法调用。
    /// </remarks>
    private async Task<HttpResponseMessage> RestoreAsync(int id)
    {
        return await PatchWithoutBodyAsync($"{BaseUrl}/{id}/restore");
    }

    /// <summary>
    /// 通过公开会员详情端点 GET <c>/api/members/{expectedMember.Id}</c>，断言返回 200 OK 且响应 DTO
    /// 与期望会员（含 Id、姓名和 <c>IsActive</c>）完全相等，以验证变更已持久化。
    /// </summary>
    /// <param name="expectedMember">期望从详情接口读回的完整会员 DTO，包括预期的活跃/停用状态。</param>
    /// <returns>表示异步回读断言完成的 <see cref="Task"/>；状态码非 200、正文为 null 或不相等时断言失败。</returns>
    /// <remarks>
    /// 方法名中的 Database 指核验数据库持久化结果，实际通过 HTTP GET 读取而非直接访问 DbContext；
    /// 仅发送只读请求，无数据写入副作用。若会员被错误删除，回读将因 404 状态码断言失败。
    /// </remarks>
    private async Task AssertMemberExistsInTheDatabase(ReadMemberDto expectedMember)
    {
        var getMemberResponse = await GetByIdAsync(expectedMember.Id);
        Assert.That(getMemberResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var memberFromGetResponse = await getMemberResponse.ReadPayloadAsync<ReadMemberDto>();
        Assert.That(memberFromGetResponse, Is.EqualTo(expectedMember));
    }
}
