# OpenWebApi

面向 AI 辅助开发的 ASP.NET Core Web API 脚手架。

## 解决方案项目

当前解决方案包含两个独立项目：

- `OpenWebApi`：ASP.NET Core Web API，负责实际接口运行。
- `OpenWebApi.CodeGenerator`：Windows Forms 数据库代码生成器，只在开发机运行，不参与 WebAPI 发布。

## 技术栈

- Visual Studio 2026
- .NET 10
- ASP.NET Core Web API（Controller）
- EF Core 10
- SQL Server
- OpenAPI

## 项目结构

```text
OpenWebApi.sln
├── OpenWebApi/                  # Web API
│   ├── Controllers/
│   │   └── ProductController.cs
│   ├── Models/
│   ├── Dtos/
│   ├── Data/
│   └── ...
├── Common/
│   └── ApiResponse.cs
├── Data/
│   └── AppDbContext.cs
├── Dtos/
│   └── ProductDtos.cs
├── Models/
│   └── Product.cs
├── Properties/
│   └── launchSettings.json
├── AI_RULES.md
├── appsettings.json
├── Program.cs
└── OpenWebApi.CodeGenerator/   # WinForms 代码生成器
    ├── Database/
    ├── Generator/
    ├── MainForm.cs
    └── OpenWebApi.CodeGenerator.csproj
```

## 运行前准备

1. 安装 .NET 10 SDK，并使用 Visual Studio 2026 打开 `OpenWebApi.csproj`。
2. 确保本机 SQL Server 服务已启动，并启用 Windows 身份验证。
3. 根据本机环境修改 `appsettings.json` 中的 `ConnectionStrings:DefaultConnection`。

默认连接字符串：

```text
Server=localhost;Database=OpenWebApiDb;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true
```

如果使用 SQL Server Express，可改为 `Server=localhost\\SQLEXPRESS;...`；如果使用 LocalDB，可改为 `Server=(localdb)\\MSSQLLocalDB;...`。

4. 按 F5 启动。开发环境首次启动时会通过 EF Core `EnsureCreated()` 自动创建数据库和 Products 表。
5. OpenAPI 文档地址：`https://localhost:7101/openapi/v1.json`（实际端口以启动输出为准）。

## WinForms 数据库代码生成器

使用 Visual Studio 2026 打开根目录的 `OpenWebApi.sln`。

1. 右键解决方案中的 `OpenWebApi.CodeGenerator`，选择“设为启动项目”。
2. 按 F5 启动 WinForms 生成器。
3. 输入 SQL Server 连接字符串，点击“读取数据库”。
4. 选择数据库，点击“读取数据表”，勾选需要生成的表。
5. 选择输出目录，点击“生成代码”。

默认输出到“我的文档/OpenWebApiGenerated”，目录结构如下：

```text
OpenWebApiGenerated/
├── Models/
│   └── Xxx.cs
├── Dtos/
│   └── XxxDtos.cs
└── Controllers/
    └── XxxController.cs
```

生成代码使用 `OpenWebApi.Models`、`OpenWebApi.Dtos`、`OpenWebApi.Controllers` 命名空间，并复用 WebAPI 中的 `AppDbContext`、`ApiResponse<T>` 和 `PageData<T>`。Controller 通过 `_db.Set<TEntity>()` 访问实体，因此新增表时不需要额外修改 `AppDbContext`。

目前生成器支持 SQL Server 常见字段类型、单列主键、Identity、自增字段、可空字段、字符串长度、decimal 精度、计算列和 rowversion。没有主键或复合主键的表会跳过并显示原因。生成后将三个目录中的文件手动复制到 WebAPI 对应目录，再编译项目。

注意：生成器是开发辅助工具，生成代码后仍应检查字段映射、业务校验、权限和删除策略；当前不自动生成外键导航属性，也不自动覆盖 WebAPI 项目文件。

## Product CRUD 接口

统一路由格式：`/api/Product/{Action}`。这不是 RESTful 风格，按普通 GET / POST 调用。

| 方法 | 地址 | 参数 |
|---|---|---|
| GET | `/api/Product/GetList` | Query：keyword、pageIndex、pageSize |
| GET | `/api/Product/GetById?id=1` | Query：id |
| POST | `/api/Product/Create` | JSON：name、description、price、stock |
| POST | `/api/Product/Update` | JSON：id、name、description、price、stock |
| POST | `/api/Product/Delete?id=1` | Query：id |

### 新增示例

```http
POST /api/Product/Create
Content-Type: application/json

{
  "name": "测试商品",
  "description": "用于验证 CRUD",
  "price": 99.5,
  "stock": 10
}
```

### 修改示例

```http
POST /api/Product/Update
Content-Type: application/json

{
  "id": 1,
  "name": "修改后的商品",
  "description": "商品描述",
  "price": 109.9,
  "stock": 20
}
```

所有接口返回统一结构：

```json
{
  "success": true,
  "message": "操作成功",
  "data": {}
}
```

## 数据库说明

当前脚手架为了方便首次运行，使用 `Database.EnsureCreated()` 自动创建数据库和表。它适合本地试跑；后续正式开发建议切换到 EF Core Migrations。不要在同一个数据库上混用 EnsureCreated 和 Migrations。

## AI 开发规则

开始让 AI 修改项目之前，先让 Agent 阅读根目录的 `AI_RULES.md`。其中定义了 API、DTO、EF Core 和目录结构约定。
