using LibraryManagement.Api.DTOs.Authors;
using LibraryManagement.IntegrationTests.Utils;
using System.Net;

namespace LibraryManagement.IntegrationTests;

/// <summary>
/// 覆盖作者接口 /api/authors 的集成测试：按 Id 查询作者及其图书、匿名分页列表、
/// 馆员创建与完整更新、可选出生年份的空值语义、JSON Patch 局部更新与路径/值校验，
/// 以及删除时的存在性、图书关联冲突与持久化结果检查。测试基类为每个测试重建
/// InMemory 数据库并注入馆员 Bearer JWT，数据工厂通过真实 HTTP 端点准备作者和图书。
/// </summary>
[TestFixture]
internal class AuthorsTests : IntegrationTestsBase
{
    protected override string DatabaseName => nameof(AuthorsTests);
    protected override string BaseUrl => "/api/authors";
    private const string FirstNameGeorge = "George";
    private const string LastNameOrwell = "Orwell";
    private const int YearOfBirthOrwell = 1903;
    private const string FirstNameJane = "Jane";
    private const string LastNameAusten = "Austen";
    private const int YearOfBirthAusten = 1775;
    private const int NonExistentAuthorId = 99;

    /// <summary>
    /// 先创建作者 George Orwell（1903 年出生）并为其关联《1984》和《Animal Farm》两本书；
    /// GET /api/authors/{id} 应返回 200 OK，响应中的 Id、姓名、出生年份与作者一致，
    /// Books 等价包含两本书的 Id 和标题。
    /// </summary>
    [Test]
    public async Task GetById_ShouldReturnAuthor_WithBooks()
    {
        // 通过馆员认证的客户端准备作者和两本书，图书创建接口会自动复用或建立默认分类。
        var author = await TestDataFactory.CreateAuthorAsync(
            FirstNameGeorge, LastNameOrwell, YearOfBirthOrwell);
        var book1 = await TestDataFactory.CreateBookAsync([author.Id], "1984");
        var book2 = await TestDataFactory.CreateBookAsync([author.Id], "Animal Farm");

        // 详情端点应同时装配作者基本信息和关联图书集合。
        var getResponse = await GetByIdAsync(author.Id);

        Assert.That(getResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));

        var fetchedAuthor = await getResponse.ReadPayloadAsync<ReadAuthorDetailDto>();

