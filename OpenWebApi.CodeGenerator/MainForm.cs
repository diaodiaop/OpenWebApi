using Microsoft.Data.SqlClient;
using OpenWebApi.CodeGenerator.Database;
using OpenWebApi.CodeGenerator.Generator;

namespace OpenWebApi.CodeGenerator;

public sealed class MainForm : Form
{
    private readonly TextBox _connectionString = new()
    {
        Dock = DockStyle.Fill,
        Text = "Server=localhost;Database=master;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true"
    };
    private readonly ComboBox _database = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 260 };
    private readonly CheckedListBox _tables = new() { Dock = DockStyle.Fill, CheckOnClick = true };
    private readonly TextBox _output = new()
    {
        Dock = DockStyle.Fill,
        Text = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "OpenWebApiGenerated")
    };
    private readonly Button _loadDatabases = new() { Text = "读取数据库", AutoSize = true };
    private readonly Button _loadTables = new() { Text = "读取数据表", AutoSize = true };
    private readonly Button _browse = new() { Text = "选择目录...", AutoSize = true };
    private readonly Button _generate = new() { Text = "生成代码", AutoSize = true };
    private readonly Label _status = new() { AutoSize = true, Text = "请填写 SQL Server 连接字符串。" };

    private readonly SqlServerSchemaReader _reader = new();
    private readonly CSharpCodeGenerator _generator = new();
    private List<DatabaseTable> _loadedTables = new();

    public MainForm()
    {
        Text = "OpenWebApi 数据库代码生成器";
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(820, 620);
        Size = new Size(980, 720);
        Font = new Font("Microsoft YaHei UI", 9F);

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(12),
            ColumnCount = 2,
            RowCount = 6
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 110));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        Controls.Add(root);

        root.Controls.Add(new Label { Text = "连接字符串", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 0);
        root.Controls.Add(_connectionString, 1, 0);

        var dbPanel = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false };
        dbPanel.Controls.Add(_loadDatabases);
        dbPanel.Controls.Add(new Label { Text = "数据库：", AutoSize = true, Margin = new Padding(16, 8, 4, 0) });
        dbPanel.Controls.Add(_database);
        dbPanel.Controls.Add(_loadTables);
        root.Controls.Add(new Label { Text = "数据库选择", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 1);
        root.Controls.Add(dbPanel, 1, 1);

        root.Controls.Add(new Label { Text = "选择数据表", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 2);
        root.Controls.Add(new Label { Text = "勾选需要生成 CRUD 的表（仅支持单主键表）", AutoSize = true, Anchor = AnchorStyles.Left }, 1, 2);
        root.Controls.Add(_tables, 0, 3);
        root.SetColumnSpan(_tables, 2);

        root.Controls.Add(new Label { Text = "输出目录", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 4);
        var outputPanel = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2 };
        outputPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        outputPanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        outputPanel.Controls.Add(_output, 0, 0);
        outputPanel.Controls.Add(_browse, 1, 0);
        root.Controls.Add(outputPanel, 1, 4);

        var bottom = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false };
        bottom.Controls.Add(_generate);
        bottom.Controls.Add(_status);
        root.Controls.Add(bottom, 0, 5);
        root.SetColumnSpan(bottom, 2);

        _loadDatabases.Click += async (_, _) => await LoadDatabasesAsync();
        _loadTables.Click += async (_, _) => await LoadTablesAsync();
        _browse.Click += (_, _) => BrowseOutput();
        _generate.Click += (_, _) => Generate();
        _database.SelectedIndexChanged += (_, _) => _tables.Items.Clear();
    }

    private async Task LoadDatabasesAsync()
    {
        try
        {
            SetBusy(true, "正在读取数据库...");
            var names = await _reader.GetDatabasesAsync(_connectionString.Text.Trim());
            _database.Items.Clear();
            foreach (var name in names) _database.Items.Add(name);
            if (_database.Items.Count > 0) _database.SelectedIndex = 0;
            _status.Text = $"读取到 {names.Count} 个数据库。";
        }
        catch (Exception ex)
        {
            ShowError(ex);
        }
        finally
        {
            SetBusy(false);
        }
    }

    private async Task LoadTablesAsync()
    {
        if (_database.SelectedItem == null)
        {
            MessageBox.Show("请先读取并选择数据库。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        try
        {
            SetBusy(true, "正在读取数据表...");
            var builder = new SqlConnectionStringBuilder(_connectionString.Text.Trim())
            {
                InitialCatalog = _database.SelectedItem.ToString()
            };
            _loadedTables = await _reader.GetTablesAsync(builder.ConnectionString);
            _tables.Items.Clear();
            foreach (var table in _loadedTables)
                _tables.Items.Add($"{table.Schema}.{table.Name}", false);
            _status.Text = $"读取到 {_loadedTables.Count} 张表。";
        }
        catch (Exception ex)
        {
            ShowError(ex);
        }
        finally
        {
            SetBusy(false);
        }
    }

    private void BrowseOutput()
    {
        using var dialog = new FolderBrowserDialog
        {
            Description = "选择生成代码的输出目录",
            SelectedPath = Directory.Exists(_output.Text) ? _output.Text : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            ShowNewFolderButton = true
        };
        if (dialog.ShowDialog(this) == DialogResult.OK)
            _output.Text = dialog.SelectedPath;
    }

    private void Generate()
    {
        var selected = _tables.CheckedIndices.Cast<int>().Select(i => _loadedTables[i]).ToList();
        if (selected.Count == 0)
        {
            MessageBox.Show("请至少勾选一张数据表。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        try
        {
            var output = _output.Text.Trim();
            if (string.IsNullOrWhiteSpace(output))
                throw new InvalidOperationException("请设置代码输出目录。");

            Directory.CreateDirectory(output);
            var success = new List<string>();
            var skipped = new List<string>();

            foreach (var table in selected)
            {
                try
                {
                    _generator.Generate(table, output);
                    success.Add(table.Schema + "." + table.Name);
                }
                catch (Exception ex)
                {
                    skipped.Add(table.Schema + "." + table.Name + "：" + ex.Message);
                }
            }

            var message = $"成功生成 {success.Count} 张表的代码。\r\n输出目录：{output}";
            if (skipped.Count > 0)
                message += "\r\n\r\n未生成：\r\n" + string.Join("\r\n", skipped);
            _status.Text = $"生成完成：成功 {success.Count} 张，跳过 {skipped.Count} 张。";
            MessageBox.Show(message, "生成结果", MessageBoxButtons.OK, skipped.Count == 0 ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
        }
        catch (Exception ex)
        {
            ShowError(ex);
        }
    }

    private void SetBusy(bool busy, string? message = null)
    {
        _loadDatabases.Enabled = !busy;
        _loadTables.Enabled = !busy;
        _generate.Enabled = !busy;
        Cursor = busy ? Cursors.WaitCursor : Cursors.Default;
        if (message != null) _status.Text = message;
    }

    private void ShowError(Exception ex)
    {
        _status.Text = "操作失败。";
        MessageBox.Show(ex.Message, "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
    }
}
