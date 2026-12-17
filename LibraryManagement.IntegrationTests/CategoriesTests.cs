using LibraryManagement.Api.DTOs.Books;
using LibraryManagement.Api.DTOs.Categories;
using LibraryManagement.IntegrationTests.Utils;
using System.Net;

namespace LibraryManagement.IntegrationTests;

/// <summary>
/// 覆盖分类接口 /api/categories 的集成测试：按 Id 查询、按名称升序获取全部分类、
/// 馆员创建/更新/删除分类时的非空校验、重名冲突、不存在资源处理和关联图书冲突，
/// 以及按分类查询图书时的存在性检查、分类隔离、空结果、分页与越界页行为。
/// 测试基类为每个测试重建 InMemory 数据库并注入馆员 Bearer JWT，数据工厂通过真实
/// HTTP 端点准备分类、作者和图书；分类写入端点要求馆员角色，分类名校验由
/// FluentValidation 端点过滤器执行。
/// </summary>
[TestFixture]
internal class CategoriesTests : IntegrationTestsBase
{
    protected override string DatabaseName => nameof(CategoriesTests);
    protected override string BaseUrl => "/api/categories";
    private const string CategoryNameHistory = "History";
    private const string CategoryNameBiography = "Biography";
    private const int NonExistentCategoryId = 99;

    /// <summary>
    /// 通过馆员认证的创建端点建立 History 分类，再 GET /api/categories/{id}；
    /// 期望 200 OK，响应正文非空且 Id、Name 与创建结果一致。
    /// </summary>
    [Test]
    public async Task GetById_ShouldReturnCategory()
    {
        // 通过馆员认证的 HTTP 创建记录，作为后续查询的真实持久化样本。
        var createdCategory = await CreateAsync<CreateCategoryDto, ReadCategoryDto>(
            new CreateCategoryDto { Name = CategoryNameHistory });

        // 按创建响应返回的分类 Id 查询详情，并核对名称与标识。
        var getResponse = await GetByIdAsync(createdCategory.Id);

        Assert.That(getResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));

        var fetchedCategory = await getResponse.ReadPayloadAsync<ReadCategoryDto>();

