using System.Globalization;
using System.Linq.Expressions;
using System.Reflection;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace OpenWebApi.Common;

/// <summary>通用分页、过滤和排序请求。</summary>
public class QueryRequest
{
    public int Page { get; set; } = 1;
    public int Size { get; set; } = 10;
    public List<QueryFilter> Filters { get; set; } = new();
    public List<QueryOrder> Orders { get; set; } = new();
}

public sealed class QueryFilter
{
    public string Name { get; set; } = string.Empty;
    public string Operator { get; set; } = "=";
    public JsonElement Value { get; set; }
}

public sealed class QueryOrder
{
    public string Key { get; set; } = string.Empty;
    /// <summary>asc 或 desc，忽略大小写。</summary>
    public string Value { get; set; } = "asc";
}

/// <summary>基于表达式树构建可由 EF Core 翻译为 SQL 的动态查询。</summary>
public static class QueryableExtensions
{
    private static readonly MethodInfo ContainsMethod = typeof(string).GetMethod(nameof(string.Contains), new[] { typeof(string) })!;

    public static IQueryable<T> ApplyFilters<T>(this IQueryable<T> source, IEnumerable<QueryFilter>? filters)
    {
        if (filters == null) return source;
        var parameter = Expression.Parameter(typeof(T), "x");
        Expression? body = null;

        foreach (var filter in filters)
        {
            if (filter == null || string.IsNullOrWhiteSpace(filter.Name)) continue;
            var property = FindProperty(typeof(T), filter.Name);
            if (property == null) throw new ArgumentException($"不支持的查询字段：{filter.Name}");

            var member = Expression.Property(parameter, property);
            var underlying = Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;
            var op = (filter.Operator ?? "=").Trim().ToLowerInvariant();
            Expression condition;

            if (op == "in")
            {
                if (filter.Value.ValueKind != JsonValueKind.Array)
                    throw new ArgumentException($"字段 {filter.Name} 使用 in 时，value 必须是数组");
                var values = filter.Value.EnumerateArray().Select(v => ConvertValue(v, underlying)).ToArray();
                var array = Array.CreateInstance(underlying, values.Length);
                for (var i = 0; i < values.Length; i++) array.SetValue(values[i], i);
                var contains = Expression.Call(typeof(Enumerable), nameof(Enumerable.Contains), new[] { underlying },
                    Expression.Constant(array, underlying.MakeArrayType()), Nullable.GetUnderlyingType(property.PropertyType) != null ? Expression.Property(member, "Value") : member);
                condition = Nullable.GetUnderlyingType(property.PropertyType) != null
                    ? Expression.AndAlso(Expression.Property(member, "HasValue"), contains)
                    : contains;
            }
            else
            {
                var value = filter.Value.ValueKind == JsonValueKind.Null ? null : ConvertValue(filter.Value, underlying);
                if (value == null)
                {
                    if (property.PropertyType.IsValueType && Nullable.GetUnderlyingType(property.PropertyType) == null)
                        throw new ArgumentException($"字段 {filter.Name} 不允许使用 null");
                    if (op != "=" && op != "!=") throw new ArgumentException($"字段 {filter.Name} 不支持对 null 使用 {op}");
                    condition = op == "="
                        ? Expression.Equal(member, Expression.Constant(null, property.PropertyType))
                        : Expression.NotEqual(member, Expression.Constant(null, property.PropertyType));
                }
                else
                {
                    Expression left = member;
                    if (Nullable.GetUnderlyingType(property.PropertyType) != null)
                        left = Expression.Property(member, "Value");
                    var right = Expression.Constant(value, underlying);
                    condition = op switch
                    {
                        "=" or "==" => Expression.Equal(left, right),
                        "!=" or "<>" => Expression.NotEqual(left, right),
                        ">" => Expression.GreaterThan(left, right),
                        ">=" => Expression.GreaterThanOrEqual(left, right),
                        "<" => Expression.LessThan(left, right),
                        "<=" => Expression.LessThanOrEqual(left, right),
                        "like" when underlying == typeof(string) => Expression.Call(left, ContainsMethod, right),
                        "like" => throw new ArgumentException($"字段 {filter.Name} 不是字符串，不能使用 like"),
                        _ => throw new ArgumentException($"不支持的查询操作符：{filter.Operator}")
                    };
                    if (Nullable.GetUnderlyingType(property.PropertyType) != null)
                        condition = Expression.AndAlso(Expression.Property(member, "HasValue"), condition);
                }
            }
            body = body == null ? condition : Expression.AndAlso(body, condition);
        }

        return body == null ? source : source.Where(Expression.Lambda<Func<T, bool>>(body, parameter));
    }

