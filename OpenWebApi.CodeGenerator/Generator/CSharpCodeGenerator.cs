using System.Text;
using OpenWebApi.CodeGenerator.Database;

namespace OpenWebApi.CodeGenerator.Generator;

public sealed class CSharpCodeGenerator
{
    public void Generate(DatabaseTable table, string outputDirectory)
    {
        var entityName = table.DatabaseType.Equals("MySql", StringComparison.OrdinalIgnoreCase) ||
            table.Schema.Equals("dbo", StringComparison.OrdinalIgnoreCase)
            ? ToIdentifier(table.Name)
            : ToIdentifier(table.Schema + "_" + table.Name);
        var columns = table.Columns;
        var propertyNames = columns.Select(x => ToIdentifier(x.Name)).ToList();
        if (propertyNames.Distinct(StringComparer.Ordinal).Count() != propertyNames.Count)
            throw new InvalidOperationException($"表 {table.Schema}.{table.Name} 存在转换为 C# 属性名后重名的字段，请手动处理。");
        var keys = columns.Where(x => x.IsPrimaryKey).OrderBy(x => x.PrimaryKeyOrdinal).ToList();

        if (keys.Count != 1)
            throw new InvalidOperationException($"表 {table.Schema}.{table.Name} 必须具有且仅具有一个主键，当前主键数量：{keys.Count}。");

        var key = keys[0];
        if (IsUnsupportedKey(key))
            throw new InvalidOperationException($"表 {table.Schema}.{table.Name} 的主键类型 {key.SqlType} 暂不支持生成 CRUD。");

        var writable = columns.Where(x => !x.IsIdentity && !x.IsComputed && !IsRowVersion(x)).ToList();
        var updateColumns = writable.Where(x => !x.IsPrimaryKey).ToList();
        var createColumns = writable.Where(x => !x.IsPrimaryKey || !x.IsIdentity).ToList();
        var searchable = columns.FirstOrDefault(x => IsStringType(x));

        var model = BuildModel(table, entityName);
        var dto = BuildDtos(entityName, createColumns, updateColumns, key, searchable != null);
        var controller = BuildController(table, entityName, key, createColumns, updateColumns, searchable);

        Write(Path.Combine(outputDirectory, "Models", entityName + ".cs"), model);
        Write(Path.Combine(outputDirectory, "Dtos", entityName + "Dtos.cs"), dto);
        Write(Path.Combine(outputDirectory, "Controllers", entityName + "Controller.cs"), controller);
    }

    private static string BuildModel(DatabaseTable table, string entityName)
    {
        var sb = new StringBuilder();
        sb.AppendLine("using System.ComponentModel.DataAnnotations;");
        sb.AppendLine("using System.ComponentModel.DataAnnotations.Schema;");
        sb.AppendLine();
        sb.AppendLine("namespace OpenWebApi.Models;");
        sb.AppendLine();
        if (table.DatabaseType.Equals("MySql", StringComparison.OrdinalIgnoreCase))
            sb.AppendLine($"[Table({Literal(table.Name)})]");
        else
            sb.AppendLine($"[Table({Literal(table.Name)}, Schema = {Literal(table.Schema)})]");
        sb.AppendLine($"public sealed class {entityName}");
        sb.AppendLine("{");

        foreach (var column in table.Columns)
        {
            var property = ToIdentifier(column.Name);
            if (column.IsPrimaryKey) sb.AppendLine("    [Key]");
            if (column.IsIdentity) sb.AppendLine("    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]");
            else if (column.IsComputed) sb.AppendLine("    [DatabaseGenerated(DatabaseGeneratedOption.Computed)]");
            if (IsRowVersion(column)) sb.AppendLine("    [Timestamp]");
            if (!column.IsNullable && IsStringType(column)) sb.AppendLine("    [Required]");
            var length = GetStringLength(column);
            if (length.HasValue) sb.AppendLine($"    [StringLength({length.Value})]");
            var columnArguments = new List<string>();
            if (column.Name != property.TrimStart('@')) columnArguments.Add(Literal(column.Name));
            if (IsDecimalType(column.SqlType))
                columnArguments.Add($"TypeName = {Literal($"{column.SqlType}({column.Precision},{column.Scale})")}");
            if (columnArguments.Count > 0)
                sb.AppendLine($"    [Column({string.Join(", ", columnArguments)})]");

            var type = GetCSharpType(column);
            var nullableSuffix = column.IsNullable ? "?" : string.Empty;
            var initializer = !column.IsNullable && type == "string" ? " = string.Empty;"
                : !column.IsNullable && type == "byte[]" ? " = Array.Empty<byte>();"
                : string.Empty;
            sb.AppendLine($"    public {type}{nullableSuffix} {property} {{ get; set; }}{initializer}");
            sb.AppendLine();
        }

        sb.AppendLine("}");
        return sb.ToString();
    }

