# AI 开发约定

本仓库是面向 AI Agent 的 ASP.NET Core Web API 脚手架。新增代码必须遵守以下约定。

## 技术栈
- .NET 10 / ASP.NET Core Web API
- EF Core 9（运行于 .NET 10）
- SQL Server、MySQL（Pomelo Provider）
- C# nullable reference types 与 implicit usings
- Controller + DTO + DbContext 分层

## API 约定
- 使用普通 GET / POST，不采用 RESTful 动词语义路由。
- 路由格式：`/api/{Controller}/{Action}`。
- GET 参数使用 `[FromQuery]`；POST JSON 参数使用 `[FromBody]`。
- 统一返回 `ApiResponse<T>`，不要每个接口自行设计返回结构。
- 请求 DTO 与数据库 Entity 分离，禁止直接用 Entity 接收新增/修改请求。
- 使用异步 EF Core API。

## 数据库约定
- 本项目采用 Database First：数据库和表由开发者先创建，WinForms 代码生成器负责从 SQL Server / MySQL 读取表结构并生成 Entity、DTO、Controller。
- `Database:Provider` 配置决定 EF Core Provider，当前支持 `SqlServer` 和 `MySql`；不能只改连接字符串而不切换 Provider。
- 所有 EF Core Provider 必须使用相同主版本（当前 EF Core 9）。
- Entity 放在 Models，传输对象放在 Dtos。
- DbContext 放在 Data；`AppDbContext` 会自动扫描 `OpenWebApi.Models` 命名空间中的实体类，无需为每个实体单独添加 `DbSet`。
- 只读查询默认使用 `AsNoTracking()`。
- 禁止拼接 SQL 字符串；需要原生 SQL 时使用参数化查询。
- 新增/修改字段时同步考虑验证、数据库长度/精度和 API DTO。
- WebAPI 启动时不自动创建或修改数据库结构，不使用 `EnsureCreated()`。

## 代码约定
- Controller 只处理 HTTP 输入输出和简单编排。
- 复杂业务逻辑抽到 Services。
- 不要为了形式增加 Repository / UnitOfWork 通用封装；直接使用注入的 DbContext。
- 不要擅自引入第二套 ORM、映射框架或不必要依赖。
- 修改后确保项目可以通过 `dotnet build`。


## 代码生成器规则
- 修改 `OpenWebApi.CodeGenerator` 时，先阅读 `OpenWebApi.CodeGenerator/README.md`，并同步维护生成规则文档。
- 生成的 Controller 必须使用 `#region 查询接口` 和 `#region 写入接口` 分组。
- 所有生成的 GetList 必须使用 `[HttpPost]` 和 `[FromBody]`，请求 DTO 继承通用 `QueryRequest`。
- GetList 必须通过 `ApplyFilters`、`ApplyOrders` 执行动态查询，禁止拼接 SQL。
- 通用过滤条件只允许实体公开属性；操作符限定为 `=`、`!=`、`>`、`>=`、`<`、`<=`、`like`、`in`。
- 新增查询操作符时，必须同时更新查询实现、README 示例和验证规则。


## 通用查询封装
- 所有列表查询优先调用 `QueryHelper.QueryAsync<T>(IQueryable<T>, QueryRequest)`。
- Controller 先追加必要的业务范围条件（例如租户、权限、软删除），再把 IQueryable 交给 QueryHelper。
- 禁止在各 Controller 重复实现分页、Count、动态过滤和排序。
