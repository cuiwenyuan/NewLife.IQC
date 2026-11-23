# NewLife.Cube / XCode 内置实体 ID 字段命名统一化建议

> 建议对象：NewLife 官方（NewLifeX/NewLife.Cube、NewLifeX/NewLife.XCode 维护者）  
> 提交方：NewLife.IQC 项目组（崔文远）  
> 版本：v1.0 ｜ 日期：2026-11-19  
> 取证方式：① 官方仓库 `master` 分支模型源文件 `NewLife.Cube/Entity/Cube.xml` 与 `XCode/Membership/Member.xml`（2026-11-18 拉取）；② NewLife.Cube.Core 6.16.2026.1030 + NewLife.XCode 12.3.2026.1024 程序集反射；③ 实际运行库 SQL Server `INFORMATION_SCHEMA.COLUMNS` 实测（28 张内置表）。三者结论一致。  
> **后续进展（2026-11-23）**：官方已**部分采纳**本建议 —— 新增实体统一使用 `Id` / `XxxId` / `CreateUserId`。本项目（NewLife.IQC）业务表随之完成统一：主键 `ID`→`Id`、外键 `XxxID`→`XxxId`，35 列 + 14 索引，见《[14 业务表审计字段规范](14-业务表审计字段规范.md)》§3.1 与迁移脚本 `Doc/sql/22-rename-id-to-id.sql`。本文以下内容保持 2026-11-19 的取证原样，**统计口径不再回填**（它记录的是当时 Cube 的现状，是提出建议的依据）。
> 说明：数据库中另有 `AppModule`（主键 `Id`、`CreateUserId`/`UpdateUserId`）等表，其定义不在上述两份 xml，但在程序集与库中均存在；统计以"两份核心模型源 + 全库实测"为准，`AppModule` 的写法（`Id` + `CreateUserId`）同样符合本报告倡导的目标规范。

---

## 一、结论先行

NewLife.Cube 与其底层 XCode 的内置实体表，在 ID 字段命名上**同时存在四套写法**，且不是"新旧版本演进"造成的整齐分界，而是**在同一版本、同一张表内混用**：

| 维度        | 现状                                                                                  |
| --------- | ----------------------------------------------------------------------------------- |
| 主键        | 12 张表用 `ID`，15 张表用 `Id`                                                             |
| 外键/关联字段后缀 | 大写 `ID` 后缀 54 处、小写 `Id` 后缀 59 处                                                     |
| 审计字段      | `CreateUserID` 14 张 vs `CreateUserId` 5 张；`UpdateUserID` 14 张 vs `UpdateUserId` 5 张 |
| 同表混用      | **10 张表**内部同时存在 `ID` 后缀与 `Id` 后缀字段                                                  |
| 同语义不同写法   | `id`、`userid`、`roleid`、`departmentid`、`createuserid`、`updateuserid` 六组语义各有大小写两种写法   |

这带来三个实际代价：**大小写不敏感数据库（SQL Server 默认）上 reflects/代码生成写出不可预测**、**大小写敏感数据库（PostgreSQL / MySQL Linux）迁移即踩雷**、**第三方集成与 ORM 映射必须写死每表特例**。

**建议**：确立单一规范 **`Id` 后缀（PascalCase）**，即主键 `Id`、外键 `XxxId`、审计 `CreateUserId`/`UpdateUserId`；用"新表强制 + 旧表软迁移（影子列/视图兼容）+ 生成器统一输出"三步走，避免一次性破坏性改名。

> 为什么选 `Id` 而不是 `ID`：.NET 设计指南（Framework Design Guidelines）明确要求首字母缩写词超过两个字母时按 PascalCase 处理，`Id` 是官方推荐写法；`ID` 全大写只在 C/C++ 老派代码与数据库 Data Dictionary 中常见。NewLife 其余大量代码（如 `AppId`、`TenantId`、`TraceId`）已经在向 `Id` 收敛，选 `Id` 的迁移面更小（59 处 vs 54 处，且新增表几乎都是 `Id`）。

---

## 二、现状取证

### 2.1 官方模型源文件统计

| 源文件               | 主键 `ID` | 主键 `Id` | `CreateUserID` | `CreateUserId` | `UserID` | `UserId` |
| ----------------- | ------- | ------- | -------------- | -------------- | -------- | -------- |
| `Cube.xml`（18 表）  | 5       | 13      | 9              | 3              | 3        | 3        |
| `Member.xml`（9 表） | 7       | 2       | 5              | 2              | 1        | 1        |
| **合计**            | **12**  | **15**  | **14**         | **5**          | **4**    | **4**    |

