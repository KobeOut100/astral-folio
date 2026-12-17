using LibraryManagement.Api.DTOs.Books;
using LibraryManagement.Api.DTOs.Categories;
using LibraryManagement.Api.DTOs.Members;
using LibraryManagement.IntegrationTests.Utils;
using System.Net;

namespace LibraryManagement.IntegrationTests;

/// <summary>
/// 覆盖图书接口 /api/books 的集成测试：按 Id 查询分类与作者信息、匿名列表的默认排序、
/// 分页和响应头、按标题子串/分类/作者（含多作者图书）过滤及组合过滤、按标题和可用副本数
/// 升降序排序；馆员创建时校验关联实体与重复作者、PUT 更新分类/作者及根据在借数量调整或
/// 拒绝总副本数，以及删除时对在借和历史借阅记录的冲突保护。测试基类为每个测试重置
/// InMemory 数据库并注入馆员 Bearer JWT；本类 SetUp 还会创建默认分类 Fiction 和默认会员。
/// </summary>
[TestFixture]
internal class BooksTests : IntegrationTestsBase
{
    protected override string DatabaseName => nameof(BooksTests);
    protected override string BaseUrl => "/api/books";
    private const string TitleDune = "Dune";
    private const string TitleEmma = "Emma";
    private const string TitleHamlet = "Hamlet";
    private const string SampleEmail = "email1@gmail.com";
    private const int NonExistentId = 99;

    private ReadCategoryDto _category = null!;
    private ReadMemberDto _member = null!;

    /// <summary>
    /// 在每个测试前运行：基类已重置数据库并完成馆员登录，这里再创建默认分类 Fiction
    /// 和默认会员，供需要分类、会员或借阅场景的测试复用。
    /// </summary>
    [SetUp]
    public async Task CreateDefaultResources()
    {
        // 基类 SetUp 已完成数据库重建与馆员认证；这里准备当前测试独立的默认分类和会员。
        _category = await TestDataFactory.CreateCategoryAsync();
        _member = await TestDataFactory.CreateMemberAsync(email: SampleEmail);
    }

    /// <summary>
    /// 创建作者 Frank Herbert，并在默认分类下创建拥有 4 个副本的《Dune》；
    /// GET /api/books/{id} 应返回 200 OK，响应中的 Id、标题、总副本数和初始可用副本数
    /// 均为预期值，且分类 Id/名称与创建时一致、Authors 恰含该书的作者信息。
    /// </summary>
    [Test]
    public async Task GetById_ShouldReturnBook_WithCategoryAndAuthors()
    {
        var author = await TestDataFactory.CreateAuthorAsync("Frank", "Herbert");
        var createdBook = await TestDataFactory.CreateBookAsync(
            [author.Id], _category.Id, TitleDune, totalCopies: 4);

        // 新书尚未借出，详情端点应同时返回分类导航信息和作者集合。
        var getResponse = await GetByIdAsync(createdBook.Id);

        Assert.That(getResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));

        var fetchedBook = await getResponse.ReadPayloadAsync<ReadBookDto>();

