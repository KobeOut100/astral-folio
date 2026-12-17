using LibraryManagement.Api.DTOs.Authors;
using LibraryManagement.Api.DTOs.Books;
using LibraryManagement.Api.DTOs.Categories;
using LibraryManagement.Api.DTOs.Loans;
using LibraryManagement.Api.DTOs.Members;
using LibraryManagement.Api.DTOs.Users;
using System.Net.Http.Json;

namespace LibraryManagement.IntegrationTests.Utils;

/// <summary>
/// 集成测试数据工厂：通过真实的 HTTP 端点创建作者、图书、分类、会员与借阅数据，
/// 让测试同时覆盖请求验证、授权、持久化与资源关联，而不是直接操作 DbContext。
/// 每个创建方法都要求对应接口成功，失败时以状态码和响应正文断言失败。
/// </summary>
/// <remarks>
/// 工厂持有传入的 <see cref="HttpClient"/> 并按相对 URL 调用 API；作者、图书、分类、借阅写入以及
/// 停用会员等管理操作要求 Librarian 身份，只有会员注册由匿名端点创建 Identity 用户与 Member 记录。
/// 因此通常由 <see cref="IntegrationTestsBase"/> 传入已登录馆员的默认客户端。工厂自身不清理数据，
/// 测试间的隔离依赖基类在每个测试前重建 InMemory 数据库。默认参数（如默认邮箱）会在同一测试内重复调用时冲突，
/// 需要多个同类资源时应显式传入不同值。
/// </remarks>
internal class TestDataFactory
{
    // 未指定分类时复用或创建的默认分类名称；匹配分类列表时区分大小写。
    private const string DefaultCategoryName = "Fiction";

    // 调用创建/查询接口时使用的 HTTP 客户端，通常带有基类配置的馆员 Bearer token。
    private readonly HttpClient _client;

    /// <summary>
    /// 使用指定 HTTP 客户端初始化数据工厂。
    /// </summary>
    /// <param name="client">用于发送 API 请求的客户端，其 BaseAddress 与认证头决定请求目标和角色权限。</param>
    /// <remarks>仅保存客户端引用，不复制、不修改其默认请求头，也不负责释放该客户端。</remarks>
    public TestDataFactory(HttpClient client)
    {
        _client = client;
    }

    /// <summary>
    /// 向 <c>POST /api/authors</c> 提交作者信息，要求成功并返回创建后的作者详情。
    /// </summary>
    /// <param name="firstName">作者名，默认 <c>John</c>。</param>
    /// <param name="lastName">作者姓，默认 <c>Doe</c>。</param>
    /// <param name="yearOfBirth">出生年份，默认 <c>1980</c>。</param>
    /// <returns>服务端生成 <c>Id</c> 后的 <see cref="ReadAuthorDetailDto"/>。</returns>
    /// <remarks>校验请求并写入作者记录；失败（如非馆员或校验错误）由断言抛出状态码和正文。</remarks>
    public async Task<ReadAuthorDetailDto> CreateAuthorAsync(
        string firstName = "John",
        string lastName = "Doe",
        int yearOfBirth = 1980)
    {
        var createAuthorDto = new CreateAuthorDto
        {
            FirstName = firstName,
            LastName = lastName,
            YearOfBirth = yearOfBirth
        };

        var createAuthorResponse = await _client.PostAsJsonAsync(
            "/api/authors", createAuthorDto);
        await createAuthorResponse.EnsureSuccessStatusCodeWitDetailsAsync();

        var createdAuthor = 
            await createAuthorResponse.ReadPayloadAsync<ReadAuthorDetailDto>();

        return createdAuthor!;
    }

