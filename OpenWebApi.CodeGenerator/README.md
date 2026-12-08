# OpenWebApi 代码生成器使用说明

## 1. 功能定位

`OpenWebApi.CodeGenerator` 是独立的 WinForms 数据库代码生成工具。它采用 Database First：先创建数据库和表，再读取表结构并生成 C# 代码。生成器不会修改数据库，也不会自动覆盖 WebAPI 项目中的文件。

## 2. 使用流程

1. 在 Visual Studio 中打开 `OpenWebApi.sln`。
2. 将 `OpenWebApi.CodeGenerator` 设为启动项目并按 F5。
3. 选择 SQL Server 或 MySQL，填写连接字符串。
4. 点击“读取数据库”，选择数据库后读取数据表。
5. 勾选需要生成的表，选择输出目录并执行生成。
6. 将生成的 `Models`、`Dtos`、`Controllers` 文件复制到 WebAPI 项目对应目录。
7. 检查生成代码、业务规则和字段映射，再编译运行 WebAPI。

默认输出目录为“我的文档/OpenWebApiGenerated”。

## 3. 生成规则

### Entity（Models）

- 根据数据库列生成 C# 属性，保留列名映射、主键、自增、计算列、可空性、字符串长度和 decimal 精度。
- SQL Server 的 schema 会写入 `[Table]`；MySQL 使用表名映射。
- 字段名转换为 PascalCase；转换后发生重名时终止该表生成并提示。
- 常见 SQL Server / MySQL 数据类型映射为对应 C# 类型。
- 不生成外键导航属性。

### DTO（Dtos）

每张表生成三个请求 DTO：

- `{Entity}CreateRequest`：新增字段，不包含自增主键、计算列和 rowversion。
- `{Entity}UpdateRequest`：包含主键和可更新字段。
- `{Entity}ListRequest`：继承通用 `QueryRequest`，支持分页、动态过滤和排序。

字符串必填及最大长度规则会同步生成 DataAnnotations。DTO 与 Entity 分离，不直接使用 Entity 接收写入请求。

### Controller（Controllers）

- 路由统一为 `api/{Controller}/{Action}`。
- 查询接口和写入接口分别使用 `#region 查询接口`、`#region 写入接口` 包裹。
- `GetList` 使用 POST JSON 请求体，参数为 `{Entity}ListRequest`。
- `GetById` 使用 GET；Create、Update、Delete 使用 POST。
- 查询使用 EF Core 异步 API 和 `AsNoTracking()`。
- GetList 直接调用 `QueryHelper.QueryAsync<T>()`。过滤、排序、Count、Skip、Take 和统一分页返回均由 Common 封装。Controller 只负责传入已经附加业务条件的 IQueryable。

## 4. 通用查询 JSON

```json
{
  "page": 1,
  "size": 10,
  "filters": [
    { "name": "isdel", "operator": "=", "value": 1 },
    { "name": "price", "operator": ">=", "value": 100 },
    { "name": "name", "operator": "like", "value": "手机" },
    { "name": "status", "operator": "in", "value": [1, 2, 3] }
  ],
  "orders": [
    { "key": "addtime", "value": "desc" },
    { "key": "id", "value": "asc" }
  ]
}
```

支持操作符：`=`、`!=`、`>`、`>=`、`<`、`<=`、`like`、`in`。其中 `like` 对字符串执行包含匹配；`in` 的 value 必须为数组。多个 filters 按 AND 组合；orders 按数组顺序生成 OrderBy / ThenBy。排序方向为 `asc` 或 `desc`。

字段名必须是实体公开属性名（忽略大小写），不支持的字段、操作符和排序方向会拒绝执行。分页页码最小为 1，页大小限制为 1～200。动态条件通过表达式树交给 EF Core 翻译为 SQL，不拼接 SQL 字符串。

## 5. 当前限制

- 表必须且只能有一个主键；无主键或复合主键表不生成 CRUD。
- 生成器负责通用 CRUD 骨架，不推断软删除、权限、租户隔离、业务校验等业务语义。
- 生成后应按业务需要补充验证、事务、审计字段、软删除和授权逻辑。
- 重新生成会覆盖输出目录中同名文件；复制回项目之前请先检查差异。
