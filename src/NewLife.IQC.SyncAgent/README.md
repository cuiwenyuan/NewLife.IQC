# NewLife.IQC.SyncAgent —— IQC 取数同步代理

部署在 **ERP/OA 一侧**的常驻服务：定时读取 ERP 数据库，把收货单与主数据推送到 IQC。
契约见 [Doc/11-外部系统对接手册](../../Doc/11-外部系统对接手册（ERP-OA数据同步）.md)。

## 它做什么，不做什么

| 做 | 不做 |
| --- | --- |
| 按水位增量读 ERP 表 | 不做检验判定、不匹配检验方案 |
| 转成 IQC 契约并调用接口 | 不直连 IQC 数据库 |
| 记水位、记失败明细、断点续传 | 不做双向同步（IQC 结果回传是 API-06，二期） |
| 注册为 Windows 服务 / systemd | 不处理业务规则变更（规则变了改 IQC，不动本程序） |

一句话：**它只是搬运工。** 这样 IQC 侧的抽样、方案、判定改规则时，ERP 服务器上这个程序不用重新发布。

## 快速开始

```bash
cd "<仓库根>/src/NewLife.IQC.SyncAgent"

# 1. 编译
dotnet build

# 2. 构建输出已包含 Config/SyncAgent.config，按下方配置表填 IQC 地址、Token、ERP 连接串、三条 SQL
dotnet run -- -sync

# 3. 用一条不依赖 ERP 的 SQL 先验通链路（把 SupplierSql 设成下面这样）
#    SELECT 'SUP-TEST-001' AS SupplierCode, N'测试供应商' AS Name, 1 AS IsActive
#    退出码 0 且日志出现「供应商 1 条：新增 1」即为打通

# 4. 安装为系统服务（Windows 需管理员）
dotnet run -- -install
```

程序集版本遵循 NewLife 正式版规则 `{主版本}.{子版本}.{年}.{月日}`，当前为 `1.0.2026.1206`。

## 发布包启动（部署到 ERP/OA 一侧时）

发布包（`iqc-<版本>-syncagent-win-x64-fdd.zip` / `-selfcontained.zip`）里都有 `NewLife.IQC.SyncAgent.exe`——它是 SDK 的 apphost（启动器，约 150KB，**不含运行时**），框架依赖版只是要求机器上已装 .NET 8。所以现场一律用 exe，不必 `dotnet xxx.dll`：

```bat
:: 控制台菜单（1 状态 / 2 安装卸载 / 5 模拟运行 / s 立即同步 / 0 退出）
start-syncagent.cmd

:: 或用 exe 直接带参数（等价，便于写计划任务）
NewLife.IQC.SyncAgent.exe -status
NewLife.IQC.SyncAgent.exe -i          :: 安装 Windows 服务（管理员）
NewLife.IQC.SyncAgent.exe -run        :: 前台运行
NewLife.IQC.SyncAgent.exe -sync       :: 只跑一轮，退出码 0/1/2
```

`start-syncagent.cmd` 是「有 exe 用 exe、没有才回退 `dotnet NewLife.IQC.SyncAgent.dll`」，所以两种形态、被裁剪过 exe 的包都能用。

> 2026-12-03（Doc/18 P1）：物料主数据新增可选列 `ItemGroup`（LN 物料组编码，自动归族用）。**取数与推送代码零改动**——列名反射映射自动透传；ERP 侧只需在 `ItemMasterSql` 里补一列（见下方样例）。

## 命令

| 命令 | 作用 |
| --- | --- |
| 无参 | 控制台菜单：`1` 状态 / `2` 安装卸载 / `3` 启停 / `4` 重启 / `5` 循环调试 / `s` 立即同步 / `0` 退出 |
| `-run` | 前台运行（调试用），此时 `s` 可手工触发一轮 |
| `-install` / `-uninstall` | 安装 / 卸载系统服务（Windows 服务或 systemd） |
| `-start` / `-stop` / `-status` | 服务启停与状态 |
| `-sync` | **不启动服务**，跑一轮同步后退出。退出码：`0` 全成功 / `1` 有单据级失败 / `2` 链路级失败或配置错误 |

`-sync` 有三个用处：上线前验连通性、不想装服务时用计划任务/cron 当定时器、出问题时手工补跑一轮。

## 配置

配置文件 `Config/SyncAgent.config`（XML，随构建输出提供默认文件，首次部署后按实际环境修改），改完下一轮即生效，不用重启。
水位单独存 `Config/SyncState.config`。