    private static string BuildDtos(string entityName, List<DatabaseColumn> createColumns,
        List<DatabaseColumn> updateColumns, DatabaseColumn key, bool hasKeyword)
    {
        var sb = new StringBuilder();
        sb.AppendLine("using System.ComponentModel.DataAnnotations;");
        sb.AppendLine();
        sb.AppendLine("namespace OpenWebApi.Dtos;");
        sb.AppendLine();
        BuildRequestClass(sb, entityName + "CreateRequest", createColumns);
        BuildRequestClass(sb, entityName + "UpdateRequest", new[] { key }.Concat(updateColumns).ToList());
        sb.AppendLine($"public sealed class {entityName}ListRequest");
        sb.AppendLine("{");
        if (hasKeyword) sb.AppendLine("    public string? Keyword { get; set; }");
        sb.AppendLine("    [Range(1, int.MaxValue)]");
        sb.AppendLine("    public int PageIndex { get; set; } = 1;");
        sb.AppendLine("    [Range(1, 200)]");
        sb.AppendLine("    public int PageSize { get; set; } = 20;");
        sb.AppendLine("}");
        return sb.ToString();
    }

    private static void BuildRequestClass(StringBuilder sb, string className, List<DatabaseColumn> columns)
    {
        sb.AppendLine($"public sealed class {className}");
        sb.AppendLine("{");
        foreach (var column in columns)
        {
            var name = ToIdentifier(column.Name);
            if (!column.IsNullable && IsStringType(column.SqlType)) sb.AppendLine("    [Required]");
            var length = GetStringLength(column);
            if (length.HasValue) sb.AppendLine($"    [StringLength({length.Value})]");
            var type = GetCSharpType(column);
            var nullable = column.IsNullable ? "?" : string.Empty;
            var initializer = !column.IsNullable && type == "string" ? " = string.Empty;"
                : !column.IsNullable && type == "byte[]" ? " = Array.Empty<byte>();"
                : string.Empty;
            sb.AppendLine($"    public {type}{nullable} {name} {{ get; set; }}{initializer}");
        }
        sb.AppendLine("}");
        sb.AppendLine();
    }

