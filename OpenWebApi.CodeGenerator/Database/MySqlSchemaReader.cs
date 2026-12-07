using MySqlConnector;

namespace OpenWebApi.CodeGenerator.Database;

public sealed class MySqlSchemaReader
{
    public async Task<List<string>> GetDatabasesAsync(string connectionString)
    {
        var builder = new MySqlConnectionStringBuilder(connectionString);
        builder.Database = string.Empty;

        const string sql = @"
SELECT SCHEMA_NAME
FROM INFORMATION_SCHEMA.SCHEMATA
WHERE SCHEMA_NAME NOT IN ('information_schema', 'mysql', 'performance_schema', 'sys')
ORDER BY SCHEMA_NAME;";

        var result = new List<string>();
        await using var connection = new MySqlConnection(builder.ConnectionString);
        await connection.OpenAsync();
        await using var command = new MySqlCommand(sql, connection);
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
            result.Add(reader.GetString(0));
        return result;
    }

    public async Task<List<DatabaseTable>> GetTablesAsync(string connectionString, string database)
    {
        const string sql = @"
SELECT
    TABLE_SCHEMA,
    TABLE_NAME,
    COLUMN_NAME,
    DATA_TYPE,
    COALESCE(CHARACTER_MAXIMUM_LENGTH, 0),
    COALESCE(NUMERIC_PRECISION, 0),
    COALESCE(NUMERIC_SCALE, 0),
    IS_NULLABLE,
    EXTRA,
    GENERATION_EXPRESSION,
    COLUMN_KEY
FROM INFORMATION_SCHEMA.COLUMNS
WHERE TABLE_SCHEMA = @database
ORDER BY TABLE_NAME, ORDINAL_POSITION;";

        var tables = new Dictionary<string, DatabaseTable>(StringComparer.OrdinalIgnoreCase);
        await using var connection = new MySqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new MySqlCommand(sql, connection);
        command.Parameters.AddWithValue("@database", database);
        await using var reader = await command.ExecuteReaderAsync();

        var keyOrdinals = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        while (await reader.ReadAsync())
        {
            var schema = reader.GetString(0);
            var tableName = reader.GetString(1);
            var key = schema + "." + tableName;
            if (!tables.TryGetValue(key, out var table))
            {
                table = new DatabaseTable { DatabaseType = "MySql", Schema = schema, Name = tableName };
                tables.Add(key, table);
            }

            var columnName = reader.GetString(2);
            var dataType = reader.GetString(3);
            var isPrimaryKey = reader.GetString(10).Equals("PRI", StringComparison.OrdinalIgnoreCase);
            var ordinal = 0;
            if (isPrimaryKey)
            {
                keyOrdinals.TryGetValue(key, out ordinal);
                ordinal++;
                keyOrdinals[key] = ordinal;
            }

            table.Columns.Add(new DatabaseColumn
            {
                DatabaseType = "MySql",
                Name = columnName,
                SqlType = dataType,
                MaxLength = Convert.ToInt32(reader.GetValue(4)),
                Precision = Convert.ToByte(reader.GetValue(5)),
                Scale = Convert.ToByte(reader.GetValue(6)),
                IsNullable = reader.GetString(7).Equals("YES", StringComparison.OrdinalIgnoreCase),
                IsIdentity = reader.GetString(8).Contains("auto_increment", StringComparison.OrdinalIgnoreCase),
                IsComputed = !string.IsNullOrWhiteSpace(Convert.ToString(reader.GetValue(9))),
                IsPrimaryKey = isPrimaryKey,
                PrimaryKeyOrdinal = ordinal
            });
        }

        return tables.Values.OrderBy(x => x.Schema).ThenBy(x => x.Name).ToList();
    }
}