### 2.2 主键写法逐表清单（27 张内置表 + Tenant）

**主键 = `ID`（12 张，集中在 XCode.Membership 老实体）**

`Area`、`Department`、`Log`、`Menu`、`OAuthConfig`、`Parameter`、`Role`、`User`、`UserConnect`、`UserOnline`、`UserStat`、`UserToken`

**主键 = `Id`（15 张，集中在 Cube 新实体）**

`AccessRule`、`AppLog`、`AppModule`、`Attachment`、`CronJob`、`MailConfig`、`ModelColumn`、`ModelTable`、`NotificationRecord`、`OAuthApp`、`OAuthLog`、`PrincipalAgent`、`SmsConfig`、`TenantUser`、`VerifyCodeRecord`（`Tenant` 源码亦为 `Id`，实际库未建该表）

> 表面看是"老实体用 ID、新实体用 Id"，但**外键字段完全不遵守这个分界**——老实体里也有 `AreaId`，新实体里也有 `CreateUserID`。

### 2.3 同一张表内混用的典型例证（★ 最有说服力的证据）

| 表             | 主键/外键大写 `ID` 写法                                                             | 同一表内小写 `Id` 写法         |
| ------------- | --------------------------------------------------------------------------- | ---------------------- |
| `UserConnect` | `ID`(主键)、`UserID`、`OpenID`、`UnionID`、`LinkID`、`CreateUserID`、`UpdateUserID` | `DeviceId`             |
| `User`        | `ID`(主键)、`RoleID`、`DepartmentID`、`UpdateUserID`                             | `AreaId`               |
| `UserOnline`  | `ID`(主键)、`UserID`、`SessionID`                                               | `DeviceId`、`TraceId`   |
| `Department`  | `ID`(主键)、`ParentID`、`CreateUserID`、`UpdateUserID`                           | `TenantId`、`ManagerId` |
| `OAuthConfig` | `ID`(主键)、`CreateUserID`、`UpdateUserID`                                      | `TenantId`、`AppId`     |
| `Log`         | `ID`(主键)、`LinkID`、`CreateUserID`                                            | `TraceId`              |
| `Role`        | `ID`(主键)、`CreateUserID`、`UpdateUserID`                                      | `TenantId`             |
| `Attachment`  | `CreateUserID`、`UpdateUserID`                                               | `Id`(主键)、`TraceId`     |
| `MailConfig`  | `CreateUserID`、`UpdateUserID`                                               | `Id`(主键)、`TenantId`    |
| `SmsConfig`   | `CreateUserID`、`UpdateUserID`                                               | `Id`(主键)、`TenantId`    |

**`UserConnect` 一张表里 7 个大写 `ID` 字段挨着 1 个 `DeviceId`**——这不是风格演进，是缺乏统一约束。

### 2.4 同一语义、两种写法（跨表对照）

| 语义  | 写法 A（大写）                 | 写法 B（小写）                       | 出现表数 |
| --- | ------------------------ | ------------------------------ | ---- |
| 主键  | `ID`（12 表）               | `Id`（15 表）                     | 27   |
| 用户  | `UserID`（4 表）            | `UserId`（4 表）                  | 8    |
| 角色  | `RoleID`（`User` 表）       | `RoleId`（`TenantUser` 表）       | 2    |
| 部门  | `DepartmentID`（`User` 表） | `DepartmentId`（`TenantUser` 表） | 2    |
| 创建人 | `CreateUserID`（14 表）     | `CreateUserId`（5 表）            | 19   |
| 更新人 | `UpdateUserID`（14 表）     | `UpdateUserId`（5 表）            | 19   |

值得注意：同一语义的两种写法**恰好出现在相近的新旧实体对**里——`User.RoleID` vs `TenantUser.RoleId`、`User.DepartmentID` vs `TenantUser.DepartmentId`。这说明问题不是"约定不同"，而是**每次新增实体时由不同作者/不同模板随手决定**。

### 2.5 实际数据库实测补充

在 SQL Server 实例（集成认证、默认大小写不敏感排序规则）上，`INFORMATION_SCHEMA.COLUMNS` 实测结果与上述源文件完全一致：28 张非业务表中，大写 `ID` 系字段 54 处、小写 `Id` 系字段 59 处；两种后缀共存于 10 张表。这排除了"源码与数据库不一致、只是历史库遗留"的可能——**是源码本身如此**。

