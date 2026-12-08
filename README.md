# OpenWebApi

面向 AI 辅助开发的 ASP.NET Core Web API 脚手架。

## 解决方案项目

- `OpenWebApi`：ASP.NET Core Web API，负责接口运行。
- `OpenWebApi.CodeGenerator`：独立 WinForms 数据库代码生成器，只在开发机运行，不参与 WebAPI 发布。

## 技术栈

- Visual Studio 2026 / .NET 10
- ASP.NET Core Web API（Controller）
- EF Core 9（运行于 .NET 10）
- SQL Server、MySQL
- OpenAPI / Swagger UI（Swashbuckle）

> MySQL 使用 Pomelo EF Core Provider。Pomelo 9 对应 EF Core 9，可用于 .NET 10 目标项目；EF Core Provider 的主版本需保持一致。参见 [Pomelo 官方兼容说明](https://github.com/PomeloFoundation/Pomelo.EntityFrameworkCore.MySql#compatibility)。

## 运行 WebAPI

修改根目录 `appsettings.json`：

### SQL Server

```json
{
  "Database": { "Provider": "SqlServer" },
  "ConnectionStrings": {
    "DefaultConnection": "Server=localhost;Database=YourDb;Trusted_Connection=True;TrustServerCertificate=True"
  }
}
```

### MySQL

```json
{
  "Database": { "Provider": "MySql" },
  "ConnectionStrings": {
    "DefaultConnection": "Server=localhost;Port=3306;Database=YourDb;User ID=root;Password=your_password;"
  }
}
```

数据库类型由 `Database:Provider` 决定，支持 `SqlServer` 和 `MySql`。不能只替换连接字符串，必须同时选择对应 Provider。

**本项目采用 Database First**：数据库和表先创建好，再使用代码生成器生成 Model、DTO、Controller。WebAPI 启动时不会自动创建或修改数据库结构。请确认数据库和目标表已经存在。

将 `OpenWebApi` 设为启动项目后按 F5，默认打开 Swagger UI。

- Swagger UI：`https://localhost:7101/swagger` 或 `http://localhost:5101/swagger`
- OpenAPI JSON：`https://localhost:7101/swagger/v1/swagger.json` 或 `http://localhost:5101/swagger/v1/swagger.json`

### Swagger 环境配置

Swagger UI 在 `Development` 环境下默认启用。其他环境默认关闭，避免生产环境意外暴露接口结构。

如需在生产或测试环境启用，修改 `appsettings.json`：

```json
{
  "Swagger": {
    "Enabled": true
  }
}
```

设置为 `false` 即可关闭。环境变量也可以覆盖该配置，例如：

```text
Swagger__Enabled=true
```

## WinForms 数据库代码生成器

1. 在解决方案中将 `OpenWebApi.CodeGenerator` 设为启动项目，按 F5。
2. 选择 SQL Server 或 MySQL。
3. 填写对应连接字符串。
4. 点击“读取数据库”，选择数据库，再点击“读取数据表”。
5. 勾选表，选择输出目录，点击“生成代码”。
6. 将生成的 `Models`、`Dtos`、`Controllers` 文件复制到 WebAPI 对应目录，再编译运行。

连接字符串示例：

- SQL Server：`Server=localhost;Database=master;Trusted_Connection=True;TrustServerCertificate=True`
- MySQL：`Server=localhost;Port=3306;User ID=root;Password=your_password;`

生成器会读取列名、类型、长度、精度、可空性、主键、自增和计算列信息。当前 CRUD 生成要求表具有且仅具有一个主键；无主键或复合主键的表会跳过。常见 SQL Server / MySQL 类型已映射到 C# 类型。

默认输出目录：`我的文档/OpenWebApiGenerated`。

## Product CRUD 接口

统一路由格式：`/api/Product/{Action}`，按普通 GET / POST 调用。

| 方法 | 地址 | 参数 |
|---|---|---|
| POST | `/api/Product/GetList` | JSON：page、size、filters、orders |
| GET | `/api/Product/GetById?id=1` | Query：id |
| POST | `/api/Product/Create` | JSON 请求体 |
| POST | `/api/Product/Update` | JSON 请求体 |
| POST | `/api/Product/Delete?id=1` | Query：id |

### GetList 查询示例

```json
{
  "page": 1,
  "size": 10,
  "filters": [
    { "name": "Stock", "operator": ">=", "value": 1 },
    { "name": "Name", "operator": "like", "value": "手机" },
    { "name": "Id", "operator": "in", "value": [1, 2, 3] }
  ],
  "orders": [
    { "key": "CreatedAt", "value": "desc" }
  ]
}
```

支持 `=`、`!=`、`>`、`>=`、`<`、`<=`、`like`、`in`；多个 filters 按 AND 组合。排序方向使用 `asc` / `desc`。

## 注意

生成代码后仍需检查字段映射、业务校验、权限和删除策略。当前不自动生成外键导航属性，也不自动覆盖 WebAPI 项目文件。

开始让 AI 修改项目之前，先阅读根目录的 `AI_RULES.md`。
