# OpenWebApi

面向 AI 辅助开发的 ASP.NET Core Web API 脚手架。

## 技术栈

- Visual Studio 2026
- .NET 10
- ASP.NET Core Web API（Controller）
- EF Core 10
- SQL Server
- OpenAPI

## 项目结构

```text
OpenWebApi/
├── Controllers/
│   └── ProductController.cs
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
└── OpenWebApi.csproj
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
