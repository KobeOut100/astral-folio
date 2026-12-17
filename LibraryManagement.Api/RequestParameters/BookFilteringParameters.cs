using Microsoft.AspNetCore.Mvc;

namespace LibraryManagement.Api.RequestParameters;

// 所有过滤条件都是可空类型，用 null 区分“未提供参数”和具体的过滤值；过滤逻辑在查询扩展中集中实现。
/// <summary>
/// 图书列表查询的过滤参数，从查询字符串绑定，三个条件均为可选。
/// </summary>
/// <remarks>
/// 每个非 <c>null</c> 字段会在 <c>BookQueryableExtensions.ApplyFiltering</c> 中追加一个过滤条件，
/// 多个条件之间为逻辑与（AND）关系；字段为 <c>null</c> 表示不按该字段过滤。
/// 该类型没有 DataAnnotations 或 FluentValidation 校验；查询字符串中的值类型无法解析时由控制器的
/// <c>[ApiController]</c> 模型验证返回 400。
/// </remarks>
public record BookFilteringParameters(
     /// <summary>
     /// 书名关键字过滤条件，对应查询参数 <c>title</c>；为 <c>null</c> 时不按书名过滤。
     /// </summary>
     /// <remarks>
     /// 非 <c>null</c> 时由 <c>BookQueryableExtensions</c> 以 <c>book.Title.Contains(title)</c> 在数据库端做子串匹配，
     /// 空字符串会匹配所有书名非空的书；该参数没有长度或格式校验。
     /// </remarks>
     [property: FromQuery(Name = "title")] string? Title,
     /// <summary>
     /// 所属分类主键过滤条件，对应查询参数 <c>categoryId</c>；为 <c>null</c> 时不按分类过滤。
     /// </summary>
     /// <remarks>
     /// 非 <c>null</c> 时要求 <c>Book.CategoryId</c> 精确相等；没有范围或存在性校验，不存在的分类会得到空结果。
     /// </remarks>
     [property: FromQuery(Name = "categoryId")] int? CategoryId,
     /// <summary>
     /// 作者主键过滤条件，对应查询参数 <c>authorId</c>；为 <c>null</c> 时不按作者过滤。
     /// </summary>
     /// <remarks>
     /// 非 <c>null</c> 时通过 <c>book.Authors.Any(author =&gt; author.Id == authorId)</c> 匹配包含该任意一位作者的图书；
     /// 没有范围或存在性校验，不存在的作者会得到空结果，且不会因图书有多位作者产生重复行。
     /// </remarks>
     [property: FromQuery(Name = "authorId")] int? AuthorId);