    public static IQueryable<T> ApplyOrders<T>(this IQueryable<T> source, IEnumerable<QueryOrder>? orders)
    {
        if (orders == null) return source;
        var parameter = Expression.Parameter(typeof(T), "x");
        var first = true;
        foreach (var order in orders)
        {
            if (order == null || string.IsNullOrWhiteSpace(order.Key)) continue;
            var property = FindProperty(typeof(T), order.Key);
            if (property == null) throw new ArgumentException($"不支持的排序字段：{order.Key}");
            var direction = (order.Value ?? "asc").Trim().ToLowerInvariant();
            if (direction != "asc" && direction != "desc")
                throw new ArgumentException($"不支持的排序方向：{order.Value}");
            var selector = Expression.Lambda(Expression.Property(parameter, property), parameter);
            var method = first
                ? (direction == "desc" ? nameof(Queryable.OrderByDescending) : nameof(Queryable.OrderBy))
                : (direction == "desc" ? nameof(Queryable.ThenByDescending) : nameof(Queryable.ThenBy));
            var call = Expression.Call(typeof(Queryable), method,
                new[] { typeof(T), property.PropertyType }, source.Expression, Expression.Quote(selector));
            source = source.Provider.CreateQuery<T>(call);
            first = false;
        }
        return source;
    }

    private static PropertyInfo? FindProperty(Type type, string name) =>
        type.GetProperties(BindingFlags.Instance | BindingFlags.Public)
            .FirstOrDefault(p => p.CanRead && p.GetIndexParameters().Length == 0 &&
                string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));

    private static object ConvertValue(JsonElement element, Type targetType)
    {
        var raw = element.ValueKind switch
        {
            JsonValueKind.String => element.GetString()!,
            JsonValueKind.True => "true",
            JsonValueKind.False => "false",
            JsonValueKind.Number => element.GetRawText(),
            _ => element.ToString()
        };
        if (targetType == typeof(string)) return raw;
        if (targetType == typeof(Guid)) return Guid.Parse(raw);
        if (targetType == typeof(DateTime)) return DateTime.Parse(raw, CultureInfo.InvariantCulture);
        if (targetType == typeof(DateTimeOffset)) return DateTimeOffset.Parse(raw, CultureInfo.InvariantCulture);
        if (targetType.IsEnum) return Enum.Parse(targetType, raw, true);
        return Convert.ChangeType(raw, targetType, CultureInfo.InvariantCulture);
    }
}


/// <summary>通用动态查询入口：统一处理过滤、排序、分页和总数。</summary>
public static class QueryHelper
{
    public static async Task<ApiResponse<PageData<T>>> QueryAsync<T>(
        IQueryable<T> query,
        QueryRequest request)
    {
        if (request == null) throw new ArgumentNullException(nameof(request));

        query = query
            .ApplyFilters(request.Filters)
            .ApplyOrders(request.Orders);

        var total = await query.CountAsync();

        var page = Math.Max(1, request.Page);
        var size = Math.Clamp(request.Size, 1, 200);
        var items = await query
            .Skip((page - 1) * size)
            .Take(size)
            .ToListAsync();

        return ApiResponse<PageData<T>>.Ok(new PageData<T>
        {
            Items = items,
            Total = total,
            PageIndex = page,
            PageSize = size
        });
    }
}