    /// <summary>
    /// 使用显式作者 ID 集合与分类 ID 向 <c>POST /api/books</c> 提交图书，要求成功并返回读取 DTO。
    /// </summary>
    /// <param name="authorIds">关联作者的主键数组，对应作者必须已存在。</param>
    /// <param name="categoryId">关联分类的主键，对应分类必须已存在。</param>
    /// <param name="title">图书标题，默认 <c>Some Title</c>。</param>
    /// <param name="totalCopies">馆藏总副本数，默认 <c>3</c>；成功创建后可用副本由服务端据此初始化。</param>
    /// <returns>包含生成 ID、可用副本与关联数据的 <see cref="ReadBookDto"/>。</returns>
    /// <remarks>产生图书写入及图书-作者关联副作用；本重载不会自动创建作者或分类，校验或引用失败会断言失败。</remarks>
    public async Task<ReadBookDto> CreateBookAsync(
        int[] authorIds,
        int categoryId,
        string title = "Some Title",
        int totalCopies = 3)
    {
        var createBookDto = new CreateBookDto
        {
            Title = title,
            TotalCopies = totalCopies,
            AuthorIds = authorIds,
            CategoryId = categoryId
        };

        var createBookResponse = await _client.PostAsJsonAsync(
            "/api/books", createBookDto);

        await createBookResponse.EnsureSuccessStatusCodeWitDetailsAsync();

        var createdBook =
            await createBookResponse.ReadPayloadAsync<ReadBookDto>();

        return createdBook!;
    }

    /// <summary>
    /// 先使用默认资料创建一个作者，再以该单个作者和指定分类创建图书。
    /// </summary>
    /// <param name="categoryId">已存在的图书分类主键。</param>
    /// <param name="title">图书标题，默认 <c>Some Title</c>。</param>
    /// <param name="totalCopies">馆藏总副本数，默认 <c>3</c>。</param>
    /// <returns>新创建的 <see cref="ReadBookDto"/>，其作者列表包含刚创建的默认作者。</returns>
    /// <remarks>同时写入一条默认作者记录（<c>John Doe</c>，1980 年出生）和一条图书记录及其关联。</remarks>
    public async Task<ReadBookDto> CreateBookAsync(
        int categoryId,
        string title = "Some Title",
        int totalCopies = 3)
    {
        var author = await CreateAuthorAsync();

        return await CreateBookAsync(
           [author.Id],
           categoryId,
           title,
           totalCopies);
    }

    /// <summary>
    /// 获取或创建默认分类 <c>Fiction</c>，再用显式作者 ID 集合在该分类下创建图书。
    /// </summary>
    /// <param name="authorIds">关联作者的主键数组，对应作者必须已存在。</param>
    /// <param name="title">图书标题，默认 <c>Some Title</c>。</param>
    /// <param name="totalCopies">馆藏总副本数，默认 <c>3</c>。</param>
    /// <returns>新创建的 <see cref="ReadBookDto"/>，其分类为默认的 <c>Fiction</c>。</returns>
    /// <remarks>若分类列表尚无精确名称为 <c>Fiction</c> 的分类，则额外创建一条分类记录，否则复用已有分类。</remarks>
    public async Task<ReadBookDto> CreateBookAsync(
        int[] authorIds,
        string title = "Some Title",
        int totalCopies = 3)
    {
        var category = await GetOrCreateDefaultCategoryAsync();

        return await CreateBookAsync(
            authorIds,
            category.Id,
            title,
            totalCopies);
    }

    /// <summary>
    /// 使用最简前置数据创建一本图书：确保默认分类存在，并用默认作者资料创建新作者后创建图书。
    /// </summary>
    /// <param name="title">图书标题，默认 <c>Some Title</c>。</param>
    /// <param name="totalCopies">馆藏总副本数，默认 <c>3</c>。</param>
    /// <returns>新创建的 <see cref="ReadBookDto"/>，关联一个默认作者和默认分类。</returns>
    /// <remarks>
    /// 本重载不带 ID 参数，是无参 <c>CreateBookAsync()</c> 的解析目标；每次调用都会新建作者和图书，
    /// 仅在缺少 <c>Fiction</c> 分类时创建分类。所有写入均通过公开 API 完成。
    /// </remarks>
    public async Task<ReadBookDto> CreateBookAsync(
        string title = "Some Title",
        int totalCopies = 3)
    {
        var category = await GetOrCreateDefaultCategoryAsync();

        return await CreateBookAsync(
            category.Id,
            title,
            totalCopies);
    }