---

## 三、问题影响

### 3.1 大小写敏感数据库迁移直接失败

- SQL Server 默认排序规则大小写不敏感，`ID` 与 `Id` 在查询层可混用，问题被掩盖；
- 一旦迁移到 **PostgreSQL / MySQL（Linux 默认大小写敏感）/ Oracle**，实体属性名与列名必须逐字匹配，当前 `User.ID` + `AreaId` 这类混用会导致映射失败或"列不存在"；
- XCode 已支持多数据库（`XCode.PostgreSQL`、`XCode.MySql`、`XCode.SqlServer` 等项目均在官方仓库），此问题会直接限制跨库能力。

### 3.2 代码生成与反射结果不可预测

- `FindByID` / `FindById` 生成器方法名随字段大小写变化；
- JSON 序列化输出受 .NET 8 CamelCase 智能规则影响：`ID` → `id`，但 `OrderID` → `orderID`（本项目已实际踩坑，见 IQC 项目记忆），前后端契约必须逐字段确认；
- 二次开发者无法用一条规则写通用逻辑（例如"按 ID 定位"），必须每表特判——本项目在 IQC 的 19 张业务表上就为此专门写了一套规范来规避。

### 3.3 第三方集成契约不稳

外部系统对接魔方用户/日志表时，`CreateUserID` 与 `CreateUserId` 的差异会导致 SQL 或 DTO 映射失败；官方 `api/[area]/[controller]` WebAPI 版与 MVC 版返回体也不一致，进一步放大了不确定性。

### 3.4 社区新表持续扩散

`NotificationRecord`、`VerifyCodeRecord`、`ModelTable`、`ModelColumn` 等相对较新的实体仍各自为政（前者全 `Id`、后两者全 `Id` 但审计字段又是 `CreateUserId`），说明**缺少生成器级约束**，不干预会继续扩散。

---

## 四、建议方案

### 4.1 目标规范

| 场景     | 统一写法                       | 示例                                   |
| ------ | -------------------------- | ------------------------------------ |
| 主键     | `Id`                       | `User.Id`、`AccessRule.Id`            |
| 外键/关联  | `XxxId`（PascalCase，仅首字母大写） | `TenantId`、`CreateUserId`、`ParentId` |
| 复合/业务码 | 保持业务语义，不用 `ID` 缩写          | `OrderNo`、`AppId`（若保留）               |
| 常量/枚举  | 不适用                        | —                                    |

配套约定：**禁止新代码再出现 `ID` 全大写后缀**；`OpenID`/`UnionID` 这类来自外部协议的字段名可用 `[Column(Name="OpenID")]` 显式映射保留，但 C# 属性统一 `OpenId`。

### 4.2 三步走迁移（兼容优先，不做破坏性改名）

**第一步：生成器/模型层强制（立刻可做，零破坏）**

1. xcode 模板与 `Entity` 基类新增约定：新建表、新增列时，凡 ID 类字段一律输出 `Id` / `XxxId`；
2. `Cube.xml`、`Member.xml` 中**所有新增实体**（`NotificationRecord`、`VerifyCodeRecord`、`ModelTable/ModelColumn` 等已是 `Id`）保持并补齐审计字段为 `CreateUserId`/`UpdateUserId`；
3. 提供 analyzer 或构建期检查（官方仓库已有 `XCode.Analyzers` 项目），对 `Name="...ID"` 的模型列给出 warning，**新代码合入即拦截**。

> 这一步只影响未来，不改任何现存表，风险为零，但能立刻止住扩散。

**第二步：为存量表提供"双写属性"兼容层（一个版本周期内完成）**

对各实体用 partial class 增加别名属性，让新旧属性名都可用，避免一次性 rename：

```csharp
// 示例：User 实体既有 ID，也可以有 Id 别名
public partial class User
{
    /// <summary>兼容别名：统一命名后请使用 Id</summary>
    public Int32 Id { get => this.ID; set => this.ID = value; }
}
```

- 数据库列**不动**（不 rename 物理列），避免用户库结构变更与迁移脚本；
- XCode 元数据对别名属性标注 `[MapTo("ID")]` 或等价机制（若官方暂无此特性，可作为新增能力一并设计）；
- 一个版本后，把官方模型源文件中主键列 `ID` 改为 `Id`，同时保留旧属性作为 `[Obsolete]` 别名再维持一个大版本。

