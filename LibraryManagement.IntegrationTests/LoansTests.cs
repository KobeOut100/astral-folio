using LibraryManagement.Api.DTOs.Books;
using LibraryManagement.Api.DTOs.Loans;
using LibraryManagement.Api.DTOs.Members;
using LibraryManagement.Api.Entities;
using LibraryManagement.IntegrationTests.Utils;
using System.Net;

namespace LibraryManagement.IntegrationTests;

/// <summary>
/// 借阅（Loans）集成测试：覆盖馆员查看借阅详情与分页列表（默认排序、筛选、状态筛选、排序及非法筛选）、
/// 创建借阅（成功扣减库存、日期边界、无效引用与库存/会员状态冲突）以及归还借阅（状态转换、未找到与重复归还）。
/// </summary>
/// <remarks>
/// 每个测试由基类 <c>SetUp</c> 重建 InMemory 数据库、创建并登录默认馆员，再运行本类的 <c>SetUp</c>
/// 准备一本有 10 个副本的图书和一名活跃会员。测试通过真实 HTTP 端点读取或修改数据，库存副作用通过
/// 图书详情接口断言；测试间数据互不影响。
/// </remarks>
[TestFixture]
internal class LoansTests : IntegrationTestsBase
{
    /// <summary>当前夹具专用的 InMemory 数据库名称，避免与其他集成测试夹具共享数据。</summary>
    protected override string DatabaseName => nameof(LoansTests);

    /// <summary>借阅控制器相对路由前缀；基类 GET/POST/PUT/PATCH 辅助方法据此拼接或作为请求目标。</summary>
    protected override string BaseUrl => "/api/loans";

    // 前置数据使用的固定值：图书标题、馆藏总数，以及区别于工厂默认 abc@gmail.com 的会员邮箱。
    private const string BookTitle = "Dune";
    private const string SampleEmail = "email1@gmail.com";
    private const int BookTotalCopies = 10;

    // 明显不存在的资源 ID，用于验证 404 与引用缺失校验。
    private const int NonExistentId = 99;

    // 以测试进程运行时的本地日期作为统一日期基准，供借出、到期和归还断言共享。
    private static readonly DateOnly Today = DateOnly.FromDateTime(DateTime.Today);

    // 每个测试开始前由 CreateBookAndMember 填充的基础图书（《Dune》，10 个副本）与默认活跃会员。
    private ReadBookDto _book = null!;
    private ReadMemberDto _member = null!;

    /// <summary>
    /// 在基类清库并配置馆员认证后，为当前测试创建一本 10 个副本的《Dune》和一名默认活跃会员并保存到字段。
    /// </summary>
    /// <returns>表示异步数据准备完成的 <see cref="Task"/>。</returns>
    /// <remarks>
    /// 每测试重新执行，写入测试 InMemory 数据库；图书通过默认分类与默认作者创建，可用副本应由服务端初始化为 10。
    /// 借阅不会被预先创建，列表为空的测试依赖这一事实。
    /// </remarks>
    [SetUp]
    public async Task CreateBookAndMember()
    {
        // 通过数据工厂经 HTTP 端点创建前置资源：确保默认分类存在，并新增默认作者、图书与注册会员。
        _book = await TestDataFactory.CreateBookAsync(BookTitle, BookTotalCopies);
        _member = await TestDataFactory.CreateMemberAsync();
    }

    /// <summary>
    /// 为现有图书和会员创建一笔未归还借阅，再 GET 借阅详情，验证返回 200 OK 且 DTO 完整包含
    /// 图书标题、会员姓名、借阅/到期日期、空归还日期以及派生的 <c>Active</c> 状态。
    /// </summary>
    [Test]
    public async Task GetById_ShouldReturnLoan_WithBookAndMemberDetails()
    {
        // 显式给出今天借出、14 天后到期，未归还且到期日未过，服务端应判定为 Active。
        var createdLoan = await TestDataFactory.CreateLoanAsync(
            _book.Id, _member.Id, Today, Today.AddDays(14));

        var getResponse = await GetByIdAsync(createdLoan.Id);

        Assert.That(getResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));

        var fetchedLoan = await getResponse.ReadPayloadAsync<ReadLoanDto>();

