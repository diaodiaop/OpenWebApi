using Microsoft.Data.SqlClient;

namespace OpenWebApi.CodeGenerator.Database;

public sealed class SqlServerSchemaReader
{
    public async Task<List<string>> GetDatabasesAsync(string connectionString)
    {
        var builder = new SqlConnectionStringBuilder(connectionString)
        {
            InitialCatalog = "master"
        };

        const string sql = @"
SELECT name
FROM sys.databases
WHERE database_id > 4 AND state = 0
ORDER BY name;";

        var result = new List<string>();
        await using var connection = new SqlConnection(builder.ConnectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(sql, connection);
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
            result.Add(reader.GetString(0));

        return result;
    }

    public async Task<List<DatabaseTable>> GetTablesAsync(string connectionString)
    {
        const string sql = @"
SELECT
    s.name AS SchemaName,
    t.name AS TableName,
    c.name AS ColumnName,
    ty.name AS SqlType,
    c.max_length AS MaxLength,
    c.precision AS [Precision],
    c.scale AS Scale,
    c.is_nullable AS IsNullable,
    c.is_identity AS IsIdentity,
    c.is_computed AS IsComputed,
    CASE WHEN pk.column_id IS NULL THEN 0 ELSE 1 END AS IsPrimaryKey,
    ISNULL(pk.key_ordinal, 0) AS PrimaryKeyOrdinal
FROM sys.tables t
INNER JOIN sys.schemas s ON s.schema_id = t.schema_id
INNER JOIN sys.columns c ON c.object_id = t.object_id
INNER JOIN sys.types ty ON ty.user_type_id = c.user_type_id
LEFT JOIN
(
    SELECT ic.object_id, ic.column_id, ic.key_ordinal
    FROM sys.indexes i
    INNER JOIN sys.index_columns ic
        ON ic.object_id = i.object_id AND ic.index_id = i.index_id
    WHERE i.is_primary_key = 1
) pk ON pk.object_id = c.object_id AND pk.column_id = c.column_id
WHERE t.is_ms_shipped = 0
ORDER BY s.name, t.name, c.column_id;";

        var tables = new Dictionary<string, DatabaseTable>(StringComparer.OrdinalIgnoreCase);
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(sql, connection);
        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            var schema = reader.GetString(0);
            var tableName = reader.GetString(1);
            var key = schema + "." + tableName;

            if (!tables.TryGetValue(key, out var table))
            {
                table = new DatabaseTable { Schema = schema, Name = tableName };
                tables.Add(key, table);
            }

            table.Columns.Add(new DatabaseColumn
            {
                Name = reader.GetString(2),
                SqlType = reader.GetString(3),
                MaxLength = reader.GetInt16(4),
                Precision = reader.GetByte(5),
                Scale = reader.GetByte(6),
                IsNullable = reader.GetBoolean(7),
                IsIdentity = reader.GetBoolean(8),
                IsComputed = reader.GetBoolean(9),
                IsPrimaryKey = reader.GetInt32(10) == 1,
                PrimaryKeyOrdinal = Convert.ToInt32(reader.GetValue(11))
            });
        }

        return tables.Values.OrderBy(x => x.Schema).ThenBy(x => x.Name).ToList();
    }
}