    /// <summary>
    /// 向 <c>POST /api/categories</c> 提交分类名称，要求成功并返回创建后的分类。
    /// </summary>
    /// <param name="name">分类名称，默认 <c>Fiction</c>。</param>
    /// <returns>包含服务端生成 ID 的 <see cref="ReadCategoryDto"/>。</returns>
    /// <remarks>总是尝试新建分类，不检查重名；校验失败或权限不足会由断言失败暴露，成功时持久化一条分类记录。</remarks>
    public async Task<ReadCategoryDto> CreateCategoryAsync(
        string name = DefaultCategoryName)
    {
        var createCategoryDto = new CreateCategoryDto { Name = name };

        var createCategoryResponse = await _client.PostAsJsonAsync(
            "/api/categories", createCategoryDto);

        await createCategoryResponse.EnsureSuccessStatusCodeWitDetailsAsync();

        var createdCategory =
            await createCategoryResponse.ReadPayloadAsync<ReadCategoryDto>();

        return createdCategory!;
    }

    /// <summary>
    /// 查询全部分类并返回名称为 <c>Fiction</c> 的分类；若不存在则创建一个默认分类。
    /// </summary>
    /// <returns>已有或新建的默认分类 <see cref="ReadCategoryDto"/>。</returns>
    /// <remarks>
    /// 直接 GET <c>/api/categories</c> 并反序列化为列表，不缓存查询结果；按 <c>Name == "Fiction"</c>
    /// 精确匹配首个元素，因此如需新建会通过 <see cref="CreateCategoryAsync"/> 产生写入副作用。
    /// GET 自身失败时 <c>GetFromJsonAsync</c> 抛出异常，而非调用本类的断言辅助方法。
    /// </remarks>
    private async Task<ReadCategoryDto> GetOrCreateDefaultCategoryAsync()
    {
        var categories = await _client.GetFromJsonAsync<List<ReadCategoryDto>>(
            "/api/categories");

        return categories!.FirstOrDefault(category => category.Name == DefaultCategoryName)
            ?? await CreateCategoryAsync(DefaultCategoryName);
    }

    /// <summary>
    /// 向注册接口 <c>POST /api/authentication/register</c> 提交新会员资料，要求成功并返回会员读取 DTO。
    /// </summary>
    /// <param name="firstName">会员名，默认 <c>Jane</c>。</param>
    /// <param name="lastName">会员姓，默认 <c>Smith</c>。</param>
    /// <param name="email">登录邮箱，默认 <c>abc@gmail.com</c>；同一数据库内不可重复。</param>
    /// <param name="password">登录密码，默认 <c>Pa$$word123</c>，需满足 Identity 密码规则。</param>
    /// <returns>注册接口返回的 <see cref="ReadMemberDto"/>，包含服务端生成的会员 ID、姓名，新注册会员为活跃状态。</returns>
    /// <remarks>
    /// 注册端点会创建 Identity 用户并赋予 Member 角色，同时建立一对一关联的 Member 记录。
    /// 邮箱重复或密码不合规时断言失败；成功后可继续使用邮箱和密码登录，产生持久数据副作用。
    /// </remarks>
    public async Task<ReadMemberDto> CreateMemberAsync(
        string firstName = "Jane",
        string lastName = "Smith",
        string email = "abc@gmail.com",
        string password = "Pa$$word123")
    {
        var registerDto = new RegisterMemberUserDto
        {
            FirstName = firstName,
            LastName = lastName,
            Email = email,
            Password = password
        };

        var registerMemberResponse = await _client.PostAsJsonAsync(
            "/api/authentication/register", registerDto);

        await registerMemberResponse.EnsureSuccessStatusCodeWitDetailsAsync();

        var createdMember =
            await registerMemberResponse.ReadPayloadAsync<ReadMemberDto>();

        return createdMember!;
    }

