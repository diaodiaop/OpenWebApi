namespace OpenWebApi.CodeGenerator.Database;

public sealed class DatabaseTable
{
    public string DatabaseType { get; set; } = "SqlServer";
    public string Schema { get; set; } = "dbo";
    public string Name { get; set; } = string.Empty;
    public List<DatabaseColumn> Columns { get; set; } = new();
}

public sealed class DatabaseColumn
{
    public string DatabaseType { get; set; } = "SqlServer";
    public string Name { get; set; } = string.Empty;
    public string SqlType { get; set; } = string.Empty;
    public int MaxLength { get; set; }
    public byte Precision { get; set; }
    public byte Scale { get; set; }
    public bool IsNullable { get; set; }
    public bool IsIdentity { get; set; }
    public bool IsComputed { get; set; }
    public bool IsPrimaryKey { get; set; }
    public int PrimaryKeyOrdinal { get; set; }
}
