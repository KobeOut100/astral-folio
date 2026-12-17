using Microsoft.AspNetCore.Mvc;

namespace LibraryManagement.Api.RequestParameters;

// 归一化放在属性 setter 中，使模型绑定后的实例在任何使用点都满足页码不小于 1、页大小在 1..50 范围内的约束。
/// <summary>
/// 分页查询参数，从查询字符串绑定 <c>pageNumber</c> 和 <c>pageSize</c>，并在属性设置器中完成归一化。
/// </summary>
/// <remarks>
/// 未提供参数时使用默认值：页码 1、每页 10 条。页码最小为 1 但没有上限；每页条数限制在 1 到 50 之间，
/// 小于 1 归一为 1，大于 50 钳制为 50。该类型没有 DataAnnotations 或 FluentValidation 校验；
/// 查询字符串无法解析为整数时，由控制器的 <c>[ApiController]</c> 模型验证返回 400。
/// </remarks>
public class PaginationParameters
{
    /// <summary>
    /// 页码的最小值，固定为 1。
    /// </summary>
    private const int MinimalPageNumber = 1;

    /// <summary>
    /// 未指定 <c>pageNumber</c> 时使用的默认页码，值为 1。
    /// </summary>
    public const int DefaultPageNumber = 1;

    /// <summary>
    /// 每页条数的最小值，固定为 1。
    /// </summary>
    private const int MinimalPageSize = 1;

    /// <summary>
    /// 每页条数的上限，固定为 50，用于避免一次请求读取过多记录。
    /// </summary>
    private const int MaximalPageSize = 50;

    /// <summary>
    /// 未指定 <c>pageSize</c> 时使用的默认每页条数，值为 10。
    /// </summary>
    public const int DefaultPageSize = 10;

    /// <summary>
    /// 页码属性的后备字段，初始值为 <see cref="DefaultPageNumber"/>。
    /// </summary>
    private int _pageNumber = DefaultPageNumber;

    // 页码没有上限钳制，只保证不小于 1；极大值参与 (PageNumber - 1) * PageSize 时可能发生整数溢出。
    /// <summary>
    /// 页码，对应查询参数 <c>pageNumber</c>，从 1 开始计数；小于 1 的值在写入时归一为 1。
    /// </summary>
    /// <remarks>
    /// getter 返回归一后的页码。setter 只做下界修正，不设置上限，因此极大的页码会保持原值；
    /// 分页时偏移量按 32 位整数计算，调用方应传入合理范围内的页码。该属性未声明验证特性。
    /// </remarks>
    [FromQuery(Name = "pageNumber")]
    public int PageNumber 
    {
        get => _pageNumber; 
        set => _pageNumber = value < MinimalPageNumber ? MinimalPageNumber : value; 
    }

    /// <summary>
    /// 每页条数属性的后备字段，初始值为 <see cref="DefaultPageSize"/>。
    /// </summary>
    private int _pageSize = DefaultPageSize;

    // 页大小既有下界 1 也有上限 50，超界值不会报错而是被静默修正，以保证分页读取量有界。
    /// <summary>
    /// 每页返回的最大记录数，对应查询参数 <c>pageSize</c>；取值范围限定在 1 到 50（含边界）。
    /// </summary>
    /// <remarks>
    /// getter 返回钳制后的页大小。setter 将小于 1 的值归一为 1，将大于 50 的值钳制为 50，其余值保持不变；
    /// 该属性未声明验证特性，最终值用于分页查询的 <c>Take</c> 和偏移量计算。
    /// </remarks>
    [FromQuery(Name = "pageSize")]
    public int PageSize
    {
        get => _pageSize;
        set => _pageSize = 
            value < MinimalPageSize ? MinimalPageSize : 
            value > MaximalPageSize ? MaximalPageSize : value;
    }
}