    private static string BuildController(DatabaseTable table, string entityName, DatabaseColumn key,
        List<DatabaseColumn> createColumns, List<DatabaseColumn> updateColumns, DatabaseColumn? searchable)
    {
        var sb = new StringBuilder();
        sb.AppendLine("using Microsoft.AspNetCore.Mvc;");
        sb.AppendLine("using Microsoft.EntityFrameworkCore;");
        sb.AppendLine("using OpenWebApi.Common;");
        sb.AppendLine("using OpenWebApi.Data;");
        sb.AppendLine("using OpenWebApi.Dtos;");
        sb.AppendLine("using OpenWebApi.Models;");
        sb.AppendLine();
        sb.AppendLine("namespace OpenWebApi.Controllers;");
        sb.AppendLine();
        sb.AppendLine("[ApiController]");
        sb.AppendLine("[Route(\"api/[controller]/[action]\")]");
        sb.AppendLine($"public sealed class {entityName}Controller : ControllerBase");
        sb.AppendLine("{");
        sb.AppendLine("    private readonly AppDbContext _db;");
        sb.AppendLine($"    public {entityName}Controller(AppDbContext db) => _db = db;");
        sb.AppendLine();
        sb.AppendLine($"    [HttpGet]");
        sb.AppendLine($"    public async Task<ApiResponse<PageData<{entityName}>>> GetList([FromQuery] {entityName}ListRequest request)");
        sb.AppendLine("    {");
        sb.AppendLine($"        var query = _db.Set<{entityName}>().AsNoTracking().AsQueryable();");
        if (searchable != null)
            sb.AppendLine($"        if (!string.IsNullOrWhiteSpace(request.Keyword)) query = query.Where(x => x.{ToIdentifier(searchable.Name)} != null && x.{ToIdentifier(searchable.Name)}.Contains(request.Keyword));");
        sb.AppendLine("        var total = await query.CountAsync();");
        sb.AppendLine("        var items = await query.Skip((request.PageIndex - 1) * request.PageSize).Take(request.PageSize).ToListAsync();");
        sb.AppendLine($"        return ApiResponse<PageData<{entityName}>>.Ok(new PageData<{entityName}> {{ Items = items, Total = total, PageIndex = request.PageIndex, PageSize = request.PageSize }});");
        sb.AppendLine("    }");
        sb.AppendLine();
        sb.AppendLine("    [HttpGet]");
        sb.AppendLine($"    public async Task<ApiResponse<{entityName}>> GetById([FromQuery] {GetCSharpType(key)} id)");
        sb.AppendLine("    {");
        sb.AppendLine($"        var item = await _db.Set<{entityName}>().AsNoTracking().FirstOrDefaultAsync(x => x.{ToIdentifier(key.Name)} == id);");
        sb.AppendLine("        return item == null ? ApiResponse<" + entityName + ">.Fail(\"数据不存在\") : ApiResponse<" + entityName + ">.Ok(item);");
        sb.AppendLine("    }");
        sb.AppendLine();
        sb.AppendLine("    [HttpPost]");
        sb.AppendLine($"    public async Task<ApiResponse<{GetCSharpType(key)}>> Create([FromBody] {entityName}CreateRequest request)");
        sb.AppendLine("    {");
        sb.AppendLine($"        var item = new {entityName}");
        sb.AppendLine("        {");
        foreach (var column in createColumns)
            sb.AppendLine($"            {ToIdentifier(column.Name)} = request.{ToIdentifier(column.Name)},");
        sb.AppendLine("        };");
        sb.AppendLine("        _db.Set<" + entityName + ">().Add(item);");
        sb.AppendLine("        await _db.SaveChangesAsync();");
        sb.AppendLine($"        return ApiResponse<{GetCSharpType(key)}>.Ok(item.{ToIdentifier(key.Name)}, \"新增成功\");");
        sb.AppendLine("    }");
        sb.AppendLine();
        sb.AppendLine("    [HttpPost]");
        sb.AppendLine($"    public async Task<ApiResponse<bool>> Update([FromBody] {entityName}UpdateRequest request)");
        sb.AppendLine("    {");
        sb.AppendLine($"        var item = await _db.Set<{entityName}>().FindAsync(request.{ToIdentifier(key.Name)});");
        sb.AppendLine("        if (item == null) return ApiResponse<bool>.Fail(\"数据不存在\");");
        foreach (var column in updateColumns)
            sb.AppendLine($"        item.{ToIdentifier(column.Name)} = request.{ToIdentifier(column.Name)};");
        sb.AppendLine("        await _db.SaveChangesAsync();");
        sb.AppendLine("        return ApiResponse<bool>.Ok(true, \"修改成功\");");
        sb.AppendLine("    }");
        sb.AppendLine();
        sb.AppendLine("    [HttpPost]");
        sb.AppendLine($"    public async Task<ApiResponse<bool>> Delete([FromQuery] {GetCSharpType(key)} id)");
        sb.AppendLine("    {");
        sb.AppendLine($"        var item = await _db.Set<{entityName}>().FindAsync(id);");
        sb.AppendLine("        if (item == null) return ApiResponse<bool>.Fail(\"数据不存在\");");
        sb.AppendLine($"        _db.Set<{entityName}>().Remove(item);");
        sb.AppendLine("        await _db.SaveChangesAsync();");
        sb.AppendLine("        return ApiResponse<bool>.Ok(true, \"删除成功\");");
        sb.AppendLine("    }");
        sb.AppendLine("}");
        return sb.ToString();
    }