| 配置项 | 说明 |
| --- | --- |
| `IqcServer` | IQC 地址，如 `http://iqc.local:8080` |
| `AppId` / `Token` | IQC 侧 `ExternalApp` 登记的凭证，请求头 `X-IQC-AppId` / `X-IQC-Token` |
| `Interval` | 定时周期（分钟），默认 30 |
| `Overlap` | 水位回退重叠（分钟），默认 10，防边界漏单；靠幂等键吸收重复 |
| `InitialBackfillDays` | 首次运行回溯天数，默认 7 |
| `SupplierInitialBackfillDays` / `ItemMasterInitialBackfillDays` / `ReceiptInitialBackfillDays` | **按数据类型覆盖首次回溯天数**（2026-12-04 新增）；0 = 未设置，沿用 `InitialBackfillDays`。典型用法：收货单回溯 30 天补历史、主数据沿用 7 天 |
| `SupplierOverlapMinutes` / `ItemMasterOverlapMinutes` / `ReceiptOverlapMinutes` | **按数据类型覆盖水位重叠分钟**（同上新增）；0 = 未设置，沿用 `Overlap`。变更频繁的数据可加大重叠，如供应商 30 分钟 |
| `BatchSize` | 主数据单次推送条数，默认 200 |
| `EnableSupplier` / `EnableItemMaster` / `EnableReceipt` | 分开关；**首次上线建议先只开主数据**，确认料号齐了再开收货单 |
| `ManualOnly` | 打开后不自动跑，只响应 `s` / `-sync`，试运行期用 |
| `ErpConnection` | ERP 数据库连接串（MSSQL），写法见下方专节 |
| `SqlTimeout` | SQL 命令超时秒数，默认 60 |
| `SupplierSql` / `ItemMasterSql` / `ReceiptSql` | 三条取数 SQL，见下 |

### ErpConnection（MSSQL 连接串）

`ErpConnection` 不是 C# 代码，就是 `Config/SyncAgent.config` 里的一个 XML 节点——`SqlErpSource` 把它整个交给 `Microsoft.Data.SqlClient.SqlConnection`。按 SQL Server 连接串写即可，两种认证二选一：

```xml
<!-- A. Windows 集成认证（推荐，与 IQC 库一致）；跨机器把 . 换成服务器名或 主机\实例 -->
<ErpConnection>Data Source=.;Initial Catalog=你的ERP库名;Integrated Security=True;TrustServerCertificate=True;Connect Timeout=15</ErpConnection>

<!-- B. SQL Server 账号（跨机器、无可用域账号时） -->
<ErpConnection>Data Source=erp-sql;Initial Catalog=LN;User Id=iqc_reader;Password=你的密码;TrustServerCertificate=True;Connect Timeout=15</ErpConnection>
```

| 参数 | 作用 |
| --- | --- |
| `Data Source` | 服务器：本机用 `.`，命名实例用 `主机\实例` |
| `Initial Catalog` | ERP 库名 |
| `Integrated Security=True` | Windows 认证，此时不要写 `User Id/Password` |
| `User Id` / `Password` | SQL 账号认证，与上一项二选一 |
| `TrustServerCertificate=True` | **内网必加**：SqlClient 默认强制加密，无证书会握手失败 |
| `Encrypt=False` | 老 SQL Server 只支持 TLS 1.0 时加，消除握手告警 |
| `Connect Timeout` | 连接超时秒数（查询超时另由 `SqlTimeout` 控制） |

★ 三个坑：

1. **XML 转义**：密码里含 `&`、`<`、`>` 必须写成 `&amp;`、`&lt;`、`&gt;`，否则配置文件解析失败。
2. **只读账号**：只授三条取数 SQL 涉及的表/视图的 `SELECT`（见下方部署检查清单）。
3. **SQL 里不要拼时间**：`@since` 由 Agent 自动注入，连接串只管连库。

填完用 `dotnet run -- -sync` 验通（退出码 0 且日志有取数记录）。

## 三条 SQL 的写法

**列名就是契约字段名**，C# 侧按列名反射赋值，不需要另写映射代码。列的顺序无关，大小写不敏感。

```sql
-- SupplierSql
SELECT SupplierCode, Name, EnglishName, ShortName, IsActive
FROM dbo.Supplier
WHERE UpdateTime >= @since

-- ItemMasterSql（ItemGroup = LN 物料组编码，可选，2026-12-03 新增：用于 IQC 侧自动归产品族）
SELECT ItemCode, ItemName, Specification, Unit, ItemGroup, IsActive
FROM dbo.Item
WHERE UpdateTime >= @since

-- ReceiptSql：抬头字段重复 + 行字段，Agent 按 RCNumber 分组成「抬头 + 行」
SELECT h.RCNumber, h.PONumber, h.SupplierCode, h.ReceiptDate, h.ExternalReceiptId,
       l.RCLineNo, l.POLineNo, l.ItemCode, l.OrderQty, l.ReceivedQty, l.SequenceNo
FROM dbo.Receipt h JOIN dbo.ReceiptLine l ON l.RCNumber = h.RCNumber
WHERE h.UpdateTime >= @since OR l.UpdateTime >= @since
```