        Assert.That(fetchedAuthor, Is.Not.Null);
        Assert.That(fetchedAuthor.Id, Is.EqualTo(author.Id));
        Assert.That(fetchedAuthor.FirstName, Is.EqualTo(FirstNameGeorge));
        Assert.That(fetchedAuthor.LastName, Is.EqualTo(LastNameOrwell));
        Assert.That(fetchedAuthor.YearOfBirth, Is.EqualTo(YearOfBirthOrwell));
        // Id 与标题按键值对比较，不依赖图书集合的返回顺序。
        Assert.That(
            fetchedAuthor.Books.Select(book => (book.Id, book.Title)),
            Is.EquivalentTo([(book1.Id, "1984"), (book2.Id, "Animal Farm")]));
    }

    /// <summary>
    /// 在数据库中没有 Id 为 99 的作者时请求 GET /api/authors/99；
    /// 期望 404 Not Found，且 ProblemDetails.Detail 包含缺失的作者 Id。
    /// </summary>
    [Test]
    public async Task GetById_ShouldReturnNotFound_WhenTheAuthorDoesNotExist()
    {
        // 每个测试的数据库均被重置，常量 99 必为不存在的作者 Id。
        var getResponse = await GetByIdAsync(NonExistentAuthorId);

        Assert.That(getResponse.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        // 错误响应需通过 ProblemDetails 指明未找到的资源 Id。
        await getResponse.AssertThatProblemDetailsContain(
            NonExistentAuthorId.ToString());
    }

    /// <summary>
    /// 创建作者 George Orwell 和 Jane Austen 后请求 GET /api/authors；
    /// 期望 200 OK，列表按 Id 升序返回两条不含 Books 的 ReadAuthorDto，
    /// 字段与创建结果一致，并带有 X-Total-Count=2、X-Total-Pages=1 分页头。
    /// </summary>
    [Test]
    public async Task GetAll_ShouldReturnAllAuthors_OrderedById()
    {
        // 先创建 Orwell 再创建 Austen，自增 Id 顺序与创建顺序一致。
        var author1 = await TestDataFactory.CreateAuthorAsync(
            FirstNameGeorge, LastNameOrwell, YearOfBirthOrwell);
        var author2 = await TestDataFactory.CreateAuthorAsync(
            FirstNameJane, LastNameAusten, YearOfBirthAusten);

        // 列表端点未传排序参数时按 Id 升序查询，且 ReadAuthorDto 只返回作者基本信息。
        var response = await GetAllAsync();

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var authors = await response.ReadPayloadAsync<List<ReadAuthorDto>>();

        Assert.That(authors, Is.Not.Null);
        Assert.That(authors, Is.EqualTo(new[]
        {
            new ReadAuthorDto
            {
                Id = author1.Id,
                FirstName = FirstNameGeorge,
                LastName = LastNameOrwell,
                YearOfBirth = YearOfBirthOrwell
            },
            new ReadAuthorDto
            {
                Id = author2.Id,
                FirstName = FirstNameJane,
                LastName = LastNameAusten,
                YearOfBirth = YearOfBirthAusten
            }
        }));

        // 默认分页为第 1 页、每页 10 条，总数 2 对应 1 页，同时校验两个分页响应头。
        response.AssertThatPaginationHeadersAre(totalCount: 2, totalPages: 1);
    }

    /// <summary>
    /// 在重置后的空数据库上直接请求 GET /api/authors；
    /// 期望 200 OK、返回空列表，并带有 X-Total-Count=0、X-Total-Pages=0，
    /// 验证无数据时的列表响应及分页头零值。
    /// </summary>
    [Test]
    public async Task GetAll_ShouldReturnEmptyCollection_WhenNoAuthorsExist()
    {
        // 基类初始化只创建认证用户，不预置任何领域作者记录。
        var response = await GetAllAsync();

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var authors = await response.ReadPayloadAsync<List<ReadAuthorDto>>();

        Assert.That(authors, Is.Not.Null);
        Assert.That(authors, Is.Empty);

        // 无数据时仍返回分页摘要头，且总记录数和总页数都为 0。
        response.AssertThatPaginationHeadersAre(totalCount: 0, totalPages: 0);
    }

    /// <summary>
    /// 创建 5 位作者（LastName 依次为 Author1 至 Author5），再以 pageNumber=2、pageSize=3
    /// 请求 GET /api/authors；期望 200 OK，按 Id 排序跳过前 3 条后返回 Author4、Author5，
    /// 分页头为 X-Total-Count=5、X-Total-Pages=2。
    /// </summary>
    [Test]
    public async Task GetAll_ShouldRespectPagination_AndSetResponseHeaders()
    {
        // 仅指定 LastName，其余字段取数据工厂默认值；Id 随创建顺序递增。
        for (int i = 1; i <= 5; ++i)
        {
            await TestDataFactory.CreateAuthorAsync(lastName: $"Author{i}");
        }

        // 请求第 2 页、每页 3 条，验证偏移量以及末页不足一页的结果。
        var response = await GetWithQuery(BaseUrl, new()
        {
            ["pageNumber"] = "2",
            ["pageSize"] = "3"
        });

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var authors = await response.ReadPayloadAsync<List<ReadAuthorDto>>();

        Assert.That(authors, Is.Not.Null);
        Assert.That(
            authors.Select(author => author.LastName),
            Is.EqualTo(["Author4", "Author5"]));

        // 总量按全部 5 位作者计算，总页数为向上取整后的 2。
        response.AssertThatPaginationHeadersAre(totalCount: 5, totalPages: 2);
    }

    /// <summary>
    /// 提交包含 FirstName、LastName、YearOfBirth 的合法 CreateAuthorDto；
    /// 期望 201 Created，响应中 Id 为正数、字段与请求一致且 Books 为空，
    /// Location 指向 /api/authors/{id}，并通过 GET 确认作者已持久化。
    /// </summary>
    [Test]
    public async Task Create_ShouldReturnCreated_WithCorrectData()
    {
        var createDto = new CreateAuthorDto
        {
            FirstName = FirstNameGeorge,
            LastName = LastNameOrwell,
            YearOfBirth = YearOfBirthOrwell
        };

        // 基类已将馆员 JWT 放入默认请求头，满足创建端点仅允许馆员访问的授权要求。
        var createResponse = await PostAsync(createDto);

        Assert.That(createResponse.StatusCode, Is.EqualTo(HttpStatusCode.Created));

        var createdAuthor = await createResponse.ReadPayloadAsync<ReadAuthorDetailDto>();

        Assert.That(createdAuthor, Is.Not.Null);
        Assert.That(createdAuthor.Id, Is.GreaterThan(0));
        Assert.That(createdAuthor.FirstName, Is.EqualTo(FirstNameGeorge));
        Assert.That(createdAuthor.LastName, Is.EqualTo(LastNameOrwell));
        Assert.That(createdAuthor.YearOfBirth, Is.EqualTo(YearOfBirthOrwell));
        Assert.That(createdAuthor.Books, Is.Empty);

        // CreatedAtAction 生成的 Location 应指向刚创建作者的详情地址。
        Assert.That(createResponse.GetLocation(),
            Is.EqualTo($"{BaseUrl}/{createdAuthor.Id}"));

        // 辅助方法通过 GET 详情接口重新读取，确认创建结果可按 Id 查询并已持久化。
        await AssertAuthorExistsInTheDatabase(
            createdAuthor.Id, FirstNameGeorge, LastNameOrwell, YearOfBirthOrwell);
    }

    /// <summary>
    /// 提交包含 FirstName、LastName 的合法创建请求但不提供可选的 YearOfBirth；
    /// 期望 201 Created，响应中的 YearOfBirth 为 null，验证出生年份允许缺省。
    /// </summary>
    [Test]
    public async Task Create_ShouldReturnCreated_WhenYearOfBirthIsNotProvided()
    {
        // YearOfBirth 在 CreateAuthorDto 中可空且非必填，这里只设置必填的姓名。
        var createDto = new CreateAuthorDto
        {
            FirstName = FirstNameGeorge,
            LastName = LastNameOrwell
        };

        var createResponse = await PostAsync(createDto);

        Assert.That(createResponse.StatusCode, Is.EqualTo(HttpStatusCode.Created));

        var createdAuthor = await createResponse.ReadPayloadAsync<ReadAuthorDetailDto>();

        Assert.That(createdAuthor, Is.Not.Null);
        Assert.That(createdAuthor.YearOfBirth, Is.Null);
    }

    /// <summary>
    /// 提交 FirstName 为空字符串、LastName 有效的创建请求；
    /// 期望 400 Bad Request，验证错误字典包含 FirstName 键，验证 DTO 必填约束生效。
    /// </summary>
    [Test]
    public async Task Create_ShouldReturnBadRequest_WhenDtoIsInvalid()
    {
        // FirstName 带有 Required 约束，空字符串会触发模型验证失败。
        var createDto = new CreateAuthorDto
        {
            FirstName = string.Empty,
            LastName = LastNameOrwell
        };

        var createResponse = await PostAsync(createDto);

        Assert.That(createResponse.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        // 校验失败应通过 ValidationProblemDetails 指明出错属性。
        await createResponse.AssertThatValidationErrorsContain("FirstName");
    }

    /// <summary>
    /// 先创建作者 George Orwell（1903）并关联一本《1984》，再用 UpdateAuthorDto 将作者
    /// 完整更新为 Jane Austen（1775）；期望 200 OK，返回 Id 不变、姓名字段和出生年份
    /// 已更新且 Books 仍包含原书，随后 GET 确认更新已持久化。
    /// </summary>
    [Test]
    public async Task Update_ShouldReturnUpdatedAuthor_AndKeepBooks()
    {
        // 先绑定一本书，验证更新作者基本资料不会清空或破坏已有著作关系。
        var author = await TestDataFactory.CreateAuthorAsync(
            FirstNameGeorge, LastNameOrwell, YearOfBirthOrwell);
        var book = await TestDataFactory.CreateBookAsync([author.Id], "1984");

        var updateDto = new UpdateAuthorDto
        {
            FirstName = FirstNameJane,
            LastName = LastNameAusten,
            YearOfBirth = YearOfBirthAusten
        };
        // PUT 使用完整作者 DTO 替换姓名与出生年份，并指向原作者 Id。
        var updateResponse = await PutAsync(updateDto, author.Id);

        Assert.That(updateResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var updatedAuthor = await updateResponse.ReadPayloadAsync<ReadAuthorDetailDto>();

        Assert.That(updatedAuthor, Is.Not.Null);
        Assert.That(updatedAuthor.Id, Is.EqualTo(author.Id));
        Assert.That(updatedAuthor.FirstName, Is.EqualTo(FirstNameJane));
        Assert.That(updatedAuthor.LastName, Is.EqualTo(LastNameAusten));
        Assert.That(updatedAuthor.YearOfBirth, Is.EqualTo(YearOfBirthAusten));
        // 响应详情中的 Books 仍应只包含先前关联的那本书。
        Assert.That(updatedAuthor.Books.Select(book => book.Id), Is.EqualTo([book.Id]));

        // 通过详情接口再次读取，确认修改落库而非仅反映在更新响应中。
        await AssertAuthorExistsInTheDatabase(
            author.Id, FirstNameJane, LastNameAusten, YearOfBirthAusten);
    }

    /// <summary>
    /// 先创建出生年份为 1903 的作者，再提交不提供 YearOfBirth 的 UpdateAuthorDto；
    /// 期望 200 OK，并通过 GET 确认作者姓名不变且 YearOfBirth 已被清空为 null，
    /// 体现完整 PUT 更新对可空字段的清空语义。
    /// </summary>
    [Test]
    public async Task Update_ShouldClearYearOfBirth_WhenItIsNotProvided()
    {
        var author = await TestDataFactory.CreateAuthorAsync(
            FirstNameGeorge, LastNameOrwell, YearOfBirthOrwell);

        // 完整 PUT 更新未提供可空字段时按 null 处理，而不是保留旧值 1903。
        var updateDto = new UpdateAuthorDto
        {
            FirstName = FirstNameGeorge,
            LastName = LastNameOrwell
        };
        var updateResponse = await PutAsync(updateDto, author.Id);

        Assert.That(updateResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));

        // 只断言更新成功及最终持久化值，明确验证旧出生年份已被清除。
        await AssertAuthorExistsInTheDatabase(
            author.Id, FirstNameGeorge, LastNameOrwell, yearOfBirth: null);
    }

    /// <summary>
    /// 使用合法 UpdateAuthorDto 更新不存在的作者 Id 99；
    /// 期望 404 Not Found，且 ProblemDetails.Detail 包含 99。
    /// </summary>
    [Test]
    public async Task Update_ShouldReturnNotFound_WhenNoAuthorWithTheGivenIdExists()
    {
        var updateDto = new UpdateAuthorDto
        {
            FirstName = FirstNameJane,
            LastName = LastNameAusten
        };
        // 数据库已重置且不存在 Id 99，服务层查找目标作者时应返回 NotFound。
        var updateResponse = await PutAsync(updateDto, NonExistentAuthorId);

        Assert.That(updateResponse.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        await updateResponse.AssertThatProblemDetailsContain(
            NonExistentAuthorId.ToString());
    }

    /// <summary>
    /// 先创建作者 George Orwell（1903），再对该 Id 提交 FirstName 为空字符串的
    /// UpdateAuthorDto；期望 400 Bad Request，验证错误包含 FirstName，
    /// 并重新 GET 确认原作者记录完全未被修改。
    /// </summary>
    [Test]
    public async Task Update_ShouldReturnBadRequest_WhenDtoIsInvalid()
    {
        var author = await TestDataFactory.CreateAuthorAsync(
            FirstNameGeorge, LastNameOrwell, YearOfBirthOrwell);

        var updateDto = new UpdateAuthorDto
        {
            FirstName = string.Empty,
            LastName = LastNameAusten
        };
        // FirstName 违反必填校验，请求应在模型校验阶段被拒绝。
        var updateResponse = await PutAsync(updateDto, author.Id);

        Assert.That(updateResponse.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        await updateResponse.AssertThatValidationErrorsContain("FirstName");

        // 校验失败不应产生部分更新，原姓名和出生年份都必须保持不变。
        await AssertAuthorExistsInTheDatabase(
            author.Id, FirstNameGeorge, LastNameOrwell, YearOfBirthOrwell);
    }

    /// <summary>
    /// 创建作者 George Orwell（1903）后，发送 JSON Patch 的 replace 操作将 /lastName
    /// 改为 Austen；期望 200 OK，响应中仅 LastName 变化，FirstName 与 YearOfBirth
    /// 保持不变，并通过 GET 确认持久化结果。
    /// </summary>
    [Test]
    public async Task Patch_ShouldUpdateOnlyPatchedProperties()
    {
        var author = await TestDataFactory.CreateAuthorAsync(
            FirstNameGeorge, LastNameOrwell, YearOfBirthOrwell);

        // application/json-patch+json 的 replace 操作把 PatchAuthorDto.LastName 设为 Austen。
        var patchResponse = await JsonPatchAsync(
            author.Id,
            JsonPatchOperation.Replace("/lastName", LastNameAusten));

        Assert.That(patchResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var patchedAuthor = await patchResponse.ReadPayloadAsync<ReadAuthorDetailDto>();

        Assert.That(patchedAuthor, Is.Not.Null);
        // 局部更新只改指定字段，未提供的 FirstName 和 YearOfBirth 应维持原值。
        Assert.That(patchedAuthor.FirstName, Is.EqualTo(FirstNameGeorge));
        Assert.That(patchedAuthor.LastName, Is.EqualTo(LastNameAusten));
        Assert.That(patchedAuthor.YearOfBirth, Is.EqualTo(YearOfBirthOrwell));

        // 通过 GET 再次查询，确认补丁结果已保存到持久化存储。
        await AssertAuthorExistsInTheDatabase(
            author.Id, FirstNameGeorge, LastNameAusten, YearOfBirthOrwell);
    }

    /// <summary>
    /// 对作者 George Orwell（1903）一次发送两个 JSON Patch replace 操作，
    /// 分别把 /firstName 改为 Jane、/yearOfBirth 改为 1775；期望 200 OK，
    /// 并通过 GET 确认 FirstName 和 YearOfBirth 都已生效，LastName 仍为 Orwell。
    /// </summary>
    [Test]
    public async Task Patch_ShouldApplyMultipleOperations()
    {
        var author = await TestDataFactory.CreateAuthorAsync(
            FirstNameGeorge, LastNameOrwell, YearOfBirthOrwell);

        // 同一补丁文档按顺序应用两个 replace，未涉及的 LastName 不应被改动。
        var patchResponse = await JsonPatchAsync(
            author.Id,
            JsonPatchOperation.Replace("/firstName", FirstNameJane),
            JsonPatchOperation.Replace("/yearOfBirth", YearOfBirthAusten));

        Assert.That(patchResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));

        // 响应只检查成功状态，最终字段值通过 GET 详情接口在持久化后校验。
        await AssertAuthorExistsInTheDatabase(
            author.Id, FirstNameJane, LastNameOrwell, YearOfBirthAusten);
    }

    /// <summary>
    /// 对不存在的作者 Id 99 发送修改 /lastName 的 JSON Patch 请求；
    /// 期望 404 Not Found，且 ProblemDetails.Detail 包含 99。
    /// </summary>
    [Test]
    public async Task Patch_ShouldReturnNotFound_WhenNoAuthorWithTheGivenIdExists()
    {
        // 即使补丁文档本身合法，目标资源不存在时也必须返回 NotFound。
        var patchResponse = await JsonPatchAsync(
            NonExistentAuthorId,
            JsonPatchOperation.Replace("/lastName", LastNameAusten));

        Assert.That(patchResponse.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        await patchResponse.AssertThatProblemDetailsContain(
            NonExistentAuthorId.ToString());
    }

    /// <summary>
    /// 创建作者 George Orwell（1903）后，发送把 /firstName 替换为空字符串的 JSON Patch；
    /// 期望 400 Bad Request，验证错误包含 FirstName，并通过 GET 确认作者数据保持原样。
    /// </summary>
    [Test]
    public async Task Patch_ShouldReturnBadRequest_WhenPatchedValueIsInvalid()
    {
        var author = await TestDataFactory.CreateAuthorAsync(
            FirstNameGeorge, LastNameOrwell, YearOfBirthOrwell);

        // PatchAuthorDto.FirstName 带 MinLength(1) 约束，控制器先试应用补丁并校验 DTO。
        var patchResponse = await JsonPatchAsync(
            author.Id,
            JsonPatchOperation.Replace("/firstName", string.Empty));

        Assert.That(patchResponse.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        await patchResponse.AssertThatValidationErrorsContain("FirstName");

        // 非法补丁值被拒绝后不应写回，原 FirstName 及其他字段都必须保持不变。
        await AssertAuthorExistsInTheDatabase(
            author.Id, FirstNameGeorge, LastNameOrwell, YearOfBirthOrwell);
    }

    /// <summary>
    /// 创建作者后发送 replace /nonExistentProperty 的 JSON Patch；
    /// 期望 400 Bad Request，并通过 GET 确认作者未被修改，
    /// 验证不存在于 PatchAuthorDto 的补丁路径会被拒绝。
    /// </summary>
    [Test]
    public async Task Patch_ShouldReturnBadRequest_WhenPathDoesNotExist()
    {
        var author = await TestDataFactory.CreateAuthorAsync(
            FirstNameGeorge, LastNameOrwell, YearOfBirthOrwell);

        // PatchAuthorDto 只有 FirstName、LastName、YearOfBirth，未知路径无法应用。
        var patchResponse = await JsonPatchAsync(
            author.Id,
            JsonPatchOperation.Replace("/nonExistentProperty", "value"));

        Assert.That(patchResponse.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));

        // 断言只检查 400 状态，再用 GET 确认失败的补丁没有改变原记录。
        await AssertAuthorExistsInTheDatabase(
            author.Id, FirstNameGeorge, LastNameOrwell, YearOfBirthOrwell);
    }

    /// <summary>
    /// 先创建一个没有关联图书的默认作者，再 DELETE /api/authors/{id}；
    /// 期望 204 No Content，随后 GET 同一 Id 返回 404 Not Found，
    /// 确认作者已被删除且删除成功响应不含正文。
    /// </summary>
    [Test]
    public async Task Delete_ShouldReturnNoContent_AndRemoveAuthor()
    {
        var author = await TestDataFactory.CreateAuthorAsync();

        // 该作者没有关联图书，不存在删除冲突，允许直接移除。
        var deleteResponse = await DeleteAsync(author.Id);
        Assert.That(deleteResponse.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));

        // 删除后通过详情端点确认记录已不存在，避免只验证响应状态。
        var getResponse = await GetByIdAsync(author.Id);
        Assert.That(getResponse.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    /// <summary>
    /// 对不存在的作者 Id 99 发送 DELETE /api/authors/99；
    /// 期望 404 Not Found，且 ProblemDetails.Detail 包含 99。
    /// </summary>
    [Test]
    public async Task Delete_ShouldReturnNotFound_WhenNoAuthorWithTheGivenIdExists()
    {
        // 目标作者不存在时，删除端点应在执行移除前返回 NotFound。
        var deleteResponse = await DeleteAsync(NonExistentAuthorId);

        Assert.That(deleteResponse.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        await deleteResponse.AssertThatProblemDetailsContain(
            NonExistentAuthorId.ToString());
    }

    /// <summary>
    /// 创建作者 George Orwell（1903）并关联一本图书，再尝试删除该作者；
    /// 期望 409 Conflict，ProblemDetails.Detail 包含作者 Id，
    /// 并通过 GET 确认作者及原始数据仍然存在，验证有关联图书时的引用保护。
    /// </summary>
    [Test]
    public async Task Delete_ShouldReturnConflict_WhenAuthorHasBooks()
    {
        var author = await TestDataFactory.CreateAuthorAsync(
            FirstNameGeorge, LastNameOrwell, YearOfBirthOrwell);
        // 绑定一本图书到作者，制造存在关联子记录的删除冲突场景。
        await TestDataFactory.CreateBookAsync([author.Id]);

        // 作者仍有著作关联，删除应被服务层拒绝而不是级联移除。
        var deleteResponse = await DeleteAsync(author.Id);

        Assert.That(deleteResponse.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
        await deleteResponse.AssertThatProblemDetailsContain(author.Id.ToString());

        // 冲突响应后重新 GET，确认作者记录未被删除且字段保持原值。
        await AssertAuthorExistsInTheDatabase(
            author.Id, FirstNameGeorge, LastNameOrwell, YearOfBirthOrwell);
    }

    /// <summary>
    /// 通过 GET /api/authors/{id} 重新读取作者，断言返回 200 OK 且正文非空，
    /// 并逐项核对 FirstName、LastName 和可空 YearOfBirth；虽以数据库断言命名，
    /// 实际通过 API 验证持久化结果。
    /// </summary>
    private async Task AssertAuthorExistsInTheDatabase(
        int id, string firstName, string lastName, int? yearOfBirth)
    {
        // 通过公开详情端点确认持久化状态，同时校验可空出生年份的精确值。
        var getAuthorResponse = await GetByIdAsync(id);
        Assert.That(getAuthorResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var authorFromGetResponse =
            await getAuthorResponse.ReadPayloadAsync<ReadAuthorDetailDto>();
        Assert.That(authorFromGetResponse, Is.Not.Null);
        Assert.That(authorFromGetResponse.FirstName, Is.EqualTo(firstName));
        Assert.That(authorFromGetResponse.LastName, Is.EqualTo(lastName));
        Assert.That(authorFromGetResponse.YearOfBirth, Is.EqualTo(yearOfBirth));
    }
}