    /// <summary>
    /// 创建会员后调用删除接口将其停用，返回带有 <c>IsActive = false</c> 的会员副本。
    /// </summary>
    /// <param name="firstName">会员名，默认 <c>Jane</c>。</param>
    /// <param name="lastName">会员姓，默认 <c>Smith</c>。</param>
    /// <param name="email">会员邮箱，默认 <c>abc@gmail.com</c>。</param>
    /// <returns>原始创建 DTO 经 <c>with</c> 复制并改为 <c>IsActive = false</c> 的新对象，不重新查询服务端。</returns>
    /// <remarks>
    /// 使用默认密码调用 <see cref="CreateMemberAsync"/>，再 DELETE <c>/api/members/{id}</c>；两次请求均要求成功。
    /// DELETE 端点将会员软停用（将 <c>IsActive</c> 置为 <c>false</c>）并返回 204 No Content，而不是物理删除记录；
    /// 返回的停用状态是本地通过 <c>with</c> 构造的副本，并非从 DELETE 响应正文反序列化。
    /// </remarks>
    public async Task<ReadMemberDto> CreateInactiveMemberAsync(
        string firstName = "Jane",
        string lastName = "Smith",
        string email = "abc@gmail.com")
    {
        var member = await CreateMemberAsync(firstName, lastName, email);

        var deleteMemberResponse = await _client.DeleteAsync(
            $"/api/members/{member.Id}");

        await deleteMemberResponse.EnsureSuccessStatusCodeWitDetailsAsync();

        return member with { IsActive = false };
    }

    /// <summary>
    /// 向 <c>POST /api/loans</c> 提交借阅，要求成功并返回创建的借阅记录。
    /// </summary>
    /// <param name="bookId">被借图书主键，必须存在且有可用副本。</param>
    /// <param name="memberId">借阅会员主键，必须存在且处于活跃状态。</param>
    /// <param name="loanDate">借出日期；为空时取 <see cref="DateTime.Today"/> 对应的本地日期。</param>
    /// <param name="dueDate">应还日期；为空时取生效的借出日期加 14 天。</param>
    /// <returns>服务端返回的 <see cref="ReadLoanDto"/>，包含借阅 ID、图书/会员快照及派生的状态。</returns>
    /// <remarks>
    /// 成功时新增借阅记录并减少图书的可用副本数，初始未归还；日期校验、库存不足或会员停用等错误会使
    /// 断言失败。默认到期日基于最终生效的借出日期计算，而不是固定基于今天。
    /// </remarks>
    public async Task<ReadLoanDto> CreateLoanAsync(
        int bookId,
        int memberId,
        DateOnly? loanDate = null,
        DateOnly? dueDate = null)
    {
        var effectiveLoanDate = loanDate ?? DateOnly.FromDateTime(DateTime.Today);

        var createLoanDto = new CreateLoanDto
        {
            BookId = bookId,
            MemberId = memberId,
            LoanDate = effectiveLoanDate,
            DueDate = dueDate ?? effectiveLoanDate.AddDays(14)
        };

        var createLoanResponse = await _client.PostAsJsonAsync(
            "/api/loans", createLoanDto);

        await createLoanResponse.EnsureSuccessStatusCodeWitDetailsAsync();

        var createdLoan =
            await createLoanResponse.ReadPayloadAsync<ReadLoanDto>();

        return createdLoan!;
    }