换一家 ERP 只改这三条 SQL，不动代码——这正是把映射放在 SQL 而不是 C# 里的原因（LN 是 `tdpur401`、SAP 是 `EKPO`、自研系统又是另一套）。

### 几个约定

- `@since` 由 Agent 自动注入（`DateTime2`），**不要**自己拼时间字符串。
- 列名 `ItemGroup` = ERP 物料组编码（LN 取 `tcibd001.t_citg` 物料组，`AS ItemGroup` 别名即可），可选。IQC 侧用它自动归产品族：映射在 IQC 后台「物料组映射」维护，**只填空缺、不覆盖人工**；未命中映射保持空缺待人工。存量料号补归族 = ERP 重推一次物料主数据（带此列）→ IQC「重算归族」。**不补此列同步照常工作**，只是归不了族（Doc/18）。
- 收货单抬头实收总数量由各行 `ReceivedQty` 汇总，SQL 里不必给。
- `SequenceNo` 缺省或 ≤0 时按 1 处理。同 RC 行复检才需要递增。
- `ExternalReceiptId` 为空时自动回退用 `RCNumber`。**建议 SQL 里显式给**，否则重复推送会撞唯一索引返回 500。
- 缺 `RCNumber` 的行会被丢弃并记日志，不会推到 IQC 变脏数据。

## 水位与失败语义

水位记的是「这一轮从哪个时间点开始取」，不是「取到哪条记录」。每轮起点 = 水位 − 重叠分钟。
三种数据的**回溯天数与重叠分钟各自独立**：优先取按类型的配置（`Supplier*/ItemMaster*/Receipt*` 前缀的六项），
未设置（0）时回退全局 `InitialBackfillDays` / `Overlap`——首次部署水位为空时按回溯天数起步，之后每轮按重叠分钟回看。

| 失败类型 | 判定 | 处理 |
| --- | --- | --- |
| 单据级 | 400 / 404 | 记一条失败明细，**继续下一单**，本轮照常推进水位 |
| 链路级 | 401 / 403 / 5xx / 网络不通 | **立即终止本轮且不推进水位**，修好后下一轮从原位置重来 |

单据级失败为什么不卡水位？因为那是数据问题，重试无用，卡住只会让后面所有单都进不来。
链路级失败为什么必须卡？因为整批都推不上去，推进水位会**丢单**——而重放的代价只是幂等命中。

## 部署检查清单

- [ ] IQC 侧已用独立 `AppId` 登记，Token 与配置一致
- [ ] IQC 侧 `AllowedIps` 已加 ERP 服务器的出口 IP（`RequireIpWhitelist=false` 时可跳过）
- [ ] ERP 侧使用**只读账号**，且只授这三张表/视图的 `SELECT`
- [ ] 三个配置开关按上线顺序开：先主数据 → 确认料号齐 → 再收货单
- [ ] 服务账号对程序目录有写权限（要写 `Config/` 与 `Log/`）
- [ ] 已用 `-sync` 验通，且退出码为 0

## 排错

| 现象 | 原因 |
| --- | --- |
| `401 Token 无效` | 配置里的 Token 与 IQC 侧不一致；注意区分环境（Development 的 Token 与生产不同） |
| `配置项 SupplierSql 为空` | 三条 SQL 没填，轮到谁就报谁 |
| `协商的 TLS 1.0 是非安全协议` | 老版本 SQL Server 只支持 TLS 1.0。功能不受影响，但建议让 DBA 升级；也可在连接串加 `Encrypt=False` 去掉握手告警 |
| `TrustServerCertificate` 相关握手失败 | SqlClient 4.0+ 默认强制加密，内网无证书须加 `TrustServerCertificate=True` |
| 控制台菜单报 `Cannot read keys` | 在非交互环境（重定向/stdin 无终端）下跑了菜单，改用 `-run` 或 `-sync` |

日志在程序目录 `Log/YYYY_MM_DD.log`。服务启动时会在 `127.0.0.1:5580` 起一个本地 Web 管理面板（框架自带），可用 `EnableWebPanel` 关闭。

## 目录结构

```
Config/            SyncAgent.config（随构建输出的默认业务配置）；SyncState.config（首次运行生成水位）
Contracts/         已移除：报文契约统一到 ../NewLife.IQC/NewLife.IQC.Contracts（工程引用，同一份类型）
Erp/               取数：IErpSource 抽象 + SqlErpSource（SQL 驱动）
Iqc/               IQC 接口客户端与失败分级异常
Sync/              水位与一轮同步的编排（ErpSyncRunner）
SyncAgentService   服务宿主：StartWork/StopWork + 定时器
Program            入口（含 -sync 一次性模式）
```