    private static string GetCSharpType(DatabaseColumn c)
    {
        return c.SqlType.ToLowerInvariant() switch
        {
            "bigint" => "long", "int" or "integer" or "mediumint" => "int", "smallint" => "short", "tinyint" => "byte",
            "bit" or "bool" or "boolean" => "bool", "decimal" or "numeric" or "money" or "smallmoney" => "decimal",
            "float" => "double", "real" => "float", "date" or "datetime" or "datetime2" or "smalldatetime" => "DateTime",
            "timestamp" when c.DatabaseType.Equals("MySql", StringComparison.OrdinalIgnoreCase) => "DateTime",
            "timestamp" => "byte[]",
            "datetimeoffset" => "DateTimeOffset", "time" => "TimeSpan", "uniqueidentifier" => "Guid",
            "binary" or "varbinary" or "image" or "blob" or "tinyblob" or "mediumblob" or "longblob" or "rowversion" => "byte[]",
            "char" or "nchar" or "varchar" or "nvarchar" or "text" or "tinytext" or "mediumtext" or "longtext" or "ntext" or "xml" or "enum" or "set" or "json" => "string",
            _ => "string"
        };
    }

    private static bool IsValueType(DatabaseColumn column) => GetCSharpType(column) is
        "long" or "int" or "short" or "byte" or "bool" or "decimal" or "double" or "float" or "DateTime" or "DateTimeOffset" or "TimeSpan" or "Guid";

    private static bool IsStringType(DatabaseColumn column) => GetCSharpType(column) == "string";
    private static bool IsDecimalType(string sqlType) => sqlType.Equals("decimal", StringComparison.OrdinalIgnoreCase) || sqlType.Equals("numeric", StringComparison.OrdinalIgnoreCase);
    private static bool IsRowVersion(DatabaseColumn c) =>
        c.SqlType.Equals("rowversion", StringComparison.OrdinalIgnoreCase) ||
        (c.DatabaseType.Equals("SqlServer", StringComparison.OrdinalIgnoreCase) &&
         c.SqlType.Equals("timestamp", StringComparison.OrdinalIgnoreCase));
    private static bool IsUnsupportedKey(DatabaseColumn c) => c.IsNullable || (!IsValueType(c) && !IsStringType(c));

    private static int? GetStringLength(DatabaseColumn c)
    {
        if (!IsStringType(c) || c.MaxLength < 0) return null;
        if (c.MaxLength == 0) return null;
        return c.SqlType.StartsWith("n", StringComparison.OrdinalIgnoreCase) ? c.MaxLength / 2 : c.MaxLength;
    }

    private static string ToIdentifier(string value)
    {
        var builder = new StringBuilder();
        var upperNext = true;
        foreach (var ch in value)
        {
            if (!char.IsLetterOrDigit(ch))
            {
                upperNext = true;
                continue;
            }

            if (builder.Length == 0 && char.IsDigit(ch))
                builder.Append('_');

            builder.Append(upperNext ? char.ToUpperInvariant(ch) : ch);
            upperNext = false;
        }

        var name = builder.Length == 0 ? "Generated" : builder.ToString();
        var keywords = new HashSet<string>(StringComparer.Ordinal)
        {
            "class", "namespace", "public", "private", "string", "int", "long", "object", "event", "base", "this", "new", "return", "operator", "params", "ref", "out", "in", "is", "as", "default", "void"
        };
        return keywords.Contains(name) ? "@" + name : name;
    }

    private static string Literal(string value) => "\"" + value.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";

    private static void Write(string path, string content)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content, new UTF8Encoding(false));
    }
}