        Assert.That(fetchedCategory, Is.Not.Null);
        Assert.That(fetchedCategory.Name, Is.EqualTo(createdCategory.Name));
        Assert.That(fetchedCategory.Id, Is.EqualTo(createdCategory.Id));
    }

    /// <summary>
    /// 请求 GET /api/categories/99 查询不存在的分类；
    /// 期望 404 Not Found，且 ProblemDetails.Detail 包含缺失的分类 Id。
    /// </summary>
    [Test]
    public async Task GetById_ShouldReturnNotFound_WhenTheCategoryDoesNotExist()
    {
        // 每个测试的数据库均已重置，常量 99 不对应任何分类。
        var getResponse = await GetByIdAsync(NonExistentCategoryId);

        Assert.That(getResponse.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        await getResponse.AssertThatProblemDetailsContain(
            NonExistentCategoryId.ToString());
    }

    /// <summary>
    /// 依次创建 History 和 Biography 两个分类后请求 GET /api/categories；
    /// 期望 200 OK，列表按 Name 升序返回 Biography、History，顺序与创建顺序相反，
    /// 验证分类列表的名称排序规则。
    /// </summary>
    [Test]
    public async Task GetAll_ShouldReturnAllCreatedCategories()
    {
        // 先创建 History 再创建 Biography，以便区分名称排序与 Id/创建顺序。
        await CreateAsync<CreateCategoryDto, ReadCategoryDto>(
            new CreateCategoryDto { Name = CategoryNameHistory });
        await CreateAsync<CreateCategoryDto, ReadCategoryDto>(
            new CreateCategoryDto { Name = CategoryNameBiography });

        var response = await GetAllAsync();

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var categories = await response.ReadPayloadAsync<List<ReadCategoryDto>>();

        Assert.That(categories, Is.Not.Null);
        // 分类列表端点按 Name 升序查询，Biography 应排在 History 之前。
        Assert.That(
            categories.Select(category => category.Name),
            Is.EqualTo([CategoryNameBiography, CategoryNameHistory]));
    }

    /// <summary>
    /// 在没有预置分类的数据库上请求 GET /api/categories；
    /// 期望 200 OK 并返回空列表，验证无分类时的查询结果。
    /// </summary>
    [Test]
    public async Task GetAll_ShouldReturnEmptyCollection_WhenNoCategoriesExist()
    {
        // 基类只初始化用户与角色，本测试未通过数据工厂创建任何分类。
        var response = await GetAllAsync();

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var categories = await response.ReadPayloadAsync<List<ReadCategoryDto>>();

        Assert.That(categories, Is.Not.Null);
        Assert.That(categories, Is.Empty);
    }

    /// <summary>
    /// 由馆员提交 Name=History 的 CreateCategoryDto；期望 201 Created，
    /// 响应中 Id 为正数、Name 为 History，Location 指向 /api/categories/{id}，
    /// 并通过 GET 确认该分类已持久化。
    /// </summary>
    [Test]
    public async Task Create_ShouldReturnCreated_WithCorrectData()
    {
        var createDto = new CreateCategoryDto { Name = CategoryNameHistory };

        // 基类注入的馆员 JWT 满足创建分类端点的角色授权要求。
        var createResponse = await PostAsync(createDto);

        Assert.That(createResponse.StatusCode, Is.EqualTo(HttpStatusCode.Created));

        var createdCategory =
            await createResponse.ReadPayloadAsync<ReadCategoryDto>();

        Assert.That(createdCategory, Is.Not.Null);
        Assert.That(createdCategory.Name, Is.EqualTo(createDto.Name));
        Assert.That(createdCategory.Id, Is.GreaterThan(0));

        // CreatedAtRoute 应生成可通过 GET 访问的新分类资源地址。
        Assert.That(createResponse.GetLocation(),
            Is.EqualTo($"{BaseUrl}/{createdCategory.Id}"));

        // 再通过详情端点读取，确认创建结果已保存且名称正确。
        await AssertCategoryExistsInTheDatabase(
            createdCategory.Id, createdCategory.Name);
    }

    /// <summary>
    /// 先创建 History 分类，再提交同名 Name=History 的创建请求；
    /// 期望 409 Conflict，且 ProblemDetails.Detail 包含 History，
    /// 验证分类名称重复时的冲突响应。
    /// </summary>
    [Test]
    public async Task Create_ShouldReturnConflict_WhenNameIsAlreadyTaken()
    {
        await CreateAsync<CreateCategoryDto, ReadCategoryDto>(
            new CreateCategoryDto { Name = CategoryNameHistory });
        // 第二次请求复用已存在的 History 名称，应命中服务端的重名检查。
        var createDto = new CreateCategoryDto { Name = CategoryNameHistory };

        var createResponse = await PostAsync(createDto);

        Assert.That(createResponse.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));

        await createResponse.AssertThatProblemDetailsContain(
            CategoryNameHistory);
    }

    /// <summary>
    /// 提交 Name 为空字符串的 CreateCategoryDto；
    /// 期望 400 Bad Request，且验证错误字典包含 Name 键，
    /// 验证 FluentValidation 对分类名的非空约束。
    /// </summary>
    [Test]
    public async Task Create_ShouldReturnBadRequest_WhenNameIsInvalid()
    {
        // CreateCategoryDtoValidator 要求 Name 非空且最长 50 个字符，空串会触发 400。
        var createDto = new CreateCategoryDto { Name = string.Empty };

        var createResponse = await PostAsync(createDto);

        Assert.That(createResponse.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        await createResponse.AssertThatValidationErrorsContain("Name");
    }

    /// <summary>
    /// 创建 History 分类后，提交 Name=Biography 的 UpdateCategoryDto 并向其 Id 发起 PUT；
    /// 期望 200 OK，返回同一 Id 且 Name 更新为 Biography，
    /// 随后 GET 确认新名称已持久化。
    /// </summary>
    [Test]
    public async Task Update_ShouldReturnUpdatedCategory()
    {
        // 先创建 History 分类，随后通过 PUT 将其重命名为 Biography。
        var createdCategory = await CreateAsync<CreateCategoryDto, ReadCategoryDto>(
            new CreateCategoryDto { Name = CategoryNameHistory });

        var updateDto = new UpdateCategoryDto { Name = CategoryNameBiography };
        // 更新请求指向刚创建的分类 Id，并提交完整的新名称。
        var updateResponse = await PutAsync(updateDto, createdCategory.Id);

        Assert.That(updateResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var updatedCategory = await updateResponse.ReadPayloadAsync<ReadCategoryDto>();

        Assert.That(updatedCategory, Is.Not.Null);
        Assert.That(updatedCategory.Name, Is.EqualTo(CategoryNameBiography));
        Assert.That(updatedCategory.Id, Is.EqualTo(createdCategory.Id));

        // 通过 GET 详情接口核对更新结果，确认改名已保存。
        await AssertCategoryExistsInTheDatabase(
            createdCategory.Id, CategoryNameBiography);
    }

    /// <summary>
    /// 创建 History 分类后，再提交 Name 仍为 History 的 UpdateCategoryDto 发起 PUT；
    /// 期望 200 OK，返回同一 Id 且名称保持 History，并通过 GET 确认成功，
    /// 验证重名检查会排除被更新分类自身的 Id。
    /// </summary>
    [Test]
    public async Task Update_ShouldReturnUpdatedCategory_WhenNameRemainsTheSame()
    {
        var createdCategory = await CreateAsync<CreateCategoryDto, ReadCategoryDto>(
            new CreateCategoryDto { Name = CategoryNameHistory });

        // 分类更新为自身已占用的 History 名称时，不应被误判为与其他分类重名。
        var updateDto = new UpdateCategoryDto { Name = CategoryNameHistory };
        var updateResponse = await PutAsync(updateDto, createdCategory.Id);

        Assert.That(updateResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var updatedCategory = await updateResponse.ReadPayloadAsync<ReadCategoryDto>();

        Assert.That(updatedCategory, Is.Not.Null);
        Assert.That(updatedCategory.Name, Is.EqualTo(CategoryNameHistory));
        Assert.That(updatedCategory.Id, Is.EqualTo(createdCategory.Id));

        // 通过 GET 详情核对更新后的持久化名称仍为 History。
        await AssertCategoryExistsInTheDatabase(
            createdCategory.Id, createdCategory.Name);
    }

    /// <summary>
    /// 对不存在的分类 Id 99 提交 Name=Biography 的 UpdateCategoryDto 并 PUT；
    /// 期望 404 Not Found，且 ProblemDetails.Detail 包含 99。
    /// </summary>
    [Test]
    public async Task Update_ShouldReturnNotFound_WhenNoCategoryWithTheGivenIdExists()
    {
        var updateDto = new UpdateCategoryDto { Name = CategoryNameBiography };
        // 目标分类不存在时，更新端点应在执行改名之前返回 NotFound。
        var updateResponse = await PutAsync(updateDto, NonExistentCategoryId);

        Assert.That(updateResponse.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        await updateResponse.AssertThatProblemDetailsContain(
            NonExistentCategoryId.ToString());
    }

    /// <summary>
    /// 先创建 Biography 分类，再创建 History 分类；随后尝试把 History 分类的 Name
    /// 更新为已被占用的 Biography；期望 409 Conflict，ProblemDetails.Detail 包含
    /// Biography，并通过 GET 确认 History 分类名称保持原值。
    /// </summary>
    [Test]
    public async Task Update_ShouldReturnConflict_WhenNewNameIsTaken()
    {
        // 先占用 Biography 名称，再创建待更新的 History 分类。
        await CreateAsync<CreateCategoryDto, ReadCategoryDto>(
            new CreateCategoryDto { Name = CategoryNameBiography });

        var createdCategory = await CreateAsync<CreateCategoryDto, ReadCategoryDto>(
            new CreateCategoryDto { Name = CategoryNameHistory });

        var updateDto = new UpdateCategoryDto { Name = CategoryNameBiography };
        // 重名检查排除当前分类 Id 后仍会命中 Biography，因此拒绝此次改名。
        var updateResponse = await PutAsync(updateDto, createdCategory.Id);

        Assert.That(updateResponse.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
        await updateResponse.AssertThatProblemDetailsContain(CategoryNameBiography);

        // 冲突后重新 GET，确认待更新的 History 分类并未被改成 Biography。
        await AssertCategoryExistsInTheDatabase(
            createdCategory.Id, createdCategory.Name);
    }

    /// <summary>
    /// 创建 History 分类后，提交 Name 为空字符串的 UpdateCategoryDto 并 PUT；
    /// 期望 400 Bad Request，且验证错误字典包含 Name 键，
    /// 验证 FluentValidation 对更新请求分类名的非空约束。
    /// </summary>
    [Test]
    public async Task Update_ShouldReturnBadRequest_WhenNameIsInvalid()
    {
        var createdCategory = await CreateAsync<CreateCategoryDto, ReadCategoryDto>(
            new CreateCategoryDto { Name = CategoryNameHistory });

        // 空名称违反 UpdateCategoryDtoValidator 的非空规则，校验过滤器会返回 400。
        var updateDto = new UpdateCategoryDto { Name = string.Empty };

        var updateResponse = await PutAsync(updateDto, createdCategory.Id);

        Assert.That(updateResponse.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        await updateResponse.AssertThatValidationErrorsContain("Name");
    }

    /// <summary>
    /// 创建 History 分类后发送 DELETE /api/categories/{id}；
    /// 期望 204 No Content，随后 GET 同一 Id 返回 404 Not Found，
    /// 确认无关联图书的分类可被删除且删除成功响应不含正文。
    /// </summary>
    [Test]
    public async Task Delete_ShouldReturnNoContent_AndRemoveCategory()
    {
        var createdCategory = await CreateAsync<CreateCategoryDto, ReadCategoryDto>(
            new CreateCategoryDto { Name = CategoryNameHistory });

        // 该分类下没有图书，不存在关联冲突，允许直接删除。
        var deleteResponse = await DeleteAsync(createdCategory.Id);
        Assert.That(deleteResponse.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));

        // 删除后再次 GET，确认分类记录已被移除。
        var getResponse = await GetByIdAsync(createdCategory.Id);
        Assert.That(getResponse.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    /// <summary>
    /// 对不存在的分类 Id 99 发送 DELETE /api/categories/99；
    /// 期望 404 Not Found，且 ProblemDetails.Detail 包含 99。
    /// </summary>
    [Test]
    public async Task Delete_ShouldReturnNotFound_WhenNoCategoryWithTheGivenIdExists()
    {
        // 数据库中无 Id 99 的分类，删除操作应返回 NotFound。
        var deleteResponse = await DeleteAsync(NonExistentCategoryId);

        Assert.That(deleteResponse.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        await deleteResponse.AssertThatProblemDetailsContain(
            NonExistentCategoryId.ToString());
    }

    /// <summary>
    /// 创建 History 分类并通过数据工厂在分类下添加一本图书，再尝试 DELETE 该分类；
    /// 期望 409 Conflict，ProblemDetails.Detail 包含分类 Id，
    /// 并通过 GET 确认原分类仍存在，验证有关联图书时的删除保护。
    /// </summary>
    [Test]
    public async Task Delete_ShouldReturnConflict_WhenCategoryHasBooks()
    {
        var createdCategory = await CreateAsync<CreateCategoryDto, ReadCategoryDto>(
            new CreateCategoryDto { Name = CategoryNameHistory });

        // 在目标分类下创建一本书，制造分类不能直接删除的关联场景。
        await TestDataFactory.CreateBookAsync(createdCategory.Id);

        var deleteResponse = await DeleteAsync(createdCategory.Id);

        Assert.That(deleteResponse.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
        await deleteResponse.AssertThatProblemDetailsContain(
            createdCategory.Id.ToString());

        // 冲突后再次 GET，确认分类记录未被删除且名称保持 History。
        await AssertCategoryExistsInTheDatabase(
            createdCategory.Id, createdCategory.Name);
    }

    /// <summary>
    /// 请求不存在分类 Id 99 的图书列表 GET /api/categories/99/books；
    /// 期望 404 Not Found，且 ProblemDetails.Detail 包含 99，
    /// 验证按分类查询图书前会先检查分类是否存在。
    /// </summary>
    [Test]
    public async Task GetBooksByCategory_ShouldReturnNotFound_WhenCategoryDoesNotExist()
    {
        // 分类不存在时，应在分页查询图书前返回 404，而不是返回空列表。
        var getBooksByCategoryResponse = await GetBooksByCategoryAsync(NonExistentCategoryId);

        Assert.That(getBooksByCategoryResponse.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        await getBooksByCategoryResponse.AssertThatProblemDetailsContain(
            NonExistentCategoryId.ToString());
    }

    /// <summary>
    /// 创建 History 和 Biography 两个分类，分别向其中添加《Book1》《Book2》与
    /// 《Book3》《Book4》；请求 GET /api/categories/{HistoryId}/books；
    /// 期望 200 OK，只返回 History 分类下的 Book1、Book2（按 Id 顺序），
    /// 并带有 X-Total-Count=2、X-Total-Pages=1 分页头，验证分类隔离和默认分页。
    /// </summary>
    [Test]
    public async Task GetBooksByCategory_ShouldReturnBooks_ForThatCategoryOnly()
    {
        var category1 = await CreateAsync<CreateCategoryDto, ReadCategoryDto>(
            new CreateCategoryDto { Name = CategoryNameHistory });
        var category2 = await CreateAsync<CreateCategoryDto, ReadCategoryDto>(
            new CreateCategoryDto { Name = CategoryNameBiography });

        // 两个分类各放两本书，用于验证端点只返回路径所指定分类的图书。
        await TestDataFactory.CreateBookAsync(category1.Id, title: "Book1");
        await TestDataFactory.CreateBookAsync(category1.Id, title: "Book2");
        await TestDataFactory.CreateBookAsync(category2.Id, title: "Book3");
        await TestDataFactory.CreateBookAsync(category2.Id, title: "Book4");

        // 未传分页参数时使用默认第 1 页、每页 10 条，History 的两本书应全部返回。
        var getBooksByCategoryResponse = await GetBooksByCategoryAsync(category1.Id);
        Assert.That(getBooksByCategoryResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));

        var books = await getBooksByCategoryResponse.ReadPayloadAsync<List<ReadBookDto>>();

        Assert.That(books, Is.Not.Null);
        Assert.That(
            books.Select(book => book.Title),
            Is.EqualTo(["Book1", "Book2"]));

        // 分页头只统计当前分类的两本书，而不是全库的四本。
        getBooksByCategoryResponse.AssertThatPaginationHeadersAre(
            totalCount: 2, totalPages: 1);
    }

    /// <summary>
    /// 创建 History 分类但不添加任何图书，再请求 GET /api/categories/{id}/books；
    /// 期望 200 OK、返回空列表，并带有 X-Total-Count=0、X-Total-Pages=0 分页头，
    /// 确认分类存在但没有图书时不是 404。
    /// </summary>
    [Test]
    public async Task GetBooksByCategory_ShouldReturnEmptyCollection_WhenCategoryHasNoBooks()
    {
        var category = await CreateAsync<CreateCategoryDto, ReadCategoryDto>(
            new CreateCategoryDto { Name = CategoryNameHistory });

        // 分类本身存在，仅缺少关联图书，因此应返回 200 空集而非 404。
        var getBooksByCategoryResponse = await GetBooksByCategoryAsync(category.Id);
        Assert.That(getBooksByCategoryResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));

        var books = await getBooksByCategoryResponse.ReadPayloadAsync<List<ReadBookDto>>();

        Assert.That(books, Is.Not.Null);
        Assert.That(books, Is.Empty);

        // 空分类的图书列表也应携带零值的分页摘要头。
        getBooksByCategoryResponse.AssertThatPaginationHeadersAre(
            totalCount: 0, totalPages: 0);
    }

    /// <summary>
    /// 创建 History 分类并向其中添加《Book1》至《Book5》五本书，再以
    /// pageNumber=2、pageSize=3 请求该分类的图书列表；期望 200 OK，按 Id 排序跳过前
    /// 3 条后返回 Book4、Book5，分页头为 X-Total-Count=5、X-Total-Pages=2。
    /// </summary>
    [Test]
    public async Task GetBooksByCategory_ShouldRespectPagination_AndSetResponseHeaders()
    {
        var category = await CreateAsync<CreateCategoryDto, ReadCategoryDto>(
            new CreateCategoryDto { Name = CategoryNameHistory });

        // 图书标题与自增 Id 顺序一致，便于验证分类内分页切片。
        for (int i = 1; i <= 5; ++i)
        {
            await TestDataFactory.CreateBookAsync(category.Id, title: $"Book{i}");
        }

        // 请求分类内第 2 页、每页 3 条，期望只返回剩余的 Book4 和 Book5。
        var getBooksByCategoryResponse = await GetBooksByCategoryAsync(
            category.Id, 2, 3);
        Assert.That(getBooksByCategoryResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));

        var books = await getBooksByCategoryResponse.ReadPayloadAsync<List<ReadBookDto>>();

        Assert.That(books, Is.Not.Null);
        Assert.That(
            books.Select(book => book.Title),
            Is.EqualTo(["Book4", "Book5"]));

        // 总量仍是分类内 5 本书，按每页 3 本计算共 2 页。
        getBooksByCategoryResponse.AssertThatPaginationHeadersAre(
            totalCount: 5, totalPages: 2);
    }

    /// <summary>
    /// 创建 History 分类并向其中添加《Book1》至《Book5》五本书，再以
    /// pageNumber=3、pageSize=3 请求该分类的图书列表（超过总页数 2）；
    /// 期望 200 OK、返回空列表，分页头仍为 X-Total-Count=5、X-Total-Pages=2，
    /// 验证越界页不报错且分页摘要保持全集统计。
    /// </summary>
    [Test]
    public async Task GetBooksByCategory_ShouldReturnEmptyCollection_WhenPageNumberExceedsTotalPages()
    {
        var category = await CreateAsync<CreateCategoryDto, ReadCategoryDto>(
            new CreateCategoryDto { Name = CategoryNameHistory });

        // 五本书按每页 3 本共 2 页，第 3 页超出范围且没有任何可返回记录。
        for (int i = 1; i <= 5; ++i)
        {
            await TestDataFactory.CreateBookAsync(category.Id, title: $"Book{i}");
        }

        // 越界页码应正常返回 200 空集合，而不是作为非法请求返回 400。
        var getBooksByCategoryResponse = await GetBooksByCategoryAsync(
            category.Id, 3, 3);
        Assert.That(getBooksByCategoryResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));

        var books = await getBooksByCategoryResponse.ReadPayloadAsync<List<ReadBookDto>>();

        Assert.That(books, Is.Not.Null);
        Assert.That(books, Is.Empty);

        // 即使当前页为空，总记录数与总页数仍按分类内全部 5 本图书计算。
        getBooksByCategoryResponse.AssertThatPaginationHeadersAre(
            totalCount: 5, totalPages: 2);
    }

    /// <summary>
    /// 通过 GET /api/categories/{id} 重新读取分类，断言返回 200 OK、正文非空且
    /// Name 与预期一致；方法名表示数据库存在性检查，实际通过 HTTP API 验证持久化结果。
    /// </summary>
    private async Task AssertCategoryExistsInTheDatabase(int id, string categoryName)
    {
        // 通过公开详情端点确认分类仍存在，并核对持久化后的名称。
        var getCategoryResponse = await GetByIdAsync(id);
        Assert.That(getCategoryResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var categoryFromGetResponse = await getCategoryResponse.ReadPayloadAsync<ReadCategoryDto>();
        Assert.That(categoryFromGetResponse, Is.Not.Null);
        Assert.That(categoryFromGetResponse.Name, Is.EqualTo(categoryName));
    }

    /// <summary>
    /// 向 /api/categories/{categoryId}/books 发起 GET 请求，并把可选的 pageNumber 和
    /// pageSize 作为查询参数发送；返回原始 HTTP 响应，供调用方断言状态码、正文和分页头。
    /// </summary>
    protected async Task<HttpResponseMessage> GetBooksByCategoryAsync(
        int categoryId,
        int? pageNumber = null,
        int? pageSize = null)
    {
        var queryParameters = new Dictionary<string, string?>
        {
            ["pageNumber"] = pageNumber?.ToString(),
            ["pageSize"] = pageSize?.ToString()
        };

        return await GetWithQuery(
            $"{BaseUrl}/{categoryId}/books", queryParameters);
    }
}