    /// <summary>
    /// 为指定图书新建一个默认会员，并立即为该会员借出该书。
    /// </summary>
    /// <param name="bookId">已存在且至少有一本可用副本的图书主键。</param>
    /// <returns>新创建的 <see cref="ReadLoanDto"/>，关联新默认会员与该图书。</returns>
    /// <remarks>依次产生会员注册和借阅两条写入，并减少图书可用副本；默认邮箱导致同一测试不能重复无参创建会员。</remarks>
    public async Task<ReadLoanDto> CreateLoanForBookAsync(int bookId)
    {
        var member = await CreateMemberAsync();

        return await CreateLoanAsync(bookId, member.Id);
    }

    /// <summary>
    /// 为指定会员自动创建一本默认图书（含作者与必要分类），并借出给该会员。
    /// </summary>
    /// <param name="memberId">已存在且活跃的会员主键。</param>
    /// <returns>新创建的 <see cref="ReadLoanDto"/>，关联新图书与指定会员。</returns>
    /// <remarks>
    /// 可能创建默认分类 <c>Fiction</c>、默认作者 <c>John Doe</c>、图书及借阅记录；
    /// 图书可用副本从 <c>totalCopies</c> 默认值 3 减一。日期采用今天与今天加 14 天。
    /// </remarks>
    public async Task<ReadLoanDto> CreateLoanForMemberAsync(int memberId)
    {
        var book = await CreateBookAsync();

        return await CreateLoanAsync(book.Id, memberId);
    }

    /// <summary>
    /// 为指定图书和会员创建一笔借阅，随即调用归还接口并返回归还后的借阅 DTO。
    /// </summary>
    /// <param name="bookId">有可用副本的图书主键。</param>
    /// <param name="memberId">活跃会员主键。</param>
    /// <returns>归还后的 <see cref="ReadLoanDto"/>，其 <c>ReturnDate</c> 应为今天且状态为 <c>Returned</c>。</returns>
    /// <remarks>
    /// 先 POST 创建借阅（可用副本减一），再向 <c>/api/loans/{loan.Id}/return</c> 发送无请求体 PATCH；
    /// 两次操作都必须成功。归还使可用副本加一并持久化归还日期，因此相对于初始库存，副本数净变化为零。
    /// </remarks>
    public async Task<ReadLoanDto> CreateReturnedLoanAsync(
        int bookId,
        int memberId)
    {
        var loan = await CreateLoanAsync(bookId, memberId);

        var returnLoanResponse = await _client.PatchAsync(
            $"/api/loans/{loan.Id}/return", null);

        await returnLoanResponse.EnsureSuccessStatusCodeWitDetailsAsync();

        var returnedLoan =
            await returnLoanResponse.ReadPayloadAsync<ReadLoanDto>();

        return returnedLoan!;
    }

    /// <summary>
    /// 为指定图书创建默认会员，并生成一笔已由该会员归还的借阅。
    /// </summary>
    /// <param name="bookId">有可用副本的图书主键。</param>
    /// <returns>归还后的 <see cref="ReadLoanDto"/>。</returns>
    /// <remarks>包含会员创建、借阅创建与归还三次状态写入，最终图书可用副本恢复到借阅前数量。</remarks>
    public async Task<ReadLoanDto> CreateReturnedLoanForBookAsync(int bookId)
    {
        var member = await CreateMemberAsync();

        return await CreateReturnedLoanAsync(bookId, member.Id);
    }

    /// <summary>
    /// 自动创建一本默认图书，并为指定会员生成一笔已归还的借阅。
    /// </summary>
    /// <param name="memberId">已存在且活跃的会员主键。</param>
    /// <returns>归还后的 <see cref="ReadLoanDto"/>，关联新图书与指定会员。</returns>
    /// <remarks>可能创建默认分类、默认作者和图书，再完成借出与归还；可用于构造会员历史借阅数据。</remarks>
    public async Task<ReadLoanDto> CreateReturnedLoanForMemberAsync(int memberId)
    {
        var book = await CreateBookAsync();

        return await CreateReturnedLoanAsync(book.Id, memberId);
    }
}