        // 借阅记录通过外键关联图书和会员，响应 DTO 还必须展开 BookTitle 与 MemberFirstName/MemberLastName，
        // 全字段相等断言同时验证日期、空 ReturnDate 和派生状态没有错位。
        Assert.That(fetchedLoan, Is.EqualTo(new ReadLoanDto
        {
            Id = createdLoan.Id,
            BookId = _book.Id,
            BookTitle = BookTitle,
            MemberId = _member.Id,
            MemberFirstName = _member.FirstName,
            MemberLastName = _member.LastName,
            LoanDate = Today,
            DueDate = Today.AddDays(14),
            ReturnDate = null,
            Status = LoanStatus.Active
        }));
    }

    /// <summary>
    /// 使用不存在的借阅 ID 调用 GET 借阅详情，验证返回 404 NotFound，且 ProblemDetails 的
    /// <c>Detail</c> 包含该 ID 文本。
    /// </summary>
    [Test]
    public async Task GetById_ShouldReturnNotFound_WhenTheLoanDoesNotExist()
    {
        var getResponse = await GetByIdAsync(NonExistentId);

        Assert.That(getResponse.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        // 错误详情应包含资源 ID 以便定位；辅助断言只检查 Detail 的 ID 子串，不校验其他字段。
        await getResponse.AssertThatProblemDetailsContain(NonExistentId.ToString());
    }

    /// <summary>
    /// 未传排序和分页参数时获取借阅列表：先后创建借出日期不同但同书同会员的两笔借阅，
    /// 验证返回 200 OK、响应体按 Id 升序为 <c>[loan1, loan2]</c>，且分页头为总数 2、总页数 1。
    /// </summary>
    [Test]
    public async Task GetAll_ShouldReturnAllLoans_OrderedById_ByDefault()
    {
        // loan1 借出日期更晚但先创建、Id 更小；若默认按日期排序顺序会反转，因此可区分两种排序规则。
        var loan1 = await TestDataFactory.CreateLoanAsync(
            _book.Id, _member.Id, loanDate: Today);
        var loan2 = await TestDataFactory.CreateLoanAsync(
            _book.Id, _member.Id, loanDate: Today.AddDays(-5));

        var response = await GetAllAsync();

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var loans = await response.ReadPayloadAsync<List<ReadLoanDto>>();

        Assert.That(loans, Is.Not.Null);
        // 未指定 sortBy 时服务端回退为 Id 升序；两条记录不超过默认 pageSize=10，同页返回。
        Assert.That(loans, Is.EqualTo([loan1, loan2]));

        // 验证分页响应头：总记录 2 条，按默认每页 10 条计算总页数为 1。
        response.AssertThatPaginationHeadersAre(totalCount: 2, totalPages: 1);
    }

    /// <summary>
    /// 在不存在任何借阅的干净测试数据上获取借阅列表，验证返回 200 OK、正文为空集合，
    /// 且分页头为总数 0、总页数 0。
    /// </summary>
    [Test]
    public async Task GetAll_ShouldReturnEmptyCollection_WhenNoLoansExist()
    {
        // 基类与本类 SetUp 只准备馆员、一本书和一名会员，不创建借阅，因此无需额外清理。
        var response = await GetAllAsync();

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var loans = await response.ReadPayloadAsync<List<ReadLoanDto>>();

        Assert.That(loans, Is.Not.Null);
        Assert.That(loans, Is.Empty);

        // 空集合的 TotalPages 应按 0 返回，而不是至少 1 页。
        response.AssertThatPaginationHeadersAre(totalCount: 0, totalPages: 0);
    }

    /// <summary>
    /// 连续创建 5 笔借阅后请求第 2 页、每页 3 条，验证返回 200 OK，正文为按 Id 升序的第 4、5 条记录
    /// （共 2 条），且分页头为总数 5、总页数 2。
    /// </summary>
    [Test]
    public async Task GetAll_ShouldRespectPagination_AndSetResponseHeaders()
    {
        var loanIds = new List<int>();
        for (int i = 1; i <= 5; ++i)
        {
            var loan = await TestDataFactory.CreateLoanAsync(_book.Id, _member.Id);
            loanIds.Add(loan.Id);
        }

        var response = await GetWithQuery(BaseUrl, new()
        {
            ["pageNumber"] = "2",
            ["pageSize"] = "3"
        });

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var loans = await response.ReadPayloadAsync<List<ReadLoanDto>>();

        Assert.That(loans, Is.Not.Null);
        // 未指定 sortBy，默认 Id 升序与创建顺序一致；跳过前 3 条后剩余 loanIds[3] 和 loanIds[4] 两条。
        Assert.That(loans.Select(loan => loan.Id), Is.EqualTo(loanIds[3..]));

        // 总数按全部 5 条计算，总页数为 ceil(5 / 3) = 2，而不是当前页条数。
        response.AssertThatPaginationHeadersAre(totalCount: 5, totalPages: 2);
    }

    /// <summary>
    /// 为默认会员和另一名会员各创建一笔借阅，使用 <c>memberId</c> 查询默认会员的借阅，
    /// 验证返回 200 OK 且只包含该会员自己的借阅 ID。
    /// </summary>
    [Test]
    public async Task GetAll_ShouldFilterByMemberId()
    {
        var otherMember = await TestDataFactory.CreateMemberAsync(
            "John", "Brown", SampleEmail);
        var loan = await TestDataFactory.CreateLoanAsync(_book.Id, _member.Id);
        await TestDataFactory.CreateLoanAsync(_book.Id, otherMember.Id);

        var response = await GetWithQuery(BaseUrl,
            new() { ["memberId"] = _member.Id.ToString() });

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var loans = await response.ReadPayloadAsync<List<ReadLoanDto>>();

        Assert.That(loans, Is.Not.Null);
        // 两笔借阅来自不同会员，按 memberId 等值筛选后应排除 otherMember 的借阅。
        Assert.That(loans.Select(loan => loan.Id), Is.EqualTo([loan.Id]));
    }

    /// <summary>
    /// 为同一会员借出两本不同的图书，使用 <c>bookId</c> 查询第二本书的借阅，
    /// 验证返回 200 OK 且只包含该书对应的借阅 ID。
    /// </summary>
    [Test]
    public async Task GetAll_ShouldFilterByBookId()
    {
        var otherBook = await TestDataFactory.CreateBookAsync(
            _book.CategoryId, "Emma");
        await TestDataFactory.CreateLoanAsync(_book.Id, _member.Id);
        var loan = await TestDataFactory.CreateLoanAsync(otherBook.Id, _member.Id);

        var response = await GetWithQuery(BaseUrl,
            new() { ["bookId"] = otherBook.Id.ToString() });

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var loans = await response.ReadPayloadAsync<List<ReadLoanDto>>();

        Assert.That(loans, Is.Not.Null);
        // 同一会员可有多笔借阅，筛选条件限定为 otherBook.Id，因此应排除 _book 的借阅。
        Assert.That(loans.Select(loan => loan.Id), Is.EqualTo([loan.Id]));
    }

    /// <summary>
    /// 同时准备未到期未归还（Active）、已过期未归还（Overdue）和已归还（Returned）三笔借阅，
    /// 按枚举名称查询 <c>loanStatus</c>，验证每次返回 200 OK，且只返回对应状态的借阅 ID 与状态值。
    /// </summary>
    /// <param name="loanStatus">本次筛选并期望返回的唯一借阅状态：Active、Overdue 或 Returned。</param>
    [TestCase(LoanStatus.Active)]
    [TestCase(LoanStatus.Overdue)]
    [TestCase(LoanStatus.Returned)]
    public async Task GetAll_ShouldFilterByLoanStatus(LoanStatus loanStatus)
    {
        // 状态是派生值：未归还且今天未超过 DueDate 为 Active，未归还且 DueDate 早于今天为 Overdue；
        var activeLoan = await TestDataFactory.CreateLoanAsync(
            _book.Id, _member.Id, Today.AddDays(-3), Today.AddDays(11));
        var overdueLoan = await TestDataFactory.CreateLoanAsync(
            _book.Id, _member.Id, Today.AddDays(-20), Today.AddDays(-6));
        // 先创建并归还，ReturnDate 已设置；即使到期日在未来，状态也应优先为 Returned。
        var returnedLoan = await TestDataFactory.CreateReturnedLoanAsync(
            _book.Id, _member.Id);

        var loanIdsByStatus = new Dictionary<LoanStatus, int>
        {
            [LoanStatus.Active] = activeLoan.Id,
            [LoanStatus.Overdue] = overdueLoan.Id,
            [LoanStatus.Returned] = returnedLoan.Id
        };

        var response = await GetWithQuery(BaseUrl,
            new() { ["loanStatus"] = loanStatus.ToString() });

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var loans = await response.ReadPayloadAsync<List<ReadLoanDto>>();

        Assert.That(loans, Is.Not.Null);
        // 三种状态各有且仅有一条记录，查询参数使用 LoanStatus 枚举名，结果应精确匹配对应 ID 与状态。
        Assert.That(loans.Select(loan => loan.Id), Is.EqualTo([loanIdsByStatus[loanStatus]]));
        Assert.That(loans.Select(loan => loan.Status), Is.EqualTo([loanStatus]));
    }

    /// <summary>
    /// 创建三笔借出日期与到期日期各不相同的借阅，按指定的 <c>LoanDate</c> 或 <c>DueDate</c> 字段及
    /// <c>Asc</c>/<c>Desc</c> 方向查询，验证返回 200 OK、共 3 条，且结果按该字段严格升序或降序排列。
    /// </summary>
    /// <param name="sortBy">排序字段名，取 <c>LoanDate</c> 或 <c>DueDate</c>。</param>
    /// <param name="sortDirection">排序方向，取 <c>Asc</c>（升序）或 <c>Desc</c>（降序）。</param>
    [TestCase(nameof(ReadLoanDto.LoanDate), "Asc")]
    [TestCase(nameof(ReadLoanDto.LoanDate), "Desc")]
    [TestCase(nameof(ReadLoanDto.DueDate), "Asc")]
    [TestCase(nameof(ReadLoanDto.DueDate), "Desc")]
    public async Task GetAll_ShouldSortBy(string sortBy, string sortDirection)
    {
        // 三笔记录的 LoanDate 为今天、今天-10、今天-5，DueDate 为今天+10、今天+20、今天+5，
        // 两列均无并列值，可独立检验每种排序方向而不受 Id 次序影响。
        await TestDataFactory.CreateLoanAsync(
            _book.Id, _member.Id, Today, Today.AddDays(10));
        await TestDataFactory.CreateLoanAsync(
            _book.Id, _member.Id, Today.AddDays(-10), Today.AddDays(20));
        await TestDataFactory.CreateLoanAsync(
            _book.Id, _member.Id, Today.AddDays(-5), Today.AddDays(5));

        var response = await GetWithQuery(BaseUrl, new()
        {
            ["sortBy"] = sortBy,
            ["sortDirection"] = sortDirection
        });

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var loans = await response.ReadPayloadAsync<List<ReadLoanDto>>();

        Assert.That(loans, Is.Not.Null);
        Assert.That(loans, Has.Count.EqualTo(3));
        // 根据请求方向选择 NUnit 的升序/降序约束，并按 DTO 属性名读取实际排序键。
        Assert.That(loans, sortDirection == "Asc"
            ? Is.Ordered.Ascending.By(sortBy)
            : Is.Ordered.Descending.By(sortBy));
    }

    /// <summary>
    /// 以无法绑定为 <see cref="LoanStatus"/> 枚举成员的字符串 <c>Lost</c> 作为 <c>loanStatus</c> 查询列表，
    /// 验证模型校验失败返回 400 BadRequest，且验证错误字典包含 <c>LoanStatus</c> 键。
    /// </summary>
    [Test]
    public async Task GetAll_ShouldReturnBadRequest_WhenLoanStatusIsInvalid()
    {
        // 枚举查询参数绑定发生在端点执行前，非法值应产生针对 LoanStatus 字段的自动验证错误。
        var response = await GetWithQuery(BaseUrl, new() { ["loanStatus"] = "Lost" });

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        await response.AssertThatValidationErrorsContain("LoanStatus");
    }

    /// <summary>
    /// 以有效图书、活跃会员及今天借出/14 天后到期的数据提交创建借阅请求，验证返回 201 Created，
    /// 响应包含新生成的 ID、图书标题、会员 ID、日期、空归还日期和 Active 状态，<c>Location</c> 头指向
    /// <c>/api/loans/{id}</c>，并通过图书详情确认可用副本从 10 减为 9。
    /// </summary>
    [Test]
    public async Task Create_ShouldReturnCreated_AndDecreaseAvailableCopies()
    {
        var createDto = new CreateLoanDto
        {
            BookId = _book.Id,
            MemberId = _member.Id,
            LoanDate = Today,
            DueDate = Today.AddDays(14)
        };

        var createResponse = await PostAsync(createDto);

        Assert.That(createResponse.StatusCode, Is.EqualTo(HttpStatusCode.Created));

        var createdLoan = await createResponse.ReadPayloadAsync<ReadLoanDto>();

        Assert.That(createdLoan, Is.Not.Null);
        Assert.That(createdLoan.Id, Is.GreaterThan(0));
        Assert.That(createdLoan.BookId, Is.EqualTo(_book.Id));
        // 响应应展开借阅关联的图书标题，而不只是返回 BookId。
        Assert.That(createdLoan.BookTitle, Is.EqualTo(BookTitle));
        Assert.That(createdLoan.MemberId, Is.EqualTo(_member.Id));
        Assert.That(createdLoan.LoanDate, Is.EqualTo(Today));
        Assert.That(createdLoan.DueDate, Is.EqualTo(Today.AddDays(14)));
        Assert.That(createdLoan.ReturnDate, Is.Null);
        Assert.That(createdLoan.Status, Is.EqualTo(LoanStatus.Active));

        // CreatedAtAction 生成的 Location 是绝对 URI；这里只比较绝对路径是否为借阅详情路由。
        Assert.That(createResponse.GetLocation(),
            Is.EqualTo($"{BaseUrl}/{createdLoan.Id}"));

        // 核对库存副作用：创建借阅使图书可用副本减少 1；若借阅未持久化或多扣减，该断言会失败。
        await AssertAvailableCopies(_book.Id, BookTotalCopies - 1);
    }

    /// <summary>
    /// 以借出日期与到期日期同为今天的边界数据提交创建借阅请求，验证该相等日期被接受并返回 201 Created。
    /// </summary>
    [Test]
    public async Task Create_ShouldReturnCreated_WhenLoanDateEqualsDueDate()
    {
        var createResponse = await PostAsync(new CreateLoanDto
        {
            BookId = _book.Id,
            MemberId = _member.Id,
            LoanDate = Today,
            DueDate = Today
        });

        // 服务端只拒绝 DueDate 早于 LoanDate；相等日期未被拒绝，应成功创建。
        // 本用例仅断言状态码，不校验响应正文或可用副本变化（这些由其他成功用例覆盖）。
        Assert.That(createResponse.StatusCode, Is.EqualTo(HttpStatusCode.Created));
    }

    /// <summary>
    /// 以早于借出日期的到期日期（借出今天+1、应还今天）提交创建借阅请求，验证返回 400 BadRequest，
    /// ProblemDetails 的 <c>Detail</c> 包含 <c>Due date</c>，且图书可用副本仍保持 10 未扣减。
    /// </summary>
    [Test]
    public async Task Create_ShouldReturnBadRequest_WhenLoanDateIsAfterDueDate()
    {
        var createResponse = await PostAsync(new CreateLoanDto
        {
            BookId = _book.Id,
            MemberId = _member.Id,
            LoanDate = Today.AddDays(1),
            DueDate = Today
        });

        Assert.That(createResponse.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        // 日期校验应在库存变更前失败；同时验证错误详情中的日期提示子串。
        await createResponse.AssertThatProblemDetailsContain("Due date");

        await AssertAvailableCopies(_book.Id, BookTotalCopies);
    }

    /// <summary>
    /// 引用不存在的图书 ID（99）提交创建借阅请求，验证服务端将无效关联视为验证错误，
    /// 返回 400 BadRequest，且 ProblemDetails 的 <c>Detail</c> 包含 <c>book with Id 99</c>。
    /// </summary>
    [Test]
    public async Task Create_ShouldReturnBadRequest_WhenBookDoesNotExist()
    {
        var createResponse = await PostAsync(new CreateLoanDto
        {
            BookId = NonExistentId,
            MemberId = _member.Id,
            LoanDate = Today,
            DueDate = Today.AddDays(14)
        });

        Assert.That(createResponse.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        // 与“借阅本身不存在”的 404 不同，这里借阅创建请求引用不存在的图书，端点映射为 400 校验错误。
        // 本用例只断言状态码和详情子串，未额外读取图书库存或借阅列表。
        await createResponse.AssertThatProblemDetailsContain(
            $"book with Id {NonExistentId}");
    }

    /// <summary>
    /// 使用有效图书和今天/14 天后日期，但引用不存在的会员 ID（99）提交创建借阅请求，
    /// 验证返回 400 BadRequest，ProblemDetails 的 <c>Detail</c> 包含 <c>member with Id 99</c>，
    /// 且图书可用副本保持 10 未扣减。
    /// </summary>
    [Test]
    public async Task Create_ShouldReturnBadRequest_WhenMemberDoesNotExist()
    {
        var createResponse = await PostAsync(new CreateLoanDto
        {
            BookId = _book.Id,
            MemberId = NonExistentId,
            LoanDate = Today,
            DueDate = Today.AddDays(14)
        });

        Assert.That(createResponse.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        // 会员引用缺失同样映射为 400 校验错误，而不是 404；失败发生在扣减可用副本之前。
        await createResponse.AssertThatProblemDetailsContain(
            $"member with Id {NonExistentId}");

        await AssertAvailableCopies(_book.Id, BookTotalCopies);
    }

    /// <summary>
    /// 创建仅含 1 个副本的《Emma》并先借出该唯一副本，再对该书提交第二笔借阅，
    /// 验证因无可用副本返回 409 Conflict，ProblemDetails 的 <c>Detail</c> 包含该书 ID，且可用副本仍为 0。
    /// </summary>
    [Test]
    public async Task Create_ShouldReturnConflict_WhenBookHasNoAvailableCopies()
    {
        // 使用与基础图书相同的分类另建一本总副本为 1 的书，并由同一会员先借走唯一副本。
        var book = await TestDataFactory.CreateBookAsync(
            _book.CategoryId, "Emma", totalCopies: 1);
        await TestDataFactory.CreateLoanAsync(book.Id, _member.Id);

        var createResponse = await PostAsync(new CreateLoanDto
        {
            BookId = book.Id,
            MemberId = _member.Id,
            LoanDate = Today,
            DueDate = Today.AddDays(14)
        });

        Assert.That(createResponse.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
        // 库存不足属于资源状态冲突（409），失败后可用副本既不能变为负数，也不能残留错误扣减。
        await createResponse.AssertThatProblemDetailsContain(book.Id.ToString());

        await AssertAvailableCopies(book.Id, 0);
    }

    /// <summary>
    /// 创建并停用一名会员后，为该停用会员提交有效图书的借阅请求，验证返回 409 Conflict，
    /// ProblemDetails 的 <c>Detail</c> 包含该会员 ID，且图书可用副本仍保持 10。
    /// </summary>
    [Test]
    public async Task Create_ShouldReturnConflict_WhenMemberIsInactive()
    {
        // CreateInactiveMemberAsync 先注册新会员（使用独立邮箱），再调用 DELETE 端点将其停用。
        var inactiveMember = await TestDataFactory.CreateInactiveMemberAsync(
            "John", "Brown", SampleEmail);

        var createResponse = await PostAsync(new CreateLoanDto
        {
            BookId = _book.Id,
            MemberId = inactiveMember.Id,
            LoanDate = Today,
            DueDate = Today.AddDays(14)
        });

        Assert.That(createResponse.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
        // 会员未注销但已停用，服务端以 409 冲突拒绝借阅，并且不得扣减图书可用副本。
        await createResponse.AssertThatProblemDetailsContain(inactiveMember.Id.ToString());

        await AssertAvailableCopies(_book.Id, BookTotalCopies);
    }

    /// <summary>
    /// 创建一笔未归还借阅后调用无请求体的归还端点，验证返回 200 OK，响应 DTO 保留原借阅信息、
    /// 将 <c>ReturnDate</c> 设为今天且 <c>Status</c> 变为 <c>Returned</c>，同时图书可用副本恢复为 10。
    /// </summary>
    [Test]
    public async Task Return_ShouldReturnReturnedLoan_AndIncreaseAvailableCopies()
    {
        // 默认借阅为今天借出、14 天后到期；此时 Active 且可用副本已从 10 减为 9。
        var loan = await TestDataFactory.CreateLoanAsync(_book.Id, _member.Id);

        // 归还动作端点不接收 DTO，只通过路径中的借阅 ID 执行状态转换。
        var returnResponse = await ReturnAsync(loan.Id);

        Assert.That(returnResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var returnedLoan = await returnResponse.ReadPayloadAsync<ReadLoanDto>();

        // 其余字段应与创建时一致，仅归还日期由服务端设为当天（本地日期）且状态派生为 Returned。
        Assert.That(returnedLoan, Is.EqualTo(loan with
        {
            ReturnDate = Today,
            Status = LoanStatus.Returned
        }));

        // 归还使可用副本从 9 加回 10，证明库存已随归还持久化更新。
        await AssertAvailableCopies(_book.Id, BookTotalCopies);
    }

    /// <summary>
    /// 对不存在的借阅 ID（99）调用归还端点，验证返回 404 NotFound，且 ProblemDetails 的
    /// <c>Detail</c> 包含该 ID。
    /// </summary>
    [Test]
    public async Task Return_ShouldReturnNotFound_WhenNoLoanWithTheGivenIdExists()
    {
        var returnResponse = await ReturnAsync(NonExistentId);

        Assert.That(returnResponse.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        // 归还路径上的资源缺失应返回 404，并由详情说明不存在的借阅 ID。
        await returnResponse.AssertThatProblemDetailsContain(NonExistentId.ToString());
    }

    /// <summary>
    /// 先完成一笔借阅的创建与归还，再对同一借阅第二次调用归还端点，验证返回 409 Conflict，
    /// ProblemDetails 的 <c>Detail</c> 包含该借阅 ID，且图书可用副本仍为 10（不会重复回补）。
    /// </summary>
    [Test]
    public async Task Return_ShouldReturnConflict_WhenLoanIsAlreadyReturned()
    {
        // 工厂方法已借出并归还一次；图书可用副本经历减 1 再加 1，当前恢复为初始的 10。
        var loan = await TestDataFactory.CreateReturnedLoanAsync(_book.Id, _member.Id);

        var returnResponse = await ReturnAsync(loan.Id);

        Assert.That(returnResponse.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
        // 重复归还属于业务状态冲突（409）；断言库存仍为 10 可防止第二次回补导致可用副本超过馆藏总数。
        await returnResponse.AssertThatProblemDetailsContain(loan.Id.ToString());

        await AssertAvailableCopies(_book.Id, BookTotalCopies);
    }

    /// <summary>
    /// 使用默认认证客户端向 <c>/api/loans/{id}/return</c> 发送无请求体 PATCH，模拟馆员办理归还。
    /// </summary>
    /// <param name="id">要归还的借阅主键；不存在的 ID 也应原样发送以测试 404 分支。</param>
    /// <returns>归还端点的原始 HTTP 响应，不自动断言状态码或解析正文。</returns>
    /// <remarks>
    /// 成功时会使服务端写入归还日期、将状态派生为 Returned 并增加对应图书的可用副本；
    /// 失败时不应改变借阅或库存。调用的是无 body 动作端点，因此复用基类的 <c>PatchWithoutBodyAsync</c>。
    /// </remarks>
    private async Task<HttpResponseMessage> ReturnAsync(int id)
    {
        return await PatchWithoutBodyAsync($"{BaseUrl}/{id}/return");
    }

    /// <summary>
    /// 通过公开的图书详情接口读取指定图书，并断言响应为 200 OK、正文非空且可用副本数等于期望值。
    /// </summary>
    /// <param name="bookId">要核验库存的图书主键。</param>
    /// <param name="expectedAvailableCopies">期望的可用副本数，考虑借出扣减或归还回补后的值。</param>
    /// <returns>表示异步断言完成的 <see cref="Task"/>；状态码、空响应或副本数不符均导致断言失败。</returns>
    /// <remarks>
    /// 该辅助方法只发送 GET 请求，无数据库写入副作用；它通过 API 边界验证创建/归还操作对库存的间接影响，
    /// 而不是绕过控制器直接查询 DbContext。若图书不存在则先因状态码不是 200 而失败。
    /// </remarks>
    private async Task AssertAvailableCopies(int bookId, int expectedAvailableCopies)
    {
        var getBookResponse = await Client.GetAsync($"/api/books/{bookId}");
        Assert.That(getBookResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var book = await getBookResponse.ReadPayloadAsync<ReadBookDto>();
        Assert.That(book, Is.Not.Null);
        Assert.That(book.AvailableCopies, Is.EqualTo(expectedAvailableCopies));
    }
}