        Assert.That(fetchedBook, Is.Not.Null);
        Assert.That(fetchedBook.Id, Is.EqualTo(createdBook.Id));
        Assert.That(fetchedBook.Title, Is.EqualTo(TitleDune));
        Assert.That(fetchedBook.TotalCopies, Is.EqualTo(4));
        // 没有借阅记录时，可用副本数等于创建时设置的总副本数。
        Assert.That(fetchedBook.AvailableCopies, Is.EqualTo(4));
        Assert.That(fetchedBook.CategoryId, Is.EqualTo(_category.Id));
        Assert.That(fetchedBook.CategoryName, Is.EqualTo(_category.Name));
        Assert.That(
            fetchedBook.Authors.Select(author => (author.Id, author.FirstName, author.LastName)),
            Is.EqualTo([(author.Id, "Frank", "Herbert")]));
    }

    /// <summary>
    /// 在没有 Id 为 99 的图书时请求 GET /api/books/99；
    /// 期望 404 Not Found，且 ProblemDetails.Detail 包含缺失的图书 Id。
    /// </summary>
    [Test]
    public async Task GetById_ShouldReturnNotFound_WhenTheBookDoesNotExist()
    {
        // 每个测试的数据库均被重置，常量 99 应不存在；详情端点在未找到时返回问题详情。
        var getResponse = await GetByIdAsync(NonExistentId);

        Assert.That(getResponse.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        await getResponse.AssertThatProblemDetailsContain(NonExistentId.ToString());
    }

    /// <summary>
    /// 在同一默认分类下依次创建《Hamlet》《Dune》《Emma》三本书，再匿名 GET /api/books；
    /// 期望 200 OK，未指定排序时按 Id 升序返回（标题顺序即创建顺序），
    /// 并带有 X-Total-Count=3、X-Total-Pages=1 分页头。
    /// </summary>
    [Test]
    public async Task GetAll_ShouldReturnAllBooks_OrderedById_ByDefault()
    {
        // 刻意按非字母顺序创建，以便区分默认 Id 排序和标题排序。
        await TestDataFactory.CreateBookAsync(_category.Id, TitleHamlet);
        await TestDataFactory.CreateBookAsync(_category.Id, TitleDune);
        await TestDataFactory.CreateBookAsync(_category.Id, TitleEmma);

        var response = await GetAllAsync();

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var books = await response.ReadPayloadAsync<List<ReadBookDto>>();

        Assert.That(books, Is.Not.Null);
        // 无排序参数时书籍按 Id 升序，因此标题保持创建时的 Hamlet、Dune、Emma。
        Assert.That(
            books.Select(book => book.Title),
            Is.EqualTo([TitleHamlet, TitleDune, TitleEmma]));

        // 默认第 1 页、每页 10 条，3 条记录仅占 1 页。
        response.AssertThatPaginationHeadersAre(totalCount: 3, totalPages: 1);
    }

    /// <summary>
    /// 在仅含默认分类和会员、没有任何图书的数据库上请求 GET /api/books；
    /// 期望 200 OK、返回空列表，并带有 X-Total-Count=0、X-Total-Pages=0 分页头。
    /// </summary>
    [Test]
    public async Task GetAll_ShouldReturnEmptyCollection_WhenNoBooksExist()
    {
        // 本类 SetUp 只准备分类和会员，不会创建图书，因此初始图书记录为空。
        var response = await GetAllAsync();

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var books = await response.ReadPayloadAsync<List<ReadBookDto>>();

        Assert.That(books, Is.Not.Null);
        Assert.That(books, Is.Empty);

        // 无匹配记录时响应头仍存在，总数与总页数均为 0。
        response.AssertThatPaginationHeadersAre(totalCount: 0, totalPages: 0);
    }

    /// <summary>
    /// 在同一分类下创建《Book1》至《Book5》五本书，再以 pageNumber=2、pageSize=3
    /// 请求 GET /api/books；期望 200 OK，按 Id 排序跳过前 3 条后返回 Book4、Book5，
    /// 分页头为 X-Total-Count=5、X-Total-Pages=2。
    /// </summary>
    [Test]
    public async Task GetAll_ShouldRespectPagination_AndSetResponseHeaders()
    {
        // 标题与自增 Id 顺序一致，便于直接根据标题判断分页切片。
        for (int i = 1; i <= 5; ++i)
        {
            await TestDataFactory.CreateBookAsync(_category.Id, $"Book{i}");
        }

        // 请求第 2 页、每页 3 条，期望只包含剩余 2 条记录。
        var response = await GetWithQuery(BaseUrl, new()
        {
            ["pageNumber"] = "2",
            ["pageSize"] = "3"
        });

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var books = await response.ReadPayloadAsync<List<ReadBookDto>>();

        Assert.That(books, Is.Not.Null);
        Assert.That(
            books.Select(book => book.Title),
            Is.EqualTo(["Book4", "Book5"]));

        // 分页头统计全集数量，总页数为 5 条按每页 3 条向上取整的 2 页。
        response.AssertThatPaginationHeadersAre(totalCount: 5, totalPages: 2);
    }

    /// <summary>
    /// 创建标题分别为《The Hobbit》《Dune》《Hobbit Stories》的三本书，
    /// 再以 title=Hobbit 请求 GET /api/books；期望 200 OK，只返回标题包含子串 Hobbit
    /// 的两本书（按 Id 顺序为 The Hobbit、Hobbit Stories），
    /// 并带有 X-Total-Count=2、X-Total-Pages=1 分页头。
    /// </summary>
    [Test]
    public async Task GetAll_ShouldFilterByTitle_UsingContains()
    {
        await TestDataFactory.CreateBookAsync(_category.Id, "The Hobbit");
        await TestDataFactory.CreateBookAsync(_category.Id, TitleDune);
        await TestDataFactory.CreateBookAsync(_category.Id, "Hobbit Stories");

        // 标题过滤采用 Contains 子串匹配而非整词或前缀匹配，Dune 不应命中。
        var response = await GetWithQuery(BaseUrl, new() { ["title"] = "Hobbit" });

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var books = await response.ReadPayloadAsync<List<ReadBookDto>>();

        Assert.That(books, Is.Not.Null);
        Assert.That(
            books.Select(book => book.Title),
            Is.EqualTo(["The Hobbit", "Hobbit Stories"]));

        // 分页头按过滤后的结果集计算，而非数据库中的全部 3 本书。
        response.AssertThatPaginationHeadersAre(totalCount: 2, totalPages: 1);
    }

    /// <summary>
    /// 创建 History 分类，并在默认分类 Fiction 下放《Dune》、在 History 下放《Hamlet》，
    /// 再以 categoryId=History 分类的 Id 过滤 GET /api/books；
    /// 期望 200 OK，响应只包含 History 分类的《Hamlet》。
    /// </summary>
    [Test]
    public async Task GetAll_ShouldFilterByCategoryId()
    {
        var otherCategory = await TestDataFactory.CreateCategoryAsync("History");
        // 将两本书放入不同分类，验证过滤按 CategoryId 精确排除其他分类。
        await TestDataFactory.CreateBookAsync(_category.Id, TitleDune);
        await TestDataFactory.CreateBookAsync(otherCategory.Id, TitleHamlet);

        var response = await GetWithQuery(BaseUrl,
            new() { ["categoryId"] = otherCategory.Id.ToString() });

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var books = await response.ReadPayloadAsync<List<ReadBookDto>>();

        Assert.That(books, Is.Not.Null);
        Assert.That(books.Select(book => book.Title), Is.EqualTo([TitleHamlet]));
    }

    /// <summary>
    /// 创建两位作者并准备《Mort》（仅第一作者）、《Good Omens》（两位作者合著）和
    /// 《Coraline》（仅第二作者）；以第二作者的 Id 作为 authorId 请求 GET /api/books，
    /// 期望 200 OK，按 Id 顺序返回合著的《Good Omens》和独著的《Coraline》，
    /// 验证多对多作者关联过滤且不遗漏多作者图书。
    /// </summary>
    [Test]
    public async Task GetAll_ShouldFilterByAuthorId_IncludingBooksWithMultipleAuthors()
    {
        var author1 = await TestDataFactory.CreateAuthorAsync("Terry", "Pratchett");
        var author2 = await TestDataFactory.CreateAuthorAsync("Neil", "Gaiman");
        // Good Omens 同时关联两位作者，用于验证按任一作者筛选都能命中。
        await TestDataFactory.CreateBookAsync([author1.Id], _category.Id, "Mort");
        await TestDataFactory.CreateBookAsync([author1.Id, author2.Id], _category.Id, "Good Omens");
        await TestDataFactory.CreateBookAsync([author2.Id], _category.Id, "Coraline");

        var response = await GetWithQuery(BaseUrl,
            new() { ["authorId"] = author2.Id.ToString() });

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var books = await response.ReadPayloadAsync<List<ReadBookDto>>();

        Assert.That(books, Is.Not.Null);
        // 结果按 Id 升序稳定排列，第二作者的两本书都应命中且 Mort 被排除。
        Assert.That(
            books.Select(book => book.Title),
            Is.EqualTo(["Good Omens", "Coraline"]));
    }

    /// <summary>
    /// 准备《Rome Novel》（默认分类 Fiction）、《Rome Chronicle》和《Greece Chronicle》
    /// （均为 History 分类），再同时以 title=Rome 和 categoryId=History 过滤；
    /// 期望 200 OK，只返回同时满足两个条件的《Rome Chronicle》，验证过滤条件为 AND 组合。
    /// </summary>
    [Test]
    public async Task GetAll_ShouldCombineFilters()
    {
        var otherCategory = await TestDataFactory.CreateCategoryAsync("History");
        // 三本书分别用于覆盖分类不匹配、全部匹配和标题不匹配的情况。
        await TestDataFactory.CreateBookAsync(_category.Id, "Rome Novel");
        await TestDataFactory.CreateBookAsync(otherCategory.Id, "Rome Chronicle");
        await TestDataFactory.CreateBookAsync(otherCategory.Id, "Greece Chronicle");

        var response = await GetWithQuery(BaseUrl, new()
        {
            ["title"] = "Rome",
            ["categoryId"] = otherCategory.Id.ToString()
        });

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var books = await response.ReadPayloadAsync<List<ReadBookDto>>();

        Assert.That(books, Is.Not.Null);
        Assert.That(books.Select(book => book.Title), Is.EqualTo(["Rome Chronicle"]));
    }

    /// <summary>
    /// 依次创建《Emma》《Hamlet》《Dune》后按 Title 排序：
    /// sortDirection=Asc 时返回 200 OK，标题顺序为 Dune、Emma、Hamlet；
    /// sortDirection=Desc 时返回 200 OK，标题顺序为 Hamlet、Emma、Dune。
    /// </summary>
    [TestCase("Asc", new[] { TitleDune, TitleEmma, TitleHamlet })]
    [TestCase("Desc", new[] { TitleHamlet, TitleEmma, TitleDune })]
    public async Task GetAll_ShouldSortByTitle(string sortDirection, string[] expectedTitles)
    {
        // 插入顺序刻意不按标题排序，确保结果确实来自 sortBy 与 sortDirection。
        await TestDataFactory.CreateBookAsync(_category.Id, TitleEmma);
        await TestDataFactory.CreateBookAsync(_category.Id, TitleHamlet);
        await TestDataFactory.CreateBookAsync(_category.Id, TitleDune);

        var response = await GetWithQuery(BaseUrl, new()
        {
            ["sortBy"] = "Title",
            ["sortDirection"] = sortDirection
        });

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var books = await response.ReadPayloadAsync<List<ReadBookDto>>();

        Assert.That(books, Is.Not.Null);
        Assert.That(books.Select(book => book.Title), Is.EqualTo(expectedTitles));
    }

    /// <summary>
    /// 创建总副本数分别为 2、5、1 且尚无借阅的《Emma》《Hamlet》《Dune》，
    /// 再按 AvailableCopies 排序：Asc 时返回 200 OK，可用副本数序列为 1、2、5；
    /// Desc 时返回 200 OK，可用副本数序列为 5、2、1。
    /// </summary>
    [TestCase("Asc", new[] { 1, 2, 5 })]
    [TestCase("Desc", new[] { 5, 2, 1 })]
    public async Task GetAll_ShouldSortByAvailableCopies(
        string sortDirection, int[] expectedAvailableCopies)
    {
        // 新书未借出，可用副本数即创建时传入的总副本数，方便构造 1、2、5 三个不同值。
        await TestDataFactory.CreateBookAsync(_category.Id, TitleEmma, totalCopies: 2);
        await TestDataFactory.CreateBookAsync(_category.Id, TitleHamlet, totalCopies: 5);
        await TestDataFactory.CreateBookAsync(_category.Id, TitleDune, totalCopies: 1);

        var response = await GetWithQuery(BaseUrl, new()
        {
            ["sortBy"] = "AvailableCopies",
            ["sortDirection"] = sortDirection
        });

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var books = await response.ReadPayloadAsync<List<ReadBookDto>>();

        Assert.That(books, Is.Not.Null);
        Assert.That(
            books.Select(book => book.AvailableCopies),
            Is.EqualTo(expectedAvailableCopies));
    }

    /// <summary>
    /// 由馆员提交包含标题《Dune》、总副本数 4、有效分类和一位有效作者的 CreateBookDto；
    /// 期望 201 Created，响应中 Id 为正数、标题与分类信息正确、Authors 恰含该作者，
    /// TotalCopies 和 AvailableCopies 均为 4，Location 指向 /api/books/{id}，
    /// 随后 GET 该 Id 返回 200 OK。
    /// </summary>
    [Test]
    public async Task Create_ShouldReturnCreated_WithAvailableCopiesEqualToTotalCopies()
    {
        var author = await TestDataFactory.CreateAuthorAsync();
        var createDto = new CreateBookDto
        {
            Title = TitleDune,
            TotalCopies = 4,
            CategoryId = _category.Id,
            AuthorIds = [author.Id]
        };

        // 基类默认请求头携带馆员 JWT，满足 POST /api/books 的角色授权要求。
        var createResponse = await PostAsync(createDto);

        Assert.That(createResponse.StatusCode, Is.EqualTo(HttpStatusCode.Created));

        var createdBook = await createResponse.ReadPayloadAsync<ReadBookDto>();

        Assert.That(createdBook, Is.Not.Null);
        Assert.That(createdBook.Id, Is.GreaterThan(0));
        Assert.That(createdBook.Title, Is.EqualTo(TitleDune));
        Assert.That(createdBook.TotalCopies, Is.EqualTo(4));
        // 新书没有借出记录，初始可借副本数必须等于总副本数。
        Assert.That(createdBook.AvailableCopies, Is.EqualTo(4));
        Assert.That(createdBook.CategoryName, Is.EqualTo(_category.Name));
        Assert.That(createdBook.Authors.Select(author => author.Id), Is.EqualTo([author.Id]));

        // CreatedAtAction 生成的 Location 应指向新书的详情端点。
        Assert.That(createResponse.GetLocation(),
            Is.EqualTo($"{BaseUrl}/{createdBook.Id}"));

        // 再发一次 GET，确认新书可以从持久化存储中按 Id 读取。
        var getResponse = await GetByIdAsync(createdBook.Id);
        Assert.That(getResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));
    }

    /// <summary>
    /// 创建图书时在 AuthorIds 中重复传入同一位作者两次；
    /// 期望 201 Created，且响应中的 Authors 只包含一条该作者记录，验证重复作者 Id 会被去重。
    /// </summary>
    [Test]
    public async Task Create_ShouldIgnoreDuplicatedAuthorIds()
    {
        var author = await TestDataFactory.CreateAuthorAsync();

        // 重复传入同一个作者 Id，服务层先 Distinct 再建立图书与作者的多对多关联。
        var createResponse = await PostAsync(new CreateBookDto
        {
            Title = TitleDune,
            TotalCopies = 1,
            CategoryId = _category.Id,
            AuthorIds = [author.Id, author.Id]
        });

        Assert.That(createResponse.StatusCode, Is.EqualTo(HttpStatusCode.Created));

        var createdBook = await createResponse.ReadPayloadAsync<ReadBookDto>();

        Assert.That(createdBook, Is.Not.Null);
        Assert.That(createdBook.Authors.Select(author => author.Id), Is.EqualTo([author.Id]));
    }

    /// <summary>
    /// 在作者有效但 CategoryId 为不存在的 99 时尝试创建图书；
    /// 期望 400 Bad Request，且 ProblemDetails.Detail 包含无效分类 Id，
    /// 验证创建前的关联分类存在性校验。
    /// </summary>
    [Test]
    public async Task Create_ShouldReturnBadRequest_WhenCategoryDoesNotExist()
    {
        var author = await TestDataFactory.CreateAuthorAsync();

        // 其他字段合法且作者存在，仅将分类 Id 指向不存在的 99，隔离分类校验路径。
        var createResponse = await PostAsync(new CreateBookDto
        {
            Title = TitleDune,
            TotalCopies = 1,
            CategoryId = NonExistentId,
            AuthorIds = [author.Id]
        });

        Assert.That(createResponse.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        await createResponse.AssertThatProblemDetailsContain(NonExistentId.ToString());
    }

    /// <summary>
    /// 创建图书时同时提供一位有效作者和不存在的作者 Id 99；
    /// 期望 400 Bad Request，且 ProblemDetails.Detail 包含 author，
    /// 验证只要任一作者 Id 无效就会拒绝整次图书创建。
    /// </summary>
    [Test]
    public async Task Create_ShouldReturnBadRequest_WhenAnyAuthorDoesNotExist()
    {
        var author = await TestDataFactory.CreateAuthorAsync();

        // 混合有效与无效作者 Id，确保校验要求全部作者存在而不是忽略未知项。
        var createResponse = await PostAsync(new CreateBookDto
        {
            Title = TitleDune,
            TotalCopies = 1,
            CategoryId = _category.Id,
            AuthorIds = [author.Id, NonExistentId]
        });

        Assert.That(createResponse.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        await createResponse.AssertThatProblemDetailsContain("author");
    }

    /// <summary>
    /// 由馆员提交标题为空字符串、其余关联字段合法的 CreateBookDto；
    /// 期望 400 Bad Request，验证错误字典包含 Title 键，验证书名必填的数据注解约束。
    /// </summary>
    [Test]
    public async Task Create_ShouldReturnBadRequest_WhenDtoIsInvalid()
    {
        var author = await TestDataFactory.CreateAuthorAsync();

        // Title 带有 Required 约束，空字符串应在进入服务层前被模型验证拒绝。
        var createResponse = await PostAsync(new CreateBookDto
        {
            Title = string.Empty,
            TotalCopies = 1,
            CategoryId = _category.Id,
            AuthorIds = [author.Id]
        });

        Assert.That(createResponse.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        await createResponse.AssertThatValidationErrorsContain("Title");
    }

    /// <summary>
    /// 准备旧作者、新作者和 History 分类，并在默认分类下创建总副本数为 2、关联旧作者的
    /// 《Dune》；再提交把标题改为《Emma》、分类改为 History、作者集合替换为新作者的
    /// UpdateBookDto；期望 200 OK，返回同一 Id、更新后的标题、分类和作者，
    /// 随后 GET 确认标题与新作者均已持久化。
    /// </summary>
    [Test]
    public async Task Update_ShouldReturnUpdatedBook()
    {
        // 旧作者、新作者和目标分类分别用于验证 PUT 对作者关联和分类关联的替换。
        var oldAuthor = await TestDataFactory.CreateAuthorAsync("Old", "Author");
        var newAuthor = await TestDataFactory.CreateAuthorAsync("New", "Author");
        var newCategory = await TestDataFactory.CreateCategoryAsync("History");
        // 原始图书《Dune》只关联旧作者并位于默认分类。
        var createdBook = await TestDataFactory.CreateBookAsync(
            [oldAuthor.Id], _category.Id, TitleDune, totalCopies: 2);

        // 完整 PUT DTO 保持总副本数 2，但更换标题、分类和作者集合。
        var updateResponse = await PutAsync(new UpdateBookDto
        {
            Title = TitleEmma,
            TotalCopies = 2,
            CategoryId = newCategory.Id,
            AuthorIds = [newAuthor.Id]
        }, createdBook.Id);

        Assert.That(updateResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var updatedBook = await updateResponse.ReadPayloadAsync<ReadBookDto>();

        Assert.That(updatedBook, Is.Not.Null);
        Assert.That(updatedBook.Id, Is.EqualTo(createdBook.Id));
        Assert.That(updatedBook.Title, Is.EqualTo(TitleEmma));
        // 更新响应中的分类名称和作者集合应直接反映替换后的关联实体。
        Assert.That(updatedBook.CategoryId, Is.EqualTo(newCategory.Id));
        Assert.That(updatedBook.CategoryName, Is.EqualTo(newCategory.Name));
        Assert.That(updatedBook.Authors.Select(author => author.Id), Is.EqualTo([newAuthor.Id]));

        // 再次通过 GET 读取，确认数据库中的书名与作者关联确实已改变。
        var fetchedBook = await GetBookAsync(createdBook.Id);
        Assert.That(fetchedBook.Title, Is.EqualTo(TitleEmma));
        Assert.That(fetchedBook.Authors.Select(author => author.Id), Is.EqualTo([newAuthor.Id]));
    }

    /// <summary>
    /// 创建总副本数 3 的《Dune》并为其创建一笔在借借阅，使可用副本数降为 2；
    /// 随后 PUT 将 TotalCopies 提高到 5，其余字段沿用原图书；期望 200 OK，
    /// 响应中 TotalCopies=5、AvailableCopies=4，验证新增副本不会把可用数重置为总数。
    /// </summary>
    [Test]
    public async Task Update_ShouldIncreaseAvailableCopies_WhenTotalCopiesIncrease()
    {
        var book = await TestDataFactory.CreateBookAsync(
            _category.Id, TitleDune, totalCopies: 3);
        // 创建一位会员并借出 1 本，使在借数为 1、可用副本数由 3 降为 2。
        await TestDataFactory.CreateLoanForBookAsync(book.Id);

        // ToUpdateDto 沿用原标题、分类和作者，仅将总副本数从 3 增至 5，增量为 2。
        var updateResponse = await PutAsync(ToUpdateDto(book, totalCopies: 5), book.Id);

        Assert.That(updateResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var updatedBook = await updateResponse.ReadPayloadAsync<ReadBookDto>();

        Assert.That(updatedBook, Is.Not.Null);
        Assert.That(updatedBook.TotalCopies, Is.EqualTo(5));
        // 可用数由 2 同步增加 2 变为 4，仍保留 1 本在借占用。
        Assert.That(updatedBook.AvailableCopies, Is.EqualTo(4));
    }

    /// <summary>
    /// 创建总副本数 3 的《Dune》，为默认会员创建两笔在借借阅使可用副本数变为 1；
    /// 再 PUT 将 TotalCopies 减少到恰好等于在借数量 2；期望 200 OK，
    /// 响应中 TotalCopies=2、AvailableCopies=0，验证总数可降到在借数量这一允许下界。
    /// </summary>
    [Test]
    public async Task Update_ShouldDecreaseAvailableCopies_WhenTotalCopiesDecreaseDownToActiveLoansCount()
    {
        var book = await TestDataFactory.CreateBookAsync(
            _category.Id, TitleDune, totalCopies: 3);
        // 连续创建两笔未归还借阅，在借数为 2，可用副本数由 3 降为 1。
        await TestDataFactory.CreateLoanAsync(book.Id, _member.Id);
        await TestDataFactory.CreateLoanAsync(book.Id, _member.Id);

        // 总副本数从 3 降至 2，恰好等于在借数量，属于允许的下界。
        var updateResponse = await PutAsync(ToUpdateDto(book, totalCopies: 2), book.Id);

        Assert.That(updateResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var updatedBook = await updateResponse.ReadPayloadAsync<ReadBookDto>();

        Assert.That(updatedBook, Is.Not.Null);
        Assert.That(updatedBook.TotalCopies, Is.EqualTo(2));
        // 下界更新成功后全部副本均在借，可用副本数应为 0。
        Assert.That(updatedBook.AvailableCopies, Is.Zero);
    }

    /// <summary>
    /// 创建总副本数 3 的《Dune》并为其创建两笔在借借阅；再 PUT 将 TotalCopies 降到 1
    /// （小于在借数 2）；期望 409 Conflict，ProblemDetails.Detail 包含图书 Id，
    /// 随后 GET 确认 TotalCopies 仍为 3、AvailableCopies 仍为 1，验证冲突时不会部分更新。
    /// </summary>
    [Test]
    public async Task Update_ShouldReturnConflict_WhenTotalCopiesDropBelowActiveLoansCount()
    {
        var book = await TestDataFactory.CreateBookAsync(
            _category.Id, TitleDune, totalCopies: 3);
        // 两笔未归还借阅使在借数为 2，原总数为 3、可用数为 1。
        await TestDataFactory.CreateLoanAsync(book.Id, _member.Id);
        await TestDataFactory.CreateLoanAsync(book.Id, _member.Id);

        // 目标总数 1 小于在借数 2，服务层应在修改实体前拒绝该更新。
        var updateResponse = await PutAsync(ToUpdateDto(book, totalCopies: 1), book.Id);

        Assert.That(updateResponse.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
        await updateResponse.AssertThatProblemDetailsContain(book.Id.ToString());

        // 冲突后重新 GET，确认原总副本数与可用副本数都未被改写。
        var fetchedBook = await GetBookAsync(book.Id);
        Assert.That(fetchedBook.TotalCopies, Is.EqualTo(3));
        Assert.That(fetchedBook.AvailableCopies, Is.EqualTo(1));
    }

    /// <summary>
    /// 创建总副本数 2 的《Dune》，先为默认会员借出并归还两次，确保两笔借阅均已归还
    /// 且没有在借记录；再 PUT 将 TotalCopies 降为 0；期望 200 OK，
    /// 响应中 TotalCopies 与 AvailableCopies 均为 0，验证无活跃借阅时允许总数降到边界 0。
    /// </summary>
    [Test]
    public async Task Update_ShouldAllowReducingTotalCopiesToZero_WhenAllLoansWereReturned()
    {
        var book = await TestDataFactory.CreateBookAsync(
            _category.Id, TitleDune, totalCopies: 2);
        // 两次借出后立即归还，保留历史借阅记录但使在借数归零。
        await TestDataFactory.CreateReturnedLoanAsync(book.Id, _member.Id);
        await TestDataFactory.CreateReturnedLoanAsync(book.Id, _member.Id);

        // 目标总数为 0 且没有活跃借阅，边界更新应被允许。
        var updateResponse = await PutAsync(ToUpdateDto(book, totalCopies: 0), book.Id);

        Assert.That(updateResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var updatedBook = await updateResponse.ReadPayloadAsync<ReadBookDto>();

        Assert.That(updatedBook, Is.Not.Null);
        // 总副本数和可用副本数都应降为 0。
        Assert.That(updatedBook.TotalCopies, Is.Zero);
        Assert.That(updatedBook.AvailableCopies, Is.Zero);
    }

    /// <summary>
    /// 使用关联字段均有效的 UpdateBookDto 尝试更新不存在的图书 Id 99；
    /// 期望 404 Not Found，且 ProblemDetails.Detail 包含 99。
    /// </summary>
    [Test]
    public async Task Update_ShouldReturnNotFound_WhenNoBookWithTheGivenIdExists()
    {
        var author = await TestDataFactory.CreateAuthorAsync();

        // 目标图书不存在时，即使分类和作者有效也应返回 NotFound。
        var updateResponse = await PutAsync(new UpdateBookDto
        {
            Title = TitleDune,
            TotalCopies = 1,
            CategoryId = _category.Id,
            AuthorIds = [author.Id]
        }, NonExistentId);

        Assert.That(updateResponse.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        await updateResponse.AssertThatProblemDetailsContain(NonExistentId.ToString());
    }

    /// <summary>
    /// 在默认分类下创建《Dune》，再用 ToUpdateDto 把 CategoryId 替换为不存在的 99
    /// 后发起 PUT；期望 400 Bad Request，ProblemDetails.Detail 包含 99，
    /// 验证更新时同样要求目标分类存在。
    /// </summary>
    [Test]
    public async Task Update_ShouldReturnBadRequest_WhenCategoryDoesNotExist()
    {
        var book = await TestDataFactory.CreateBookAsync(_category.Id, TitleDune);

        // 仅替换分类 Id，验证图书不能被迁移到不存在的分类。
        var updateDto = ToUpdateDto(book, categoryId: NonExistentId);
        var updateResponse = await PutAsync(updateDto, book.Id);

        Assert.That(updateResponse.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        await updateResponse.AssertThatProblemDetailsContain(NonExistentId.ToString());
    }

    /// <summary>
    /// 在默认分类下创建《Dune》，再用 ToUpdateDto 提供原有效作者 Id 和不存在的作者
    /// Id 99 后发起 PUT；期望 400 Bad Request，ProblemDetails.Detail 包含 author，
    /// 验证更新时任一作者 Id 无效都会拒绝整次请求。
    /// </summary>
    [Test]
    public async Task Update_ShouldReturnBadRequest_WhenAnyAuthorDoesNotExist()
    {
        var book = await TestDataFactory.CreateBookAsync(_category.Id, TitleDune);

        // 作者集合混合有效与无效 Id，校验要求提供的所有作者都真实存在。
        var updateDto = ToUpdateDto(book, authorIds: [book.Authors.First().Id, NonExistentId]);
        var updateResponse = await PutAsync(updateDto, book.Id);

        Assert.That(updateResponse.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        await updateResponse.AssertThatProblemDetailsContain("author");
    }

    /// <summary>
    /// 在默认分类下创建《Dune》，再用 ToUpdateDto 将 Title 设为空字符串并发起 PUT；
    /// 期望 400 Bad Request，验证错误包含 Title，随后 GET 确认原标题仍为《Dune》，
    /// 验证非法 DTO 不会覆盖已保存的图书信息。
    /// </summary>
    [Test]
    public async Task Update_ShouldReturnBadRequest_WhenDtoIsInvalid()
    {
        var book = await TestDataFactory.CreateBookAsync(_category.Id, TitleDune);

        // 仅构造非法的空标题，其余字段沿用已创建图书，确保失败来自 Title 校验。
        var updateDto = ToUpdateDto(book, title: string.Empty);
        var updateResponse = await PutAsync(updateDto, book.Id);

        Assert.That(updateResponse.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        await updateResponse.AssertThatValidationErrorsContain("Title");

        // 校验失败后再次读取，确认数据库中的原标题未被覆盖。
        var fetchedBook = await GetBookAsync(book.Id);
        Assert.That(fetchedBook.Title, Is.EqualTo(TitleDune));
    }

    /// <summary>
    /// 在默认分类下创建没有任何借阅记录的《Dune》，再 DELETE /api/books/{id}；
    /// 期望 204 No Content，随后 GET 同一 Id 返回 404 Not Found，
    /// 确认无借阅历史的图书可以被删除且删除成功响应不含正文。
    /// </summary>
    [Test]
    public async Task Delete_ShouldReturnNoContent_AndRemoveBook()
    {
        var book = await TestDataFactory.CreateBookAsync(_category.Id, TitleDune);

        // 图书没有在借或历史借阅记录，满足删除条件。
        var deleteResponse = await DeleteAsync(book.Id);
        Assert.That(deleteResponse.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));

        // 删除成功后再次查询详情，确认该图书确实已不存在。
        var getResponse = await GetByIdAsync(book.Id);
        Assert.That(getResponse.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    /// <summary>
    /// 对不存在的图书 Id 99 发送 DELETE /api/books/99；
    /// 期望 404 Not Found，且 ProblemDetails.Detail 包含 99。
    /// </summary>
    [Test]
    public async Task Delete_ShouldReturnNotFound_WhenNoBookWithTheGivenIdExists()
    {
        // 数据库中没有 Id 99 的图书，删除操作应返回 NotFound。
        var deleteResponse = await DeleteAsync(NonExistentId);

        Assert.That(deleteResponse.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        await deleteResponse.AssertThatProblemDetailsContain(NonExistentId.ToString());
    }

    /// <summary>
    /// 在默认分类下创建总副本数 1 的《Dune》并为其创建一笔未归还借阅，再 DELETE 图书；
    /// 期望 409 Conflict，ProblemDetails.Detail 包含图书 Id，随后 GET 仍返回 200 OK，
    /// 确认存在活跃借阅时禁止删除图书。
    /// </summary>
    [Test]
    public async Task Delete_ShouldReturnConflict_WhenBookHasActiveLoans()
    {
        var book = await TestDataFactory.CreateBookAsync(
            _category.Id, TitleDune, totalCopies: 1);
        // 借出唯一副本会产生未归还借阅记录，从而触发删除冲突。
        await TestDataFactory.CreateLoanForBookAsync(book.Id);

        var deleteResponse = await DeleteAsync(book.Id);

        Assert.That(deleteResponse.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
        await deleteResponse.AssertThatProblemDetailsContain(book.Id.ToString());

        // 冲突后详情仍可读取，说明图书记录未被删除。
        var getResponse = await GetByIdAsync(book.Id);
        Assert.That(getResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));
    }

    /// <summary>
    /// 在默认分类下创建总副本数 1 的《Dune》，创建一笔已归还借阅后再 DELETE 图书；
    /// 期望 409 Conflict，ProblemDetails.Detail 包含图书 Id，
    /// 验证即使借阅已归还，只要存在历史借阅记录仍禁止删除图书。
    /// </summary>
    [Test]
    public async Task Delete_ShouldReturnConflict_WhenBookHasLoanHistory_EvenIfAllLoansWereReturned()
    {
        var book = await TestDataFactory.CreateBookAsync(
            _category.Id, TitleDune, totalCopies: 1);
        // 先借出再归还，因而没有活跃借阅，但数据库中仍保留已归还的历史记录。
        await TestDataFactory.CreateReturnedLoanForBookAsync(book.Id);

        // 删除检查针对任何关联借阅记录，不区分借阅是否已归还。
        var deleteResponse = await DeleteAsync(book.Id);

        Assert.That(deleteResponse.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
        await deleteResponse.AssertThatProblemDetailsContain(book.Id.ToString());
    }

    /// <summary>
    /// 请求 GET /api/books/{id}，断言返回 200 OK 后读取并返回 ReadBookDto，
    /// 用于在更新、冲突或后续操作后核对图书的持久化状态。
    /// </summary>
    private async Task<ReadBookDto> GetBookAsync(int id)
    {
        // 测试辅助读取要求详情接口成功，并直接反序列化完整图书 DTO。
        var getResponse = await GetByIdAsync(id);
        Assert.That(getResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));

        return (await getResponse.ReadPayloadAsync<ReadBookDto>())!;
    }

    /// <summary>
    /// 根据已有的 ReadBookDto 快照构造完整 UpdateBookDto：未显式传入的参数沿用原
    /// 标题、总副本数、分类 Id 和所有作者 Id，显式传入的参数则覆盖对应字段；
    /// 使用可空参数配合 ?? 合并，使 totalCopies 传入 0 等边界值时仍能生效。
    /// </summary>
    private static UpdateBookDto ToUpdateDto(
        ReadBookDto book,
        string? title = null,
        int? totalCopies = null,
        int? categoryId = null,
        int[]? authorIds = null)
    {
        // 未覆盖字段沿用快照；显式传入的 0 等非 null 值不会被回退为旧值。
        return new UpdateBookDto
        {
            Title = title ?? book.Title,
            TotalCopies = totalCopies ?? book.TotalCopies,
            CategoryId = categoryId ?? book.CategoryId,
            AuthorIds = authorIds ?? book.Authors.Select(author => author.Id).ToArray()
        };
    }
}