**第三步：大版本做物理列统一（可选，需迁移脚本）**

仅在社区明确需要（如全面支持 PostgreSQL）时，提供官方迁移工具：

- 大小写不敏感库（SQL Server）：`sp_rename` 即可，保留索引/约束名；
- 大小写敏感库：新增列 → 回填 → 改约束 → 删旧列，需事务包裹；
- 提供 `XCode` 侧的"列别名映射表"配置，让老库不改结构也能用新实体。

### 4.3 若能接受一次性破坏（vNext 大版本）

对愿意跟随大版本的用户，直接给出统一后的模型源文件与自动迁移脚本，并在 Release Note 列明 27 张表的字段变更对照。这种方案最干净，但对存量生产库不友好，**建议作为可选分支而非默认**。

---

## 五、兼容性风险评估

| 步骤         | 风险 | 缓解                                                               |
| ---------- | -- | ---------------------------------------------------------------- |
| 生成器强制      | 低  | 只影响新表/新列                                                         |
| 双写属性       | 中  | 需避免 XCode 元数据把别名当真实列建表；必须有显式忽略/映射机制                              |
| 物理列 rename | 高  | 影响用户存量库、索引、视图、存储过程；必须提供脚本与回滚；建议在 major 版本                        |
| JSON 输出变化  | 中  | `ID`→`id` 与 `Id`→`id` 在 .NET 8 下一致，风险主要在 `OrderID` 类复合字段，需回归契约测试 |

---

## 六、附：本次统计的完整字段清单

> `*` 表示主键；大小写严格按源码/数据库原样保留。

### Cube.xml（18 表）

```
UserConnect:   *ID, UserID, OpenID, UnionID, LinkID, DeviceId, CreateUserID, UpdateUserID
OAuthLog:      *Id, ConnectId, UserId, TraceId
OAuthConfig:   *ID, TenantId, AppId, CreateUserID, UpdateUserID
UserToken:     *ID, UserID, CreateUserID, UpdateUserID
UserOnline:    *ID, UserID, SessionID, DeviceId, TraceId
UserStat:      *ID
App(OAuthApp): *Id, CreateUserID, UpdateUserID
AppLog:        *Id, AppId, ClientId, TraceId
Attachment:    *Id, TraceId, CreateUserID, UpdateUserID
ModelTable:    *Id, CreateUserId, UpdateUserId
ModelColumn:   *Id, TableId, CreateUserId, UpdateUserId
CronJob:       *Id, CreateUserID, UpdateUserID
PrincipalAgent:*Id, PrincipalId, AgentId, CreateUserId, UpdateUserId
AccessRule:    *Id, CreateUserID, UpdateUserID
SmsConfig:     *Id, TenantId, CreateUserID, UpdateUserID
MailConfig:    *Id, TenantId, CreateUserID, UpdateUserID
NotificationRecord: *Id, TenantId, ConfigId, UserId, TraceId
VerifyCodeRecord:   *Id, TenantId, ConfigId, UserId, TraceId
```

### Member.xml（9 表）

```
User:        *ID, AreaId, RoleID, DepartmentID, UpdateUserID
Department:  *ID, TenantId, ParentID, ManagerId, CreateUserID, UpdateUserID
Role:        *ID, TenantId, CreateUserID, UpdateUserID
Menu:        *ID, ParentID, CreateUserID, UpdateUserID
Parameter:   *ID, UserID, CreateUserID, UpdateUserID
Area:        *ID, ParentID
Log:         *ID, LinkID, TraceId, CreateUserID
Tenant:      *Id, ManagerId, CreateUserId, UpdateUserId
TenantUser:  *Id, TenantId, UserId, DepartmentId, RoleId, CreateUserId, UpdateUserId
```



---

## 七、结语

本建议不是为了"挑刺"，而是因为 NewLife 生态已被大量企业用于内网系统（本项目即是），内置实体的字段命名一致性直接影响二次开发成本与跨库迁移能力。当前混乱并非设计意图，而是长期缺少生成器级约束的自然结果——**用一条约定 + 一个 analyzer 就能止住，用两代版本的兼容层就能收敛**。期待官方采纳。

---

*文档结束。反馈与讨论欢迎在 NewLifeX/NewLife.Cube 或 NewLifeX/NewLife.XCode issues 中提出。*
