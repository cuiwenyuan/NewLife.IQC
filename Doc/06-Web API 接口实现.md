# 06 · Web API 接口实现（Controller Layer）

> 版本：v2.57 ｜ 日期：2026-12-04（v2.57：**新增收货单查询端点 `GET /api/receipt/query`（§5.2）**——全员只读（仅类级 EntityAuthorize，需求口径「所有人可查」）：收货单号/供应商编码/料号（经收货单行，Finder 先查行 ReceiptId 再 In 短路）三条件模糊 + FindCount/FindAll 真分页（pageSize 上限 50），行批查 + 检验单按 RC 号批查免 N+1，每行附带全部关联检验单（首检+复检）供前端链接直达（未完成单→/entry 需 EnterResult、已流转单→/report 需 ViewReport，无权限降级纯文本）；前端路由 /receipts + 一级菜单「收货单查询」；后端 386/386（+6）、前端 67/67（+2）；v2.56：**收货建单无方案降级（用户定调：前端已支持「首次手动设置」，同步链路不得强制要求方案）**——API-00 推送与 API-07 拉取共用建单口径 `ReceiptService.GenerateFromReceipt`：无方案/未发布/停用不再抛 400，降级建空单（PlanId=0、PlanVersion=0、三槽位 0、无快照行）并在结果 `noPlanWarnings[]` 提示，QE 在录入页手动添加检验项；缺物料主数据仍 400（上游同步问题，建了空单也无法配置）；响应 DTO 增 `noPlanWarnings` 字段；后端 380/380（新增降级建空单用例）；v2.55：**前端主动拉取入口移除（架构定调：对接以 ERP 主动推送 IQC 为主，IQC 不在前端主动拉 ERP）**——录入页阶段一「同步收货单」横幅与按钮移除、前端 `api/sync.ts` 删除；`/api/sync/*` 端点保留（Cube 后台 `/Basics/DataPull` 运维页承接手动触发，见 §4.4）；RC 未查到提示文案改「请确认 ERP 已推送」；§4.4/§5.1 表述同步，前端 65/65；v2.54：**量具台账端点入册（Doc/19 C-6）**——§2 总览补 `/api/gauge/options`（EnterResult，校准状态徽标口径）与 `/api/gauge/stats`（ConfigurePlan）两行、§3.1.1 新增「量具台账端点」节（提交端硬拦截/警告/快照/复检带出四件套）；检验项 DTO 加可选 `gaugeCode`、提交结果加 `warnings[]`；v2.53：**Doc/18 新端点入册**——§2 端点总览补 5 行（missing-specs / quick / spec-families / family-reference / stats）、§3 方案查询补宽松化行为与 `missingSpecs`/`specFamilyId` 字段、§3.1.1 新增「缺规格预检与就地补录端点」详细节（权限口径 EnterResult / ConfigurePlan、行校验与回落、归族同语义、前端闭环与提交兜底）；v2.52：拉取模式物料契约补 `itemGroup`——§6 上游契约表「物料」行补物料组字段说明，Doc/18 P1 自动归族配套；契约 `ItemMasterSyncItem` 已在零依赖工程加列，推送/拉取/取数代理三链路共用同一份类型自动透传，服务端零改码，Doc/11 §8 与 SyncAgent README 取数 SQL 样例同步；v2.51：**官方稳定版发布，beta 绑定组合退役**——`Cube 6.16.2026.1128-beta0715→6.17.2026.1202`、`Cube.Vue 1.0.2026.1128-beta0715→1.1.2026.1202`、`AI 传递升 1.8.2026.1202`，Core/XCode/Agent 等保持 1201；皮肤 axios 白名单缺 `/Notify/` 404 已随官方修复；编译 0/0、366/366、59/59、宿主 200，适配代码零行，见 §12.7 第三轮。v2.50：§12.7 第 3 条重写为两轮迭代——v2.49 的 `Col` 别名经复核属「改名绕过」（分析器只判容器类名是否叫 `_`），本轮改为把条件组装真正搬进实体工程 `Entities/Queries/EntityQueries.cs` 的嵌套 `Finder`（14 方法 / 9 实体），Services/Web 的 `.Col.` 归零，`Col` 降级为测试专用并裁剪至 13 项；同时记录为何弃用基类 `Entity<T>.Query`（IQueryable 翻译器翻不出条件时静默丢条件）；v2.43～v2.49：魔方切 WebAPI 版 + 皮肤包、Review/Recheck 编排下沉、生成目录并入实体工程、NewLife 包全量升级（绑定组合 + 驱动离线化 + 升级红线扩边）、`XC0001` 从抑制到 Finder 下沉的整改迭代——全部收敛到 §12.7 升级记录）｜ 早期 v2.13～v2.42（2026-11-19～11-23）：权限受控、检验方案模板化与绑定运维页、数据拉取自建页、B4 统计与 C1 工作台、C 批次（供应商联系人/变更日志/报告水印）、SMTP 渠道、接口日志分页、反代真实 IP、RC 快速带入、A1 外部接口等接口演进（明细见 §1 端点清单与各节）；当前基线：后端 366 + 前端 59
> v2.40（2026-11-23，权限受控）：**审核 / 删除 / 整改等动作改为复用魔方授权体系判定**，不再只看角色名。
> 11 个业务权限点各对应 `Menu` 表一条**隐藏菜单**（`IQC_` 前缀，`Visible=0`，`Sort` 9001–9011），宿主启动时由
> `IqcPermissionMenuHostedService` → `IqcPermissionCatalog.EnsureMenus()` **幂等登记**；角色授权写在 `Role.Permission`
> （`菜单ID#权限位` 逗号串），判定走 `User.Has(menu, flags)` —— 与魔方自己的授权过滤器同一条逻辑。
> **新增权限点**：`DeleteOrder`（删草稿，`Delete` 位）、`ManageRectification`（整改登记/验证，`Update` 位）；
> `Delete` 端点由 `EnterResult` 收紧为 `DeleteOrder`，`RectificationController` 的 POST / verify 由 `ReviewDisposition` 改为 `ManageRectification`。
> **兼容策略**：一条权限资源菜单都不存在时（首次部署、登记失败）回退 `IqcAccessPolicy` 角色名映射，避免上线即锁死；
> 只要存在一条就进入严格模式，没授权就是 403。登记新资源时为**已持有「全部权限」(-1) 的角色**自动补授，避免现存管理员集体失权。
> 新增 `GET /api/auth/me`（§11.7）下发权限点集合，前端据此显隐按钮（`stores/auth.ts` + `utils/permission.ts`，仍以后端为权威）。
> 新增 5 项后端单测（权限目录完整性 / 权限位映射 / 回退映射 / 两段式判定 / 端点特性断言）+ 11 项前端单测，全量 **295/295**、前端 **44/44** 通过
> v2.39（2026-11-23，ID 命名统一）：业务表主键 `ID` → `Id`、外键 `XxxID` → `XxxId`、集合 `XxxIDs` → `XxxIds`，共 35 列 + 14 索引（详见《09》§3.1）。
> **对 SPA 契约的影响**：JSON 键随属性名变化 —— `orderID` → `orderId`、`itemID`/`planID`/`receiptID`/`objectID`/`defaultPlanID` → 对应 `xxxId`、`orderIDs` → `orderIds`；
> 主键 `id` 与 `createIP`/`updateIP` 不变。**前端与后端必须同版本发布**（旧前端读不到 `orderID`）。
> **对外接口不受影响**：`/api/integrations/*` 的出参 `ExternalInspectionResultDto` 与入参 `ReceiptSync*` / `*SyncItem` 全部使用业务码（`OrderNo`/`RCNumber`/`ItemCode`），不含 Id 字段，ERP/OA 侧零改动。
> 端点参数名同步：`UpdateOrderID` → `UpdateOrderId`。迁移脚本 `Doc/sql/22-rename-id-to-id.sql`（`sp_rename` 只改名不搬数据，幂等，已在开发库执行：35 列 + 14 索引，数据无损）；全量 **290/290** 通过，前端 33/33 + `vue-tsc` + `vite build` 通过
> v2.38（2026-11-23，C-10 轻量整改）：新增表 `Rectification`（`IQC_Rectification`，24 业务列 + 三标志 + 六审计列，4 个索引）
> 与四个端点 `GET /api/rectification`、`GET /api/rectification/pending`、`POST /api/rectification`、`POST /api/rectification/{id}/verify`（§3.1.6）；
> 规则收敛在 `RectificationService`：**只能挂拒收 / 让步单**、快照服务端填、`Cause` 必填、**验证必须给批号**、`Pass` 闭环 `Fail` 继续跟踪、**闭环后不可改不可重复验证**。
> 与 `DisposalRecord` 的分工写进文档：前者是「这一次」处置的留痕，后者是「跨批次」的整改跟踪（状态 Open → Closed，跨多张检验单存在）。
> 前端：`/history` 操作列「整改」按钮（只在 `Reject`/`Concession` 时出现）+ 整改抽屉（登记 / 编辑 / 下批验证 / 逾期标红）；
> `/entry` 按当前 RC 行调 `pending` 端点，有未闭环整改就在步骤条下方挂黄条提示。展示逻辑抽成 `utils/rectification.ts` 纯函数，新增 6 项前端单测（基线 33）。
> 迁移脚本 `Doc/sql/21-rectification.sql`（幂等，已在开发库执行验证）；新增 8 项后端单测（`RectificationTests`），全量 **290/290** 通过
> v2.37（2026-11-23，C-9 生产批号）：`ReceiptLine.ProductionBatchNo` + `InspectionOrder.ProductionBatchNo`（列宽 50，均可空）+ 非唯一索引 `IX_IQC_InspectionOrder_ProductionBatchNo`；链路为 API-00/API-07 收货行（`ReceiptSyncLine.ProductionBatchNo`）→ 收货行落库 → 检验单抬头快照（`ReceiptService.BuildOrder`）→ 手工录入可补填（`InspectionOrderSubmitDto.ProductionBatchNo`；续录未带值时**不覆盖**库内原值）→ `GET /api/inspection-order?productionBatchNo=` 模糊筛（与台账导出共用 `BuildSearchExpression`）→ 台账新增「生产批号」列（19 → 20 列）。**向后兼容**：字段可空，ERP 未升级不带该字段时照常建单；超 50 字符前置 400。迁移脚本 `Doc/sql/20-production-batch-no.sql`（幂等，已在开发库执行验证）；新增 6 项单测（`ProductionBatchTests`），全量 **282/282** 通过
> v2.36（2026-11-23，C-11 缺陷分析）：新增 `GET /api/stats/defect-pareto`（`StatisticsService.GetDefectAnalysis`）+ 4 个结果类型/DTO ——
> 缺陷类型 Pareto（降序 + 单项占比 + **累计占比**）、按归属类别分布（字典缺失归 `Unknown`）、关键项不合格 Top N（按涉及批次数去重、带最近一条非空 `Basis`）；
> 口径：只统计**已出结论**批次、单位是**不合格件记录**、**Pareto 分母只算已分类数**（`codedDefects`），未分类单列成 `uncodedDefects`/`uncodedRate` 作为数据质量信号，
> 否则累计曲线永远到不了 100%；日期解析与区间保护抽成 `ResolveRange` 与 overview 共用，避免两处漂移。
> 前端 `/statistics` 新增 Pareto 横向条（累计到 80% 的「关键少数」用主色）、类别分布短条、关键项 Top N 表格，仍是内联 SVG 手绘不引图表库。
> 新增 6 项单测（`DefectAnalysisTests`），全量 **276/276** 通过
> v2.35（2026-11-23，竞品驱动 P1 五项）：① **缺陷类型字典**（`Defect`，新表 + Cube 后台 Menu 67 + `GET /api/defect` + `PieceValueDto.defectCode` 随 `DefectRecord.DefectCode` 落库与回填）；② **照片分类** `DefectPhoto.PhotoType`（`Defect/Package/Label/Batch`，空→`Defect`、非法→400，列表支持按类型过滤）；③ **关键项依据** `Basis`（方案项 → 单据快照 → 详情回填；报告不新增列，关键项在项目名单元格内折行「依据：xxx」）；④ **让步边界四字段**（`ConcessionScope` 必填 + `IsolationRequired` / `ExtraVerification` / `SupplierActionRequired`，落库并发变更日志，非让步一律清空）；⑤ **包装与标识检查模板**（纯前端 5 项一键带入）。数据模型走幂等增量脚本 `Doc/sql/19-defect-dict-and-concession-scope.sql`（**必须带 `-f 65001` 执行**，见 §7.3 踩坑）。新增 13 项单测，合计 270 项全通过。
> v2.34（2026-11-23）：修复进入「检验录入」页即报 `500 服务器内部错误`——根因是 `SyncController` 构造函数注入裸的 `ReceiptSyncOptions` / `MasterDataPullOptions`，而 `Program.cs` 只注册 `Configure<T>()`（容器内只有 `IOptionsMonitor<T>`，没有 `T`），控制器无法激活，`GET /api/sync/status` 抛 `InvalidOperationException` 被兜成 500；改为注入 `IOptionsMonitor<T>` 并在动作内取 `.CurrentValue`。前端 `getSyncStatus` 加 `suppressErrorMessage`（同步状态只是录入页的辅助提示，失败不弹全局红条、不阻断录入）。新增 `DependencyInjectionTests` 反射守卫（禁止控制器注入裸 `*Options`，并断言确实扫到了构造函数参数），合计 257 项全通过。
> v2.33（2026-11-23）：复检端点补前端出口与列表可见性——`GET /api/inspection-order` 的列表项新增 `InspectCount` / `OriginalOrderNo`（页面据此显示「次数」列并区分复检单）；检验查询页与报告页各加「发起复检」按钮，只对已锁定单开放，成功后直接跳 `/entry?orderId={新单}`。新增 1 项单测覆盖端点「同 RC 行已有未完成复检单 → 409 防并行两单」分支，合计 256 项全通过。
> v2.32（2026-11-23）：`POST /api/inspection-order` 的 `UpdateOrderId` 就地提交范围从 `Pending`/`InProgress` 扩展到 **`Draft`**——草稿提交不再「删草稿 + 新建单」（会把 `DefectPhoto`、`DefectRecord` 等子表打成孤儿），而是复用原单号就地重建子表；重建前先按**检验项名称**缓存 `DefectPhoto`，重建后按名称找到新 `InspectOrderItem` 并回写 `ItemId` 重挂（因为检验项是删后重建、`Id` 必然变化，而 `ItemName` 稳定）。前端录入页相应支持**录入阶段直接选缺陷照片**：因 `POST /api/defect-photo` 要求已存在单号，选图时先本地暂存 `File` + `objectURL` 缩略图，存草稿/提交拿到 `orderNo` 后自动 `flushPendingPhotos()` 批量上传，失败的照片留在待传队列可重试。新增 1 项单测，合计 255 项全通过。
> v2.31（2026-11-23）：接通「不合格处理」描述全链路——`PieceValueDto.description` → `DefectRecord`（按检验项 + 第几件，唯一索引 `OrderId+ItemId+PieceNo`）→ 详情 `pieces[].description` 回填；草稿续录由 `RemoveChildren` 先清旧描述再重建。修好原先 textarea 无 `v-model`、填不进去的半成品。新增 1 项单测，合计 254 项全通过。
> v2.30（2026-11-23）：修复 `POST /api/inspection-order/draft` 新建草稿撞 RC 行唯一索引返回 500——事务外加 `FindByRCAndLine` 查重，命中返回 409 并按「已有草稿 / 已有正式单」给出不同可读提示（见 §4.3）；前端 `saveDraftOrder` 的 `catch` 补 409 黄色提示（409 被全局拦截器静默）。新增 1 项单测，合计 253 项全通过。
> v2.29（2026-11-23）：录入页恢复「RC 搜索 → 列表选行带入」主入口（`GET /api/receipt/lookup` 重新成为前端主调用，详见 §5.1），带入后 RC / RC 行号 / 料号 / 供应商 / PO 行五个抬头字段锁定；前端删除「收货建单」菜单、路由与 `ReceiptView.vue`，后端 `POST /api/receipt` 与 `GET /api/receipt/lookup` 保留不变。纯前端变更，后端测试仍 252 项全通过。
> v2.28（2026-11-23）：新增匿名 `GET /health`（存活）与 `GET /health/ready`（DB 就绪，失败 503）；新增可配置、默认关闭的文件日志归档 Worker（`Iqc:LogArchive`）。新增 7 项单测，合计 252 项全通过。
> v2.27（2026-11-23）：新增 `GET /api/inspection-order/export` 检验台账导出——与列表查询共用 `BuildSearchExpression`，`FindCount` 算总数、`FindAll(..., skip=0, size≤5000)` 只取有限行，ClosedXML 生成 20 列可筛选 xlsx；无匹配 404、超限 400。新增 5 项单测，合计 245 项全通过。
> 关联文档：《04》页面结构与交互设计 §接口契约、《05》应用服务层设计、《03》数据模型  
> 约束基线：严格遵循本工作区 NewLife.Skills（`project-architecture` / `newlife-global-standards` / `cube-conventions` / `xml-comment-enrichment` / `testing-strategy`）



---

## 1. 定位与分层

Controller 层是**最薄的一层**，只做四件事：

1. 接收/校验 DTO（结构性校验，非业务规则）；
2. DTO ↔ 实体映射；
3. 调用 Service 层（`ReceiptService` / `SamplingService` / `InspectionJudger`）；
4. 组装响应 DTO 并映射 HTTP 状态码。

**判定逻辑一律不在 Controller 内实现**，全部委托 `InspectionJudger`（FR-04 单一事实源）。

```
前端(Vue3) → Controller(DTO 校验/映射) → Service(事务/编排/判定) → Entity(XCode)
```

### 与 Cube 后台共存

| 通道      | 路由方式                      | 注册点                    | 用途        |
| ------- | ------------------------- | ---------------------- | --------- |
| 业务 API  | 特性路由 `[Route("api/...")]` | `app.MapControllers()` | 前端 SPA 调用 |
| Cube 后台 | 约定路由                      | `app.UseCube(env)`     | 基础数据/系统管理 |

> **关键点**：`UseCube()` 只注册约定路由，**不会**注册特性路由。缺少 `app.MapControllers()` 时所有 `/api/*` 一律 404。二者顺序为先 `UseCube` 后 `MapControllers`。
>
> **MVC 版补充（2026-11-17）**：`NewLife.Cube.Core` 还需显式 `app.MapControllerRoute("{controller=CubeHome}/{action=Index}/{id?}")` —— 缺它则非区域控制器（`/Sso/Token` 等）全 404、裸访问 `/` 也 404。完整顺序见 §10.1。

---


## 2. 端点总览

三个端点均落在 `NewLife.IQC.Web/Controllers/Api/`，命名空间 `NewLife.IQC.Web.Controllers.Api`。

| 端点                                       | 方法       | 控制器 | 说明                                                            |
| ---------------------------------------- | -------- | --------------------------- | ------------------------------------------------------------- |
| `/api/inspect-plan?itemCode={code}`      | GET      | `InspectPlanController` | 查询物料默认已发布方案的适用项                                               |
| `/api/item-masters`                      | GET      | `ItemMasterController` | 物料主数据列表（启用项 + 关键字过滤）                                          |
| `/api/plan-binding`                      | GET      | `PlanBindingController` | 方案绑定看板：方案库（含引用计数）+ 全部料号的绑定现状（供后台 `/Basics/InspectPlanBinding`） |
| `/api/plan-binding/publish`              | POST     | `PlanBindingController` | 发布方案版本（本行 `Published`，同编码其它已发布版本自动 `Freezed`）                  |
| `/api/plan-binding/bind`                 | POST     | `PlanBindingController` | 批量设置料号默认方案（`planId=0` 解绑；任一条非法则整批不落库）                         |
| `/api/plan-binding/rebind`               | POST     | `PlanBindingController` | 按版本批量换绑（引用原版本的全部料号切到目标版本）                                     |
| `/api/dimension-spec/template`           | GET      | `DimensionSpecController` | 下载尺寸规格长表 Excel 模板（含示例行与填写说明，见《14》）                            |
| `/api/dimension-spec/import`             | POST     | `DimensionSpecController` | 上传长表 xlsx 导入（multipart `file`；逐行校验、整批落库、错误行反馈）                  |
| `/api/dimension-spec/sources`            | GET      | `DimensionSpecController` | 已有规格的源料号列表（规格数 + 测量模板标题）                                            |
| `/api/dimension-spec/rows?itemCode=`     | GET      | `DimensionSpecController` | 源料号规格行（页面勾选复制项目）                                                        |
| `/api/dimension-spec/copy`               | POST     | `DimensionSpecController` | 从源料号复制到多目标（勾选项目 / 覆盖·跳过·报错 / 连带测量模板）                          |
| `/api/dimension-spec/export?itemCode=`   | GET      | `DimensionSpecController` | 导出单料号规格 xlsx（改料号后再导入）                                                    |
| `/api/plan-resolve/missing-specs?itemCode=` | GET   | `PlanResolveController` | 缺规格预检：测量模板适用但规格缺失/停用的测量项清单（Doc/18 P2；续录/继续检验场景补录面板用）        |
| `/api/dimension-spec/quick`              | POST     | `DimensionSpecController` | 就地补录尺寸规格（检验录入页弹窗；一次一料号全部缺项，偏差↔上下限互推，整批落库；Doc/18 P2）       |
| `/api/dimension-spec/spec-families`      | GET      | `DimensionSpecController` | 规格族下拉数据源（补录面板「归入规格族」；Doc/18 P2）                                   |
| `/api/dimension-spec/family-reference`   | GET      | `DimensionSpecController` | 同规格族其他料号的已录规格（补录面板参照，不作默认；Doc/18 P3）                              |
| `/api/dimension-spec/stats`              | GET      | `DimensionSpecController` | 规格维护统计条（落在规格导入自建页顶部；Doc/18 §4.3）                                     |
| `/api/gauge/options`                     | GET      | `GaugeController` | 量具下拉数据源：启用且在用的量具 + 校准状态徽标口径（Doc/19 C-6；EnterResult）             |
| `/api/gauge/stats`                       | GET      | `GaugeController` | 量具台账统计条：在用 / 30 天内到期 / 已过期（Doc/19；ConfigurePlan）                       |
| `/api/change-log`                          | GET      | `ChangeLogController` | 变更日志分页查询（FR-11，C3；时间窗口默认 7 天、上限 366 天） |
| `/api/change-log/options`                  | GET      | `ChangeLogController` | 对象类型与各类型留痕字段清单（页面下拉用） |
| `/api/change-log/history`                  | GET      | `ChangeLogController` | 单对象的变更历史（详情页追溯，默认 50 条） |
| `/api/supplier-contact`                   | GET      | `SupplierContactApiController` | 供应商联系人看板：供应商列表（含联系人统计）+ 选中供应商的联系人（C2） |
| `/api/supplier-contact`                   | POST     | `SupplierContactApiController` | 新增/更新联系人（`id=0` 新增；主联系人互斥、首个自动设主） |
| `/api/supplier-contact/{id}`              | DELETE   | `SupplierContactApiController` | 删除联系人（删主联系人自动移交） |
| `/api/workbench/summary`                   | GET      | `WorkbenchController`   | 工作台汇总数字：待检 / 检验中 / 草稿 / 待审核 / 本周不合格 / 待发送报告（C1） |
| `/api/stats/overview`                      | GET      | `StatisticsController`  | 统计分析概览：总体指标 + 时间趋势 + 供应商 / 物料排行（B4 / FR-10） |
| `/api/stats/defect-pareto`                 | GET      | `StatisticsController`  | 缺陷类型 Pareto + 类别分布 + 关键项不合格 Top N（C-11） |
| `/api/defect-photo`                      | POST/GET | `DefectPhotoController` | 缺陷照片上传 / 列表（逐件级，可多张）                                          |
| `/api/defect`                       | GET      | `DefectApiController` | 启用的缺陷类型列表（录入页不合格处理区下拉；只读，维护在 Cube 后台）                          |
| `/api/defect-photo/{id}/file`            | GET      | `DefectPhotoController` | 取照片字节（供缩略图/原图）                                                |
| `/api/rectification`                     | GET      | `RectificationController` | 某张检验单的整改记录（C-10；含单据摘要 + `Items`）                              |
| `/api/rectification/pending`             | GET      | `RectificationController` | 该 RC 行下未闭环的整改（复检/继续检验时提示上一批遗留问题）                              |
| `/api/rectification`                     | POST     | `RectificationController` | 登记 / 修改整改（`Id=0` 新增；只能挂拒收或让步单，快照服务端填）                          |
| `/api/rectification/{id}/verify`         | POST     | `RectificationController` | 下批验证（`Pass` 闭环 / `Fail` 继续跟踪；批号必填）                                |
| `/api/inspection-order`                  | POST     | `InspectionOrderController` | 提交检验单（含逐件值），服务端判定并落库；带 `UpdateOrderId` 时对已有草稿/待检验/检验中单就地提交（保留单号与照片） |
| `/api/inspection-order`                  | GET      | `InspectionOrderController` | 检验单列表查询（四维筛选 + 分页，按创建时间倒序）                                    |
| `/api/inspection-order/draft`            | POST     | `InspectionOrderController` | 中途存草稿（落库但不判定，状态置 Draft）                                       |
| `/api/inspection-order/{id}/disposition` | POST     | `InspectionOrderController` | 审核/处置（Accept/Reject/Concession + 批准人），锁定检验单（FR-06/FR-07，决策 A） |
| `/api/inspection-order/{id}`             | GET      | `InspectionOrderController` | 草稿续录/详情回填：返回 `InspectionOrderSubmitDto`（含逐件值），供录入页还原网格        |
| `/api/inspection-order/{id}`             | DELETE   | `InspectionOrderController` | 删除草稿（仅 `Status=Draft` 可删；已提交/已处置 409）                         |
| `/api/report`                            | POST     | `ReportController` | 生成检验报告（按 OrderId 汇总，不持久化）                                     |
| `/api/report/{orderId}`                  | GET      | `ReportController` | 获取检验报告                                                        |
| `/api/report/send`                       | POST     | `ReportController` | 发送检验报告（FR-08，B3：两段式预检→确认，落 `SendLog`，渠道可插拔）                     |
| `/api/integrations/receipts`             | POST     | `IntegrationController` | 外部接口：推送收货单生成检验单（API-00 外部凭证版；AppId/Token + `ApiLog`；内部同功能端点 `POST /api/receipt` 走会话 + `IqcPermission`） |
| `/api/receipt`                           | POST     | `ReceiptController` | 推送收货单，自动生成检验单与逐件网格                                            |
| `/api/receipt/lookup`                    | GET      | `ReceiptController` | 按 RC 号查询已落库收货单抬头与行（录入页「RC 搜索 → 列表选行带入」主入口；404 由前端黄条提示）                    |
| `/api/receipt/query`                     | GET      | `ReceiptController` | 收货单查询页（全员只读，仅登录即可）：收货单号/供应商编码/料号（经收货单行）三条件模糊 + 分页，每行附带全部关联检验单（含复检多张），见 §5.x |
| `/api/sync/receipts`                     | POST     | `SyncController` | 内部接口：手动拉取 ERP/OA 收货单并生成待检验单（API-07 拉取模式；`CreateOrder` 权限）        |
| `/api/sync/suppliers`                    | POST     | `SyncController` | 内部接口：手动拉取供应商主数据（API-08；`ConfigurePlan` 权限）                            |
| `/api/sync/item-masters`                 | POST     | `SyncController` | 内部接口：手动拉取物料主数据（API-09；`ConfigurePlan` 权限）                              |
| `/api/sync/status`                       | GET      | `SyncController` | 内部接口：拉取配置是否就绪 + 三条链路上次水位与摘要                                    |
| `/api/report/supplier`                   | GET      | `ReportController` | 供应商只读报告（按 SupplierCode 精确隔离，PO Line 层级，不含 Sequence/逐件/内部判定）             |
| `/api/integrations/suppliers`            | POST     | `IntegrationController` | 外部接口：供应商主数据批量 Upsert（FR-09 API-02，A2）                              |
| `/api/integrations/item-masters`         | POST     | `IntegrationController` | 外部接口：物料主数据批量 Upsert（FR-09 API-03，A3）                               |
| `/api/integrations/results`              | GET      | `IntegrationController` | 外部接口：检验结果查询（FR-09 API-04，A4；至少一个过滤条件 + 分页上限 200）                |
| `/api/integrations/receipts/cancel`      | POST     | `IntegrationController` | 外部接口：收货单取消（FR-09 API-05，A5；整单作废 + 幂等）                             |
| `/api/integrations/receipts/pull`        | POST     | `IntegrationController` | 外部接口：主动拉取收货单（API-07，拉取模式；外部系统触发本系统去 ERP 取数）                     |
| `/api/integrations/suppliers/pull`       | POST     | `IntegrationController` | 外部接口：主动拉取供应商主数据（API-08，拉取模式；Upsert 与 API-02 同源）                     |
| `/api/integrations/item-masters/pull`    | POST     | `IntegrationController` | 外部接口：主动拉取物料主数据（API-09，拉取模式；Upsert 与 API-03 同源）                       |
| `/api/inspection-order/{id}/recheck`     | POST     | `InspectionOrderController` | 复检单生成（§4.3，A5；`InspectCount+1`、`OriginalOrderNo` 指回原单；前端查询页/报告页均可触发）             |
| `/api/integration-log`                   | GET      | `IntegrationLogController` | 接口日志分页查询（FR-09-02，B1；时间窗口默认 7 天、上限 90 天）                      |
| `/api/integration-log/{id}`              | GET      | `IntegrationLogController` | 日志详情 + 重放链（B1）                                              |
| `/api/integration-log/{id}/replay`       | POST     | `IntegrationLogController` | 手工重放（B1；允许重放已成功调用，写新日志并挂 `SourceLogId`）                     |
| `/api/report/{orderId}/export`           | GET      | `ReportController` | 导出单份报告文件（B2；`format=xlsx\|pdf`、`lang=zh-CN\|en-US`）              |
| `/api/report/export`                     | POST     | `ReportController` | 批量导出为 zip（B2；单次上限 50 份，脏单号跳过不整体失败）                          |
| `/api/inspection-order/export`           | GET      | `InspectionOrderController` | 检验台账导出（与列表同筛选，单张 xlsx，单次上限 5000 行）                         |
| `/api/auth/me`                           | GET      | `AuthController` | 当前登录用户 + 业务权限点集合（前端按钮显隐用；登录即可读，不标 `IqcPermission`）           |
| `/health`                                | GET      | `HealthController` | 匿名存活探针（不查依赖，恒 200）                                            |
| `/health/ready`                          | GET      | `HealthController` | 匿名就绪探针（查 DB，失败 503）                                             |

### 2.1 外部系统接口认证（A1，2026-11-16）

`api/integrations/*` 为外部系统专用通道，**不走 Cube 会话认证**，改用 appId + Token + IP 白名单：

- 请求头：`X-IQC-AppId`、`X-IQC-Token`（常量定义于 `ExternalApiAuthenticator`）。
- 配置节点：`Iqc:ExternalApi`（三份 appsettings 均有），含 `Enabled`、`RequireIpWhitelist`、`AllowedIps`、`Accounts`（appId→Token）。
- IP 白名单支持精确 IPv4 与 CIDR（如 `10.0.0.0/8`），`*` 表示不限；开发环境 `RequireIpWhitelist=false` 便于联调，生产必须开启并填实际内网 IP。
- 生产部署前必须替换 `Accounts` 中的 `CHANGE_ME_EXTERNAL_API_TOKEN` 占位符，并限制 appsettings 文件权限。
- 过滤器 `[ExternalApiAuth]` 放在控制器上；不与 `EntityAuthorize`/`IqcPermission` 叠加（否则会被 Cube 登录态拦截）。
- 反向代理后部署须启用 `Iqc:ForwardedHeaders:Enabled=true` 并把代理 IP 列进 `KnownProxies`（`Program.cs` 已支持，默认关）；否则 IP 白名单拿到的是代理地址。详见《12》§1.2。
- Upsert 保护边界：物料 `DefaultSupplierCode` 等本地质量字段、供应商 `SupplierContact` 均不被同步覆盖。

> **路由必须写死 kebab-case**。`[Route("api/[controller]")]` 的 `[controller]` 令牌取的是**类名原文**（`InspectPlanController` → `/api/InspectPlan`），与《04》约定的 `/api/inspect-plan` 不符。三个控制器均已改为显式模板。

### 2.2 A4 / A5 外部接口与复检（2026-11-16）

#### GET /api/integrations/results（A4 · FR-09 API-04）

外部系统只读查询检验结论，走 `[ExternalApiAuth]`。

| 查询参数 | 说明 |
|---|---|
| `orderNo` / `rcNumber` / `poNumber` / `poLineNo` / `supplierCode` | 均为**精确匹配**（与内部 `/api/inspection-order` 的模糊查询刻意区分） |
| `dateFrom` / `dateTo` | 按 `CreateTime` 区间 |
| `pageIndex` / `pageSize` | 默认 1 / 20，`pageSize` **上限 200** |

约束与设计取舍：

1. **至少一个过滤条件**——全部为空等于全表扫描，直接 `400`，避免外部系统误拉全库。
2. **只暴露整批结论层级**——`ExternalInspectionResultDto` 不含逐件实测值、`SequenceNo` 细节判定、关键项标记与不合格原因，与供应商端口径一致（详细数据仍走报告端点）。
3. 过滤逻辑落在 `InspectionOrder.SearchForIntegration(...)`（`.Biz.cs`），Controller 不拼 `WhereExpression`；分页沿用项目既有手写 Skip/Take 方案（见 §2 与《02》§10 设计决策）。

#### POST /api/integrations/receipts/cancel（A5 · FR-09 API-05）

```json
{ "rcNumber": "RC20261116001" }
```

- 收货单不存在 → `404`；`rcNumber` 为空 → `400`。
- 命中后 `InspectionOrder.VoidByRCNumber` 把该 RC **全部**关联检验单置 `Status=Voided` + `IsLocked=true` + `Disposition=Voided`，`Receipt.Status` 同步置 `Voided`。
- **幂等**：已作废的检验单被跳过，重复调用不报错，`affectedOrders` 返回本次实际变更数（第二次为 0）。
- 取消原因暂不落库（`Receipt` 无备注字段），待 B1 接口日志统一记录，因此请求体**不提供** `Reason` 字段。

#### POST /api/inspection-order/{id}/recheck（A5 · §4.3）

内部端点，走 `[IqcPermission(SubmitOrder)]`（不是外部接口）。

前置校验（任一不满足即 `409`）：

| 条件 | 拒绝原因 |
|---|---|
| `Status == "Voided"` | 已作废的检验单不能复检 |
| `IsLocked == false` | 未完成的单直接继续录入/提交，无需复检 |
| 同 RC Line 已存在更新的未完成单 | 已存在未完成的复检单，须先完成 |

生成规则（`RecheckService.CreateFromOrder`，事务包裹）：

1. `InspectCount = 同 RC Line 最大次数 + 1`，**下限 2**（首检为 1）；
2. `OriginalOrderNo` 指回原单，形成可追溯的复检链；
3. 逐项复制检验标准快照（含 `FromPlan` / `Custom` 来源标记与检具），保证复检口径与原单一致；
4. 逐件网格按原抽样数重建并**清空实测值**，`PassFail=None` 待录入；
5. 返回 `RecheckResultDto`（`OrderId` / `OrderNo` / `InspectCount` / `OriginalOrderNo`）。

> `OriginalOrderNo` 是 A5 新增字段（`Model.xml` → `xcode Model.xml` 重新生成）。XCode 重新生成会保留 `.Biz.cs` 手写方法，勿手改生成文件。

**前端出口（v2.33，2026-11-23）**：A5 落地后一直只有端点没有页面，用户看到「如需重检请走复检流程」却点不出动作。现补两处入口，均只对已锁定单调开放：

| 位置 | 触发条件 | 行为 |
|---|---|---|
| 检验查询页 `/history` 操作列 | `isLocked && status !== 'Voided'` | 二次确认 → `POST {id}/recheck` → 跳 `/entry?orderId={新单 Id}` |
| 报告页 `/report/:orderId` 顶栏 | `status === 'Completed'` | 同上；看报告当场就能重检 |

`409` 被全局拦截器静默（见 §7 错误约定），因此两个入口都在 `catch` 里单独判断 409 并弹后端 `message`，避免用户只看到「什么都没发生」。列表 DTO 同时补 `InspectCount` / `OriginalOrderNo`，页面新增「次数」列（`>1` 橙色标签），让复检链在列表里可见。


### 2.3 接口日志与手工重放（B1，2026-11-16）

#### 写入：`[ApiLog]` + `ApiLogFilter`

`IntegrationController` 挂 `[ApiLog]`，每次调用自动落 `ApiLog` 一行：

| 字段 | 取值 |
|---|---|
| `ApiName` | `Integration.{动作名}`（如 `Integration.Suppliers`），用于分组统计 |
| `RequestPath` | 路径 + 查询串（≤300） |
| `HttpMethod` / `AppId` / `CallerIp` | 来自请求头 `X-IQC-AppId` 与连接信息 |
| `StatusCode` / `Result` | `Success`（<400）或 `Fail`（≥400 或抛异常） |
| `RequestBody` | 入参摘要（截断 2000，展示用） |
| `ReplayPayload` | **完整入参原文**（`ntext`，≤512 KB；超限留空即不可重放） |
| `IsReplay` / `SourceLogId` / `Operator` | 原始调用为 `false` / `0` / `null`；重放行指回源日志并记录操作人 |

实现要点（易踩坑）：

1. 过滤器是 **`IAsyncResourceFilter`**，不是动作过滤器——只有资源过滤器在**模型绑定之前**执行，`Request.EnableBuffering()` 才来得及生效；动作过滤器阶段请求体已被读取，取不到原文。
2. 序列化的请求体在读取后**复位 `Position=0`**，否则后续绑定/重放会读到空流。
3. **认证失败（401）不写日志**：认证在授权过滤器阶段短路，请求进不到资源过滤器。这是有意取舍——若为未认证请求写库，垃圾请求可被用来放大数据库写入；认证稽核应看网关或 Cube 登录日志。
4. `Length="-1"` 在 MSSQL 上生成 **`ntext`**（不是 `nvarchar(max)`），故不能对该列做 `LEN()` 等函数运算；宿主首次启动会自动迁移加列与 `IX_ApiLog_SourceLogId` 索引。

#### 查询：`GET /api/integration-log`

- 过滤：`apiName` / `appId` / `result`（精确）、`path`（模糊）、`isReplay`、`dateFrom` / `dateTo`。
- **时间窗口必填**：未给默认最近 7 天；区间超 90 天直接 `400`（日志表增长快，不做全表扫描）。
- 分页上限 200；列表**不统计重放次数**（避免 N+1），重放链在详情端点返回。
- 权限：`[IqcPermission(SystemAdmin)]`——日志含调用方入参与 IP，属运维敏感数据。

#### 重放：`POST /api/integration-log/{id}/replay`

- **进程内重放，不走 HTTP 回环**：直接调用被重放端点的同一段 Service / Biz 代码（`IntegrationReplayService`），既不绕业务规则，也不需要为回环请求特殊放行 IP 白名单。
- **允许重放已成功的调用**（2026-11-16 决策）：每次重放新增一条 `IsReplay=1` + `SourceLogId=源Id` 的日志，形成重放链；重复重放同一源单会留下多条记录。
- 每次重放都会调用 `log.Insert()`；若原请求是 GET，则复用 `RequestPath` 上的查询串重新解析。
- 返回 409 的两种情形：该路径不支持重放（400）；非查询类端点缺少完整 `ReplayPayload`（409「无法重放」）。
- 取消类重放若目标收货单已消失 → `success=false` + `statusCode=404`（HTTP 仍 200，因为重放动作本身执行成功）。

**前端页面（P2-5，2026-11-20）**：`/integration-log`（Vue 页，菜单「接口日志」仅管理员可见；路由 `meta.adminOnly` + 守卫，后端仍以 `SystemAdmin` 为权威）。

- 筛选：调用时间（默认近 7 天，页面选「含截止日」由前端顺延一天再传 `dateTo`，因为后端 `dateTo` 语义是**不含**）、接口名（精确）、调用方 AppId（精确）、路径（模糊）、结果、只看重放。
- 列表：时间 / 接口 / 方法 / 路径 / 调用方（AppId + IP）/ 耗时 / 结果（含状态码）/ 来源（原始 or `重放 #源Id`）/ 操作。
- 详情抽屉：主体信息 + **入参、出参原文**（JSON 美化，非 JSON 如异常堆栈原样展示）+ **重放链**表格。
- 重放：行内按钮与抽屉底部都可触发，先二次确认（明确写出「会真实写业务数据」）；成功/失败按 `success` 给绿/黄提示并带新日志编号；`409` 单独提示「未保存完整入参，无法重放」。`canReplay=false` 的行按钮禁用并带原因 tooltip。

### 2.4 报告导出（B2，2026-11-17）

#### 端点

| 端点 | 说明 |
|---|---|
| `GET /api/report/{orderId}/export?format=xlsx\|pdf&lang=zh-CN\|en-US` | 单份导出，`Content-Disposition` 带 `{OrderNo}.{ext}` |
| `POST /api/report/export` body `{ orderIds, format, language }` | 批量导出为 zip，文件名 `IQC-Reports-yyyyMMddHHmmss.zip` |

权限统一 `[IqcPermission(ViewReport)]`，与结构化报告同源同权限；数据来源同为 `BuildReport`，避免"屏幕看到的"与"导出的"出现两套口径。前端 `/history` 单份走行内「查看报告」，批量走勾选列 + 工具栏按钮（2026-11-21 接入，跨页勾选、中英可选、单次 ≤50 份）。

#### 库选型（许可硬约束）

| 用途 | 库 | 许可 | 说明 |
|---|---|---|---|
| Excel | ClosedXML 0.105.1 | MIT | 无门槛 |
| PDF | PDFsharp **6.1.1** | MIT | **必须锁 6.1.x**：6.2 起引入 `PdfSharpLicense` 校验，未注册直接抛 `PdfSharpLicenseException` |

**明确不用**：QuestPDF（2026-07 起为 source-available 商业许可，免费仅限年收入 <100 万美元且**公共部门与上市公司一律不符合**）、iText（AGPL，闭源商用需买授权）。给制造企业客户私有化部署时，这两者都会把许可风险转嫁给交付方。

#### 中文字体

PDFsharp 不会自动嵌入中文字体，必须提供 `IFontResolver`（`ReportFontResolver`）：

- 只接受**单文件 TTF**，刻意跳过 `.ttc`（TrueType Collection 在 PDFsharp 下解析不可靠，取错子字体会画成乱码）。
- 候选顺序：`IQC_REPORT_FONT` 环境变量 → `simhei.ttf` → `simkai.ttf` → `simfang.ttf` → `Deng.ttf` → Linux 文泉驿/AR PL。
- 全找不到时抛 `IqcBusinessException` → 400，提示"服务端未找到可用的中文字体（TTF）"，而不是吐一个空白 PDF。

#### 排版要点（PDF）

- A4 纵向、边距 36pt、11 列固定列宽（合计 514pt ≤ 可用 523pt）；列序与 Excel 完全一致。
- **表头与单元格都逐字折行**：中文没有空格，不能按空格切分，只能按 `MeasureString` 累加；表头不折行会溢出到相邻列（英文 `Specification / Tolerance` 实测会压到 `Category` 上）。
- 抬头标签列宽按语言区分（中文 68pt / 英文 94pt）：`Inspection Count`、`Batch Disposition` 在 68pt 下会压到取值。
- 分页时自动重复表头；页码在所有内容画完后 `Finish()` 释放当前 `XGraphics`，再用 `Append` 模式追加——否则 PDFsharp 抛 `An XGraphics object already exists for this page`。
- 不合格行整行标红（PDF `Firebrick` / Excel 字体红），打印后便于定位。

#### 水印（P2-4，2026-11-20）

口径：**检验单号 + 件号（物料编码）+ 生成时间**，两种格式内容完全一致（`ReportWatermark` 统一拼装，导出器不再各写一份，否则同一单号的 PDF 与 Excel 会出现两套溯源标识）。

| 格式 | 落点 | 实现要点 |
|---|---|---|
| PDF | 每页整页斜向水印（-30°、灰度 `#666`、不透明度 40/255） | 在 `StartPage()` 里**先于正文**绘制：PDFsharp 按调用顺序写内容流，先画的在下层，正文自然压在水印上；旋转/平移是画布状态，必须 `Save()`/`Restore()` 还原，否则后续所有正文跟着转 -30° |
| Excel | **页眉**（`PageSetup.Header.Center`） | 不能写单元格：会污染数据区（被筛选、复制、`Ctrl+A` 选中）。页眉在每张打印页自动重复，正好满足「每页都有水印」；**普通视图看不到，打印预览/打印才可见**（ClosedXML 会同时写入 odd/even/first 三套页眉） |

- 水印只含代码与时间、无自然语言，因此**不进 `ReportText` 字典**；将来若要加「内部资料」这类可翻译文案再补键。
- 单号或件号缺失时该段自动略去（不打空行、不产生连续分隔符）。
- 生成时间与页脚「生成时间」共用同一个 `DateTime`：`Build(report, language, generatedAt = null)` 新增可空参数，分两次取 `DateTime.Now` 会出现水印 09:30、页脚 09:31 这种自相矛盾的报告；参数同时让单测能固定时间做断言。
- 回归防线：PDF 断言内容流里存在 `/ca 0.1`（全文唯一使用半透明填充的绘制就是水印，能挡住「忘画」与「透明度丢失变黑块」两类回归）；Excel 直接解压 `xl/worksheets/sheet1.xml` 断言 `oddHeader` 含水印文本，并反向断言单元格里**没有**该文本。

#### 多语言

`ReportText` 用静态字典（`zh-CN` / `en-US`）而非 `.resx`：同一进程内要按请求切换语言，字典最直接；未知键返回键名本身，便于发现漏配。冒号也随语言切换（中文全角「：」/ 英文半角「: 」）。

#### 校验状态

- Excel：`PK` 魔数 + 用 ClosedXML 反向打开断言单元格文本（含单号、项目名、结论）。
- PDF：`%PDF` 魔数 + 尾部 `%%EOF`；另用 PyMuPDF 提取文本与渲染图片做人工比对（中英文各一版），确认无溢出/断词。
- 水印：文案口径 2 例（三要素齐全 / 缺单号缺件号不产空行）+ Excel 页眉 1 例 + PDF 透明度 1 例。
- 水印实测（2026-11-20，导出样张后解压内容流核对，非渲染出图）：每页**第一个绘制块**就是水印 —— `0.866 0.5 -0.5 0.866 297.64 420.945 cm`（平移到页心 `595.28/2, 841.89/2` 并旋转 30°）、`0.4 0.4 0.4 rg` + `/GS0 gs`（灰度 + 透明），`/F0 26` 画单号、`/F0 12` 画件号与时间，正文随后绘制；2 页样张**每页各 1 次**，页码仍走独立的 Append 流。
- **未做渲染出图**：本机无 pdf 光栅化工具（`pdftoppm` / Ghostscript / `mutool` 均无），水印的浓淡观感与表格可读性需人工打开导出件确认；样张见 `.workbuddy/tmp/c4-watermark/`（临时目录，可删）。
- 批量：zip 条目数正确、重名自动加 `(2)` 序号、不存在的单号跳过。

---

## 2.5 两种对接形态：推送（ERP→IQC）与拉取（IQC→ERP 取数），2026-11-19

### 概念澄清

「双向」指的是**数据怎么进来**有两条路，不是「进来 + 推回去」：

| 形态 | 谁主动 | 链路 | 端点 | 落地时间 |
| --- | --- | --- | --- | --- |
| **推送模式** | ERP/OA | 上游调 IQC 接口，把数据推过来 | `POST /api/integrations/receipts` 或内部 `POST /api/receipt`（收货单）、`/api/integrations/suppliers`、`/api/integrations/item-masters`、`/api/integrations/receipts/cancel` | A1～A5（既有） |
| **拉取模式** | IQC | 本系统按水位调上游接口取数 | 外部触发：`/api/integrations/receipts/pull`、`/suppliers/pull`、`/item-masters/pull`；内部触发：`/api/sync/receipts`、`/suppliers`、`/item-masters` | 本轮新增（API-07 / API-08 / API-09） |

两条路都**只往 IQC 里写**，不存在「IQC 把检验结果推回 ERP」的链路 —— ERP 要看结果走 `GET /api/integrations/results`（API-04）主动查即可。

> **编号说明**：《01》§405 已把 **API-06** 定义为「检验结果回传 ERP（二期，IQC → 外部）」，此号不可挪用。
> 因此拉取模式顺延为 **API-07 收货单 / API-08 供应商 / API-09 物料**，与既有 API-00～API-05 不冲突，
> 也保留 A6/A7/A8 的批次叫法（批次号 ≠ 端点号）。

### 为什么补拉取

推送模式要求 ERP/OA 能调到本系统（内网互通、上游肯改造）。现实里常见两种情况：
一是上游只能提供查询接口（REST/JSON），不愿意为 IQC 单开推送；
二是补数据时希望由 IQC 自己控制节奏。拉取模式把主动权交给 IQC，两种模式可同时启用，
落库口径完全一致（见下）。

### 上游契约（本系统作为客户端）

三个拉取端点形状完全一致（`since` + `pageIndex` + `pageSize`，响应 `{ total, items }` 或裸数组），
差别只在路径与元素字段，公共件收敛在 `RestPullHelper`：

| 拉取对象 | 配置路径 | 元素类型 | 上游应返回 |
| --- | --- | --- | --- |
| 收货单 | `Iqc:ReceiptSync:PullPath`（默认 `/api/iqc/receipts`） | `ReceiptSyncItem`（含 `lines`） | 收货单抬头 + 行 |
| 供应商 | `Iqc:MasterDataPull:SupplierPath`（默认 `/api/iqc/suppliers`） | `SupplierSyncItem` | 供应商编码/名称/启停 |
| 物料 | `Iqc:MasterDataPull:ItemMasterPath`（默认 `/api/iqc/item-masters`） | `ItemMasterSyncItem` | 物料编码/名称/规格/单位/**物料组**（`itemGroup`，Doc/18 P1 归族用，可选） |

供应商与物料的元素类型**直接复用推送模式的契约**（`SupplierSyncItem` / `ItemMasterSyncItem`）——
同一份数据不该因为方向不同定义两套字段；上游推过来的行与本系统拉回来的行结构一致。

```
GET {Iqc:ReceiptSync:BaseUrl}{PullPath}?since=2026-11-19T10:00:00&pageIndex=1&pageSize=50
X-IQC-AppId: {AppId}
X-IQC-Token: {Token}
```

响应接受两种形态（忽略大小写，camelCase / PascalCase 均可）：

```json
{ "total": 1, "items": [ { "rcNumber": "RC001", "poNumber": "PO1", "supplierCode": "S001",
  "receivedQty": 100, "receiptDate": "2026-11-19T09:00:00", "externalReceiptId": "EXT-1",
  "lines": [ { "rcLineNo": 1, "poLineNo": "10", "sequenceNo": 1,
               "itemCode": "M001", "orderQty": 100, "receivedQty": 100 } ] } ] }
```

或裸数组 `[ { ... } ]`（不分页时）。非 2xx 视为链路失败。

### 与推送模式共用一套建单口径

`ReceiptService.Import(ReceiptSyncItem)` 是唯一入口：

- 推送模式：`ReceiptSubmitDto.ToSyncItem()` → `Import(...)`
- 拉取模式：上游 JSON → `ReceiptSyncItem` → `Import(...)`

幂等键（`ExternalReceiptId`）、方案冻结、抽样 5/3/1、跨实体事务全部走 `GenerateFromReceipt`，
两条路不会各写一套导致「推来的单和拉来的单行为不一样」。`Source` 字段区分来源（`Api` / `Sync` / `Manual`）。

主数据同理：拉取回来后调 `MasterDataSyncService.SyncSuppliers/SyncItemMasters`，
与 API-02/03 推送走同一段 Upsert —— 自然键（`SupplierCode` / `ItemCode`）幂等、
供应商联系人（`SupplierContact`）与物料本地质量字段（默认供应商等）不会被覆盖。

### 水位与幂等

- 水位落 `SysParam`，不新增表，三条链路各有自己的键（一个坏了不至于让另一个也停）：
  `ReceiptSync.LastSyncTime`、`SupplierPull.LastSyncTime`、`ItemMasterPull.LastSyncTime`
  （均 `yyyy-MM-dd HH:mm:ss.fff`）+ 各自 `LastSummary`。
- 水位 = **本次拉取开始时刻**，每次回退 `OverlapMinutes`（默认 10）分钟，靠单号幂等去重 —— 宁可重拉，不可漏单。
- 幂等顺序：先按 `RCNumber` 查重（上游未给 `ExternalReceiptId` 时也不会撞唯一索引），再走实体内置 `ExternalReceiptId` 幂等。
- 失败处理：单据级失败（缺检验方案等）只计数 + 收集明细，不中断整批，**水位照常推进**（否则一条坏单会永久卡死链路）；链路级失败（HTTP 非 2xx、超时）**不推进水位**，下次重试。
- 补拉：`since` 可显式指定时间段，用于补齐历史与排障。

### 配置（`appsettings.json`；`appsettings.{Environment}.json` 可覆盖 `BaseUrl`/`Token`）

| 节点 | 关键项 | 默认 | 说明 |
| --- | --- | --- | --- |
| `Iqc:ReceiptSync` | `Enabled` / `BaseUrl` / `PullPath` / `AppId` / `Token` | `false` / 空 | `Enabled=false` 只保留手动触发；`BaseUrl` 为空时手动触发返回「未配置」而非 0 条 |
| 〃 | `PageSize` / `InitialSinceDays` / `OverlapMinutes` / `IntervalMinutes` / `TimeoutSeconds` / `MaxSampleCount` / `MaxPages` | 50 / 7 / 10 / 30 / 30 / 10 / 200 | `MaxSampleCount` 与 API-00 建单同口径 |
| `Iqc:MasterDataPull` | `Enabled` / `BaseUrl` / `SupplierPath` / `ItemMasterPath` / `AppId` / `Token` | `false` / 空 / `/api/iqc/suppliers` / `/api/iqc/item-masters` | 主数据拉取；主数据变更不频繁，默认间隔 60 分钟 |
| 〃 | `PageSize` / `InitialSinceDays` / `OverlapMinutes` / `IntervalMinutes` / `TimeoutSeconds` / `MaxPages` | 100 / 7 / 10 / 60 / 30 / 100 | 量级远小于收货单，页大小取 100 |

定时任务两个独立 `BackgroundService`：`ErpReceiptPullWorker`（延迟 30s 首轮、默认 30 分钟）与
`ErpMasterDataPullWorker`（延迟 90s 首轮、默认 60 分钟，一轮里先供应商后物料，单条失败不影响另一条）；
未启用时每分钟只看一眼配置（支持热更新，改完不必重启）；异常只记日志不退出宿主。

### 权限与日志

- 内部端点 `/api/sync/*`：`[EntityAuthorize]` + `IqcPermission`（收货单 `CreateOrder`、主数据 `ConfigurePlan`、状态 `EnterResult`）。
  前端按钮走内部端点，是因为 SPA 只持登录 Cookie，不该再存一套外部接口凭证。
- 外部端点 `/api/integrations/{receipts,suppliers,item-masters}/pull`：`[ExternalApiAuth]` + `[ApiLog]`，与其余外部接口同口径可追溯、可重放。

### 后台运维页 `/Basics/DataPull`（「主数据拉取」）

前端录入页曾把「同步收货单」按钮放在阶段一顶部；**2026-12-04 架构定调：对接以 ERP 主动推送 IQC 为主，IQC 不在前端主动拉 ERP——按钮已移除**（`api/sync.ts` 删除，`/api/sync/*` 端点保留）。三条链路的手动触发由本运维页统一承接。

| 项 | 实现 |
| --- | --- |
| 控制器 | `NewLife.IQC.Web/Areas/Basics/Controllers/DataPullController.cs`，`[BasicsArea]` + `[Menu(65, true, Icon="fa-cloud-download")]` + `[DisplayName("主数据拉取")]` |
| 渲染 | `Controller` + `ContentResult` **直出内联 HTML/CSS/JS**（工程内无 Razor 视图目录，不引入视图引擎）；`[EntityAuthorize]` 兜底鉴权 |
| 交互 | 三张卡片（收货单 / 供应商 / 物料）+ 本次操作结果区；`GET /api/sync/status` 渲染水位，按钮 `POST /api/sync/{receipts|suppliers|item-masters}` |
| 结果文案 | 收货单按 `fetched/created/duplicated/failed`、主数据按 `fetched/inserted/updated/skipped` 拼装；收货单触发前 `confirm()` 提示会生成待检验单 |

页面不新增任何服务端逻辑，只是一个薄壳，因此权限、幂等、水位全部复用 `/api/sync/*` 既有实现。
实测（未登录）：`/Basics/DataPull` 与 `/Basics/Supplier`、`/api/sync/status` 三个地址行为一致 —— 均 `302 → /Admin/User/Login?r=...`，说明区域发现与路由注册正常。

> **踩坑（2026-11-23 修复）**：`SyncController` 曾在构造函数里注入裸的 `ReceiptSyncOptions` / `MasterDataPullOptions`，而 `Program.cs` 只注册了 `Configure<T>()`（容器里只有 `IOptions<T>` / `IOptionsMonitor<T>`，没有 `T` 本身）。结果是**控制器无法激活**：一进「检验录入」页，页面探测 `GET /api/sync/status` 就抛 `InvalidOperationException: Unable to resolve service ...`，被 `ApiExceptionFilter` 兜成 `500 服务器内部错误，请联系管理员`（日志 `bin/DebugLog/yyyy_MM_dd.log` 里有完整堆栈）。修法：构造函数改注入 `IOptionsMonitor<T>`，动作里取 `.CurrentValue`（与各 Service 的取值口径一致，且支持配置热更新）。同时新增 `DependencyInjectionTests.Controllers_MustNotInjectRawOptions` 反射守卫，禁止任何控制器再出现裸 `*Options` 参数。

---

## 3. GET /api/inspect-plan

### 请求

| 参数         | 位置    | 类型     | 必填 | 说明   |
| ---------- | ----- | ------ | -- | ---- |
| `itemCode` | Query | string | 是  | 料号（物料编码） |

### 处理

**v2.16 起（方案模板化）走唯一查询路径 `InspectPlan.FindDefaultPublished(itemCode)`：**

1. `ItemMaster.FindByItemCode(itemCode)` → 取 `DefaultPlanId`；为空或 ≤0 直接返回 404（**不再按方案的 `ItemCode` 反查兜底**）；
2. 按该 Id 取方案行，且须 `Status="Published"` + `Enable=true`；方案被停用或退回 `Draft` 一律按「无可用方案」处理，**不静默降级到同编码的其他版本**；
3. 取 `IsApplicable=true` 的明细（物料级 N/A 排除）。

> `DefaultPlanId` 指向**具体版本行**，因此方案版本由料号锁定：改模板不影响在用标准，升级须把相关料号指针批量切到新版本（语义见《01》§FR-03-02d）。同一查询被 `ReceiptService`（收货建单）与 `InspectionOrderSubmitService`（手工录入提交补方案快照）复用。

`ItemName` 优先取检验项目字典 `InspectItem.FindByKey(InspectItemCode)`，**字典缺失时回落为 InspectItemCode**（不报错，保证前端可用）。

### 响应（200）

```json
{
  "itemCode": "M002", "planCode": "P-M002", "version": 1,
  "items": [
    { "inspectItemCode": "D001", "itemName": "长度", "category": "Dimension",
      "equipment": "卡尺", "stdValue": 50, "upperLimit": 50.1, "lowerLimit": 49.9,
      "unit": "mm", "decimalPlaces": 2, "includeUpper": true, "includeLower": true,
      "ac": 0, "isKeyItem": true, "forbidConcession": true,
      "defaultSampleCount": 3, "referenceValue": "0" }
  ],
  "missingSpecs": [
    { "inspectItemCode": "D002", "itemName": "孔径", "equipment": "塞规" }
  ],
  "specFamilyId": 3
}
```

- **`items`**：适用检验项（已排除物料级 N/A）。**v2.53（Doc/18 P2）起缺规格的测量项不再让请求 400，而是从 `items` 剔除、进 `missingSpecs`**——收货预建单同口径（缺项跳过不建快照行，警告记入 `MissingSpecWarnings`），否则收货建单会整单失败、就地补录没有入场机会。
- **`missingSpecs`**：缺规格测量项清单（`inspectItemCode` / `itemName` / `equipment` 字典默认检具），空 = 全部就绪。前端在尺寸区显示「规格待补 N 项」并在阶段三出补录横幅，点开就地补录弹窗（见 §3.1.1 补录端点）。
- **`specFamilyId`**：料号当前规格族 Id（0=未归属），作为补录面板「归入规格族」的预选值。

### 状态码

| 码   | 场景                   |
| --- | -------------------- |
| 200 | 找到方案（`items` 可能为空数组；缺规格不再 400，改走 `missingSpecs`） |
| 400 | `itemCode` 为空        |
| 404 | 该物料无已发布默认方案          |

> 前端用途：录入界面「检验项动态配置」阶段预载默认勾选项。返回 404 属正常业务分支，前端应引导用户手工添加检验项，而非报错。

---

## 3.1 GET /api/item-masters（P1-1）

物料主数据查询，供前端阶段一「物料下拉」选择（替换骨架期 Mock）。

### 请求

| 参数        | 位置    | 类型     | 必填 | 说明                               |
| --------- | ----- | ------ | -- | -------------------------------- |
| `keyword` | Query | string | 否  | 按料号或名称模糊匹配（不区分大小写）；省略则返回全部启用物料 |

### 处理

按 `Enable=true` 取全部启用物料，内存过滤 `keyword`（避免 XCode 字符串 Contains 的方言差异）；按 `ItemCode` 升序；`DefaultSupplierName` 由 `Supplier.FindByKey(DefaultSupplierCode)` 联表带出（编码为空则为 null）。

> 主数据量小，内存过滤足够；若后续物料规模大，再改为 XCode 条件拼接。
>
> 启停标志已统一为 `Enable`（《03》§1.2），实现落在 `ItemMaster.FindAllActive()`（`_.Enable == true`）；ERP 同步契约的 `isActive` 仍是外部字段，由 `MasterDataSyncService` 映射。

### 响应（200，始终返回数组，空列表表示无匹配）

```json
[
  { "itemCode": "M002", "itemName": "工程塑料壳", "specification": "ABS",
    "unit": "PCS", "defaultSupplierCode": "S001", "defaultSupplierName": "鸿运精密", "isActive": true }
]
```

### 状态码

| 码   | 场景         |
| --- | ---------- |
| 200 | 始终成功（含空数组） |

> 前端用途：录入页挂载时 `store.loadItemMasters()` 拉取；选物料自动带出 `DefaultSupplierCode` 到供应商字段。

---

## 3.1.1 /api/plan-binding（方案绑定看板 + 发布 / 绑定 / 换版，2026-11-19）

方案改为模板库后（《01》§FR-03-02d），`ItemMaster.DefaultPlanId` 指向**具体方案版本行**，Cube 自动生成的编辑页只能填裸数字、`Status` 也只能手改，因此补两个维护动作 + 一个看板端点。业务规则全部在 `PlanBindingService`，控制器薄层。

| 端点 | 方法 | 请求体 | 返回 |
| --- | --- | --- | --- |
| `/api/plan-binding` | GET | — | `{ serverTime, plans[], items[] }` |
| `/api/plan-binding/publish` | POST | `{ planId }` | `{ message, changed }`，`changed` = 被冻结的旧版本数 |
| `/api/plan-binding/bind` | POST | `{ bindings: [{ itemCode, planId }] }` | `{ message, changed }`，`planId=0` 表示解绑 |
| `/api/plan-binding/rebind` | POST | `{ fromPlanId, toPlanId }` | `{ message, changed }`，`changed` = 被换绑料号数 |

**约束（服务层强制，端点不重复判断）**

- **只有 `Published` + 启用的版本能被料号引用**；草稿/冻结/停用的版本一律拒绝，避免绑上「看得见但建单会挂起」的方案。
- **发布**：本行 `Published`，同编码的其它 `Published` 版本自动 `Freezed`（保证一个编码同时只有一版可用）；已 `Freezed` 的不允许重新发布（改动应新建版本）；**没有适用检验项的方案不允许发布**（否则等于给料号绑了零检验项）。
- **绑定**：整批先校验后落库，一条非法则整批不动，不留半套绑定。
- **换版**：目标版本须已发布；只改指针，不回填历史检验单（历史单据的 `PlanId`/`PlanVersion` 是快照）。
- 三个写操作提交后清 `ItemMaster`/`InspectPlan` 实体缓存，否则 `FindDefaultPublished` 会继续按旧指针匹配。

**权限**：全部要求 `IqcPermission.ConfigurePlan`（QE / 主管），与「配置检验方案」同口径。

**页面**：`GET /Basics/InspectPlanBinding`（Cube 后台，Menu 66「方案绑定」），`ContentResult` 直出内联 HTML —— 左「方案库」（含引用计数、发布按钮）、右「料号绑定」（逐行下拉改绑 + 搜索），底部「批量换版」，改动标黄、保存前不落库。

**看板字段说明**：`plans[].bindingCount` 为该版本被多少料号引用；`items[].planAvailable` 为 `false` 且 `defaultPlanId>0` 表示「绑了但不可用」（方案被冻结/停用），这类料号建单会挂起，页面用红点标出。

### 尺寸规格长表导入端点（2026-11-25，Doc/14）

| 端点 | 方法 | 请求 | 返回 |
| --- | --- | --- | --- |
| `/api/dimension-spec/template` | GET | — | xlsx 文件流（`IQC-尺寸规格导入模板-yyyyMMdd.xlsx`） |
| `/api/dimension-spec/import` | POST | multipart/form-data，字段名 `file`，仅 `.xlsx` ≤10MB | `{ success, totalRows, inserted, updated, message, errors[] }`；有错误行返回 400 + 同一 DTO |

- **长表**：一行 = 一料号一测量项；列序 = 料号 / 检验项目编码 / 标准值 / `公差(±绝对值/±%)` / 上限 / 下限 / 单位 / 小数位数 / 含上限 / 含下限 / 检具 / 接受标准 / 启用。
- **公差与上下限二选一**：公差按标准值换算（百分比同前端 `toleranceToDeviations`），非对称公差直接填上下限；都留空 = 该侧 0（不设限）。
- **校验**：料号存在、项目为 Dimension 类别、文件内不重复、数值合法、上限 ≥ 下限、≤10000 行；任一行失败 → **整批不落库**，返回全部错误行（行号 + 料号 + 项目 + 原因）。
- **落库**：按 `(ItemCode, InspectItemCode)` upsert（幂等），写 ChangeLog；成功后清 `ItemDimensionSpec` 缓存，否则建单仍按旧数据报缺规格。
- **权限**：`IqcPermission.ConfigurePlan`；页面为 `GET /Basics/DimensionSpecImport`（Menu 69）。

**批量维护端点（v2.42，Doc/14 §5）**

| 端点 | 方法 | 请求 | 返回 |
| --- | --- | --- | --- |
| `/api/dimension-spec/sources` | GET | — | `[{ itemCode, itemName, specCount, dimensionPlanTitle }]` |
| `/api/dimension-spec/rows?itemCode=` | GET | — | `[{ inspectItemCode, itemName, stdValue, upperLimit, lowerLimit, unit, enable }]` |
| `/api/dimension-spec/copy` | POST | `{ sourceItemCode, targetItemCodes, inspectItemCodes[], strategy, copyDimensionPlan }` | `{ success, message, inserted, updated, skipped, planBound, errors[] }` |
| `/api/dimension-spec/export?itemCode=` | GET | — | xlsx 单料号长表（无规格返回 404） |

- **复制**：目标料号文本框支持多分隔符批量粘贴（去重、≤500）；项目可勾选（空=全部）；策略 `Overwrite`/`Skip`/`Error`（Error 命中冲突整批取消）；连带测量模板写源**实际生效**模板 Id 到目标例外槽位。
- **导出**：列序同模板，公差列留空、上下限填实际值，可直接改料号列再走 `/import`。

### 缺规格预检与就地补录端点（2026-12-03，Doc/18 P2/P3）

检验录入页尺寸区的「规格待补」闭环：预检 → 弹窗补录 → 就地并入。权限口径：**补录是检验动作的一部分，用 `EnterResult`**（质检员没有后台配置权限也能补）；`stats` 归后台配置域用 `ConfigurePlan`。

**1）缺规格预检 `GET /api/plan-resolve/missing-specs?itemCode=`**（`PlanResolveController`）

与 `GET /api/inspect-plan` 的差别：不解析完整方案、不要求已绑默认方案可用，只回答「缺哪些测量项规格」——供草稿续录/继续检验场景按需拉取待补清单（方案查询响应里的 `missingSpecs` 只在建单配置时带出）。

```json
{ "itemCode": "M002", "specFamilyId": 3,
  "missing": [ { "inspectItemCode": "D002", "itemName": "孔径", "equipment": "塞规" } ] }
```

| 码 | 场景 |
| --- | --- |
| 200 | 正常返回（`missing` 空 = 全部就绪；料号未挂测量模板也返回空） |
| 400 | `itemCode` 为空 / 料号或其分类模板配置不完整 |
| 404 | 料号不存在 |

**2）就地补录 `POST /api/dimension-spec/quick`**（`DimensionSpecController`）

一次补齐**一个料号的全部**缺规格测量项（上限 50 行），全有或全无事务；按 `(ItemCode, InspectItemCode)` upsert，幂等可重试。

```json
{
  "itemCode": "M002",
  "specFamilyId": 3,
  "rows": [
    { "inspectItemCode": "D002", "stdValue": 10, "upperDeviation": 0.05, "lowerDeviation": -0.05,
      "unit": "mm", "equipment": "塞规", "referenceValue": null, "decimalPlaces": 2 }
  ]
}
```

- **行校验**：项目码必填且文件内去重、`stdValue` 必填、偏差↔上下限**至少给一侧**（给了偏差按标准值换算成上下限；给了上下限直接用）。
- **回落**：`unit`/`equipment` 空则沿用检验项目字典默认；`decimalPlaces` 缺省 2；新行 `includeUpper/Lower=true`。
- **归规格族**：`specFamilyId>0` 且料号当前未归属（=0）时写入——**只填空缺、不覆盖人工**，与 ItemGroup 归族同语义。
- **落库**：upsert + ChangeLog（键 `itemCode|inspectItemCode`，与 Excel 导入同口径）；成功后清 `ItemDimensionSpec` 与 `ItemMaster` 缓存。
- 响应：`{ success, message, inserted, updated, specFamilyBound, errors[] }`；任一行校验失败 → 400 + 同一 DTO（`errors` 为明细），整批未落库。

**3）规格族下拉 `GET /api/dimension-spec/spec-families`**：`[{ id, familyCode, familyName, dimensionPlanTitle }]`（启用族 + 其默认测量模板标题）。

**4）同族参考 `GET /api/dimension-spec/family-reference?specFamilyId=&excludeItemCode=`**（P3）：同规格族**其他料号**已录的启用规格行 `[{ itemCode, itemName, inspectItemCode, inspectItemName, stdValue, upperLimit, lowerLimit, unit, equipment }]`——只作参照不作默认（数值随料号不同不可照抄）；`specFamilyId=0` 返回空数组。

**5）统计条 `GET /api/dimension-spec/stats`**（`ConfigurePlan`）：`{ enabledItems, withSpecFamily, incompleteItems }`。`incompleteItems` 口径 = 已归规格族、且其测量模板适用的 Dimension 测量项数 > 已有启用规格行数的料号数；落在规格导入自建页 `/Basics/DimensionSpecImport` 顶部（批量取数分组，不逐料号查询）。

**前端闭环**：方案响应 `missingSpecs` / 预检拉取 → 阶段二尺寸区「规格待补 N 项」按钮 + 阶段三横幅 → 补录弹窗（规格族下拉预选 + 同族参考折叠表）→ 成功后 `applyQuickAddedItems` **就地并入本次检验项集合**（不整体刷新，保住手工配置；预建单快照缺项也由此补加）。提交端兜底：`POST /api/inspection-order` 拒绝「Dimension 且标准值/上下限全空」的项（§4）。

### 量具台账端点（2026-12-03，Doc/19 C-6）

台账维护走 Cube 后台「量具台账」（Menu 71，EntityController 自动页面）；这里只有两个只读端点。
权限口径：下拉是检验动作的一部分用 `EnterResult`；统计归后台基础数据域用 `ConfigurePlan`。

**1）检具下拉数据源 `GET /api/gauge/options`**（EnterResult）

只返回**启用且在用**（`Enable && Status=InUse`）的量具，按编号升序；台账为空返回空数组（前端下拉退化成手输，与改造前等价）。

```json
[
  { "gaugeCode": "G-001", "name": "卡尺", "range": "0-150mm",
    "nextCalibrationDate": "2026-12-30T00:00:00", "calState": "valid" }
]
```

- `calState` 口径（`GaugeService.ResolveCalState`）：`valid` 正常 / `expiring` 30 天内到期（标黄）/
  `expired` 已过期（标红）/ `none` 未登记到期日；前端按此上色，提交端按同一口径硬拦截。
- XCode 不产可空值类型：`NextCalibrationDate` DB NULL 落 `MinValue`，服务层按 `Year < 2000` 判未登记，
  本端点已换算回 `null`。

**2）台账统计条 `GET /api/gauge/stats`**（ConfigurePlan）：`{ inUse, expiring30, expired }`；
落在规格导入自建页 `/Basics/DimensionSpecImport` 顶部第二统计条（Cube 自动 CRUD 页无法注入自定义 HTML）。

**提交端校验（`POST /api/inspection-order` / `/draft` 共用，权威口径）**

- 检验项 DTO 新增可选 `gaugeCode`：前端检具下拉选台账量具时按检具文本反查回填；手输检具为空 → 不校验（行为不变）；
- **硬拦截**：`gaugeCode` 不在台账 / 量具非在用（停用、维修）/ `NextCalibrationDate < today` → 400 带可读文案（含量具名、编号、到期日）；
- **非阻断警告**：量具在用但未登记校准到期日 → 放行，提交结果新增 `warnings[]`（每量具一条），前端弹一次提示推动补录台账；
- `GaugeCode` 随检验项快照落库（`InspectOrderItem.GaugeCode`），复检逐项带出，详情回填原样返回。

## 3.1.2 /api/workbench/summary + /api/stats/overview（工作台 / 统计分析，2026-11-20）

对应《07》缺口 **C1**（待检 / 检验中 / 待审核独立视图）与 **B4**（P1-4 统计分析，FR-10）。两个端点都只读、不落库，口径全部下沉到 Service，控制器只做参数解析与区间保护。

### GET /api/workbench/summary

| 端点 | 方法 | 参数 | 返回 |
| --- | --- | --- | --- |
| `/api/workbench/summary` | GET | — | `{ pending, inProgress, draft, review, weekReject, unsentReport, serverTime }` |

口径（`WorkbenchService`，与《04》§4.1 的四张卡片对齐、另补草稿数）：

| 字段 | 定义 |
| --- | --- |
| `pending` | `Status=Pending`，收货建单已预建、尚未开始录入 |
| `inProgress` | `Status=InProgress`，已开始录入（含继续检验） |
| `draft` | `Status=Draft`，中途暂存可续录 |
| `review` | `Status=Review`，系统已判定、等人工处置 |
| `weekReject` | `Disposition=Reject` 且创建时间 ≥ 本周一 00:00（`Status≠Voided`） |
| `unsentReport` | `Status=Completed` 且 `SendLog` 里没有该单号的 `Success` 记录（失败记录不算已发送） |
| `serverTime` | 服务端当前时间 `yyyy-MM-dd HH:mm:ss`，页面用来显示「数据截至」，避免前端时钟偏差 |

**为什么不给列表端点**：明细直接复用 `GET /api/inspection-order?status=…`。同一批单据开两套分页/筛选，口径迟早打架。

**权限**：`IqcPermission.EnterResult`（检验员每天开工看的页面；数字本身不含判定细节，明细仍各自受权限约束）。

### GET /api/stats/overview

| 参数 | 类型 | 默认 | 说明 |
| --- | --- | --- | --- |
| `dateFrom` | string | 截止日前 30 天 | `yyyy-MM-dd`（含），格式不对 400 |
| `dateTo` | string | 今天 | `yyyy-MM-dd`（含） |
| `dimension` | string | `day` | `day` / `week` / `month`，非法值按 `day` 处理 |
| `top` | int | 10 | 排行条数 1~50 |

返回 `{ dateFrom, dateTo, dimension, summary, trend[], bySupplier[], byItem[] }`：

- `summary`：`total`（区间内检验单总数，含未出结论）、`judged`（已出结论批次数＝合格率分母）、`accept`、`reject`、`concession`、`acceptRate`、`rejectRate`（拒收＋特采）、`recheck`（`InspectCount>1`）。
- `trend[]`：`{ period, total, accept, reject, concession, acceptRate }`，**区间内空桶补 0**（折线不能断）；`period` 日/周为 `yyyy-MM-dd`（周取周一），月为 `yyyy-MM`。
- `bySupplier[]` / `byItem[]`：`{ code, name, total, accept, reject, concession, acceptRate }`，按批次数倒序、同数按合格率升序（先暴露差的）；`name` 取主数据，缺失回退显示编码。

**统计口径（三处必须一致：Service 注释 / 页面说明 / 本文档）**

1. 统计对象是**批次**（一个 RC 行的一次检验记 1 批），不是件数。
2. 只统计**已出结论**的批次：`Disposition ∈ {Accept, Reject, Concession}`；待检 / 检验中 / 草稿 / 作废不进分母 —— 否则「今天刚推来的单」就把合格率压低了。
3. **合格率 = Accept ÷ (Accept + Reject + Concession)**；**让步接收计入不合格**（本质是不符合项被有条件放行），但单列展示，不藏进拒收里。
4. 时间轴按检验单**创建时间**归期，与查询页日期筛选同口径。

**区间保护**：起止写反直接互换；跨度超过 366 天 400（日粒度折线既看不清、也容易一次扫太多行）。

**权限**：`IqcPermission.ViewReport`（管理视角，供应商角色不应看到全厂合格率）。

### GET /api/stats/defect-pareto（缺陷分析，2026-11-23，C-11）

对应《07》候选增强 **C-11**。合格率告诉你「有多少批不合格」，这个端点回答「具体坏在哪里」——
数据源是 C-2 落库的 `DefectRecord.DefectCode`，所以必须先把缺陷类型字典用起来，这张图才有意义。

| 参数 | 类型 | 默认 | 说明 |
| --- | --- | --- | --- |
| `dateFrom` | string | 截止日前 30 天 | `yyyy-MM-dd`（含），格式不对 400 |
| `dateTo` | string | 今天 | `yyyy-MM-dd`（含） |
| `top` | int | 10 | Pareto 与关键项各取前 N 条（1~50）；截断不影响 `defectKinds` 全量计数 |

返回 `{ dateFrom, dateTo, judgedOrders, totalDefects, codedDefects, uncodedDefects, uncodedRate, defectKinds, byDefect[], byCategory[], keyItemFails[] }`。

**与概览共用的四条口径**（同一段 `ResolveRange` 解析，避免两个端点各写一份后漂移）：统计对象是批次、只统计已出结论、按创建时间归期、起止写反互换 + 跨度超 366 天 400；权限同样 `IqcPermission.ViewReport`。

**本端点特有的三条口径**

1. **计数单位是「不合格件记录」而不是批次**：`DefectRecord` 唯一索引 `OrderId+ItemId+PieceNo`，同一批 3 件划伤记 3 条 —— 反映的是问题**件数**。
2. **Pareto 占比分母是 `codedDefects`（已选类型的记录数），不是 `totalDefects`**：`DefectCode` 允许为空（现场常常只写字不点下拉），若把未分类也塞进分母，累计曲线永远到不了 100%，看图的人会以为「还有隐藏项」。未分类单列 `uncodedDefects` / `uncodedRate`，页面上当作**数据质量提示**（提醒检验员补类型）。
3. **`byDefect` 已按 `top` 截断，`defectKinds` 给截断前的类型总数**；`cumulativeShare` 按件数降序逐项累加。字典缺失或已改名时 `defectName` 回落为编码，不显示空白。

- `byCategory[]`：`{ category, count }`，类别取字典；字典缺失或类别为空归 `Unknown`（页面显示「未归类」）。
- `keyItemFails[]`：`{ inspectItemCode, itemName, failOrders, failItems, basis }`，只统计 `IsKeyItem` 且 `ItemResult=Fail`；按**涉及批次数**（`failOrders` 去重）降序、同数按不合格件数；`basis` 取该项目最近一条非空依据，供主管回溯「凭哪条图纸判的」。同一项目在不同单上名称被改过时，取出现次数最多的那个。

**前端**：`/statistics` 页在趋势图下方新增三块 —— 缺陷类型 Pareto（横向条：累计到 80% 的「关键少数」用主色、其余淡化，行尾直接写「件数 · 单项占比」，最右列写累计占比）、缺陷类别分布（短条 + 占比）、关键项不合格 Top N（表格含依据列）。仍是**内联 SVG 手绘，不引图表库**。

### 前端落地

| 页面 | 路由 | 说明 |
| --- | --- | --- |
| 工作台 | `/workbench`（首页：原 `/` → `/entry` 改为 → `/workbench`） | 四张可点卡片（待检 / 检验中 / 草稿 / 待审核）联动下方列表，标签页切换即按 `status` 查 `GET /api/inspection-order`；待审核行可直接「去审核」（处置对话框，让步必填批准人）与「报告」；提示条给「本周不合格 / 待发送报告」两个带预置筛选的跳转 |
| 统计看板 | `/statistics`（旧 `/stats` 重定向） | 区间 / 维度 / 排行条数筛选 + 8 个指标块 + 趋势图 + 供应商与物料两张排行表。趋势图用**内联 SVG**（柱＝批次数、折线＝合格率双轴），不引图表库 —— 内网构建不必为一张图加依赖；另含缺陷类型 Pareto、类别分布、关键项不合格 Top N（C-11） |

**未登录探活**：`/api/workbench/summary`、`/api/stats/overview` 均 `302 → /Admin/User/Login`，与既有业务端点行为一致（路由已注册、鉴权生效）。

## 3.1.3 /api/supplier-contact（供应商联系人维护，2026-11-20）

对应《07》缺口 **P2-2 / C2**。联系人属**本地质量数据**：主数据同步（API-02）不覆盖它（`MasterDataSyncService` 明确保护），
而报告发送的默认收件人正是本表的主联系人邮箱 —— 所以必须有业务侧维护入口，不能只依赖 Cube 后台
（检验员/主管没有后台账号）。

| 端点 | 方法 | 请求 / 参数 | 返回 |
| --- | --- | --- | --- |
| `/api/supplier-contact` | GET | `supplierCode`（选中，可空）、`keyword`（编码/名称模糊） | `{ serverTime, suppliers[], contacts[] }` |
| `/api/supplier-contact` | POST | `{ id, supplierCode, contactName, email, phone, isPrimary, enable }` | `{ contact, message }` |
| `/api/supplier-contact/{id}` | DELETE | — | `{ message }`；不存在 404 |

**服务层规则（`SupplierContactService`，控制器不重复判断）**

1. **供应商必须存在**：`supplierCode` 须在 `Supplier` 主数据中，否则 400 —— 拼错编码的联系人是孤儿数据，报告永远匹配不上。
2. **主联系人必须启用且有合法邮箱**：报告发送要靠它解析收件人；停用或无邮箱的主联系人等于没有，直接拒绝。
3. **一个供应商最多一个主联系人**：设新的自动把旧的降级（同一事务内），不会出现两个主联系人抢收件人。
4. **首个联系人自动当主**：该供应商还没有任何联系人时，新增的那条强制为主联系人（返回说明文案）。
5. **失效自动移交**：主联系人被停用、清空邮箱或删除时，自动把主联系人移交给该供应商第一个「启用且有邮箱」的联系人；没有候选则留空并返回「暂无可用主联系人」提示。
6. **不允许改所属供应商**：把联系人改到别的供应商下会被拒绝（应在新供应商下重建再删旧的），避免跨供应商挪数据把历史留痕搞乱。

写操作提交后清 `SupplierContact` 实体缓存（`FindAllBySupplierCode` 走缓存），否则报告发送会继续用旧联系人 —— 与 `ReportSendService` 发送前清缓存同一取舍。

**权限**：`IqcPermission.ConfigurePlan`（管理员 / 主管 / QE），与方案、料号绑定同为主数据配置口径。

**前端页面（`/supplier-contact`，两栏）**

- 左：供应商列表 + 搜索；每行右侧标「N 人」，**无联系人**（灰）/ **有联系人但缺可用主联系人**（红 `缺主`）/ 正常（绿）。
- 右：选中供应商的联系人表 —— 联系人（主联系人标黄 tag）/ 邮箱（未填时提示「不能作为收件人」）/ 电话 / 状态 / 最后更新 + 编辑·设为主联系人·删除；顶部对「缺主」供应商给红色警示条（报告发送解析不到收件人）。
- 弹窗：姓名必填、邮箱选填（勾主联系人则必填）、启用、主联系人开关（停用时禁用）；保存后直接展示服务端带回的副作用说明（自动设主 / 原主已取消 / 主联系人已转给谁）。
- 菜单与路由按 `canConfigure`（管理员 / 主管 / QE）收敛，后端仍是权威。

## 3.1.4 /api/change-log（变更日志，2026-11-20）

对应《07》缺口 **P2-3 / C3**（FR-11）。`ChangeLog` 实体从立项起一直闲置，这一轮补上写侧埋点与查询。

| 端点 | 方法 | 参数 | 返回 |
| --- | --- | --- | --- |
| `/api/change-log` | GET | `objectType` / `objectId` / `fieldName`（精确）、`operator`（模糊）、`dateFrom` / `dateTo`、分页 | `PagedResult<ChangeLogItemDto>` |
| `/api/change-log/options` | GET | — | `{ objectTypes[], fields: {类型: [字段]} }` |
| `/api/change-log/history` | GET | `objectType`、`objectId`、`take`（默认 50、上限 200） | `PagedResult<ChangeLogItemDto>` |

**为什么是显式埋点，而不是实体 Hook 自动记**（这是本轮最关键的取舍）：

1. XCode 的 `OnUpdate` 只能拿到**新值**，旧值在更新时已经丢了，要拿旧值就得在 Hook 里再查一次库；
2. 在 Hook 里做 diff 会把 `InspectRecord`（逐件检验值，一次提交几十上百行）也一并刷进日志，日志量会远超业务数据；
3. 真正需要审计的是**几个关键动作**，不是每一次 `Update()`。

因此 `ChangeLogService` 提供三件工具，调用方在动作前 `Snapshot`、动作后 `Diff`：

```csharp
var before = ChangeLogService.Snapshot(order, ChangeLogService.ObjectInspectionOrder);
order.Status = "Completed"; ...
new ChangeLogService().Diff(ChangeLogService.ObjectInspectionOrder, order.Id.ToString(), before, order);
```

| 埋点位置 | 留痕内容 |
| --- | --- |
| `InspectionOrderController.Review`（审核处置） | `Status` / `Disposition` / `DispositionApprover` / `DispositionDate` / `IsLocked` |
| `InspectionOrderSubmitService.Submit`（继续检验就地提交） | `Status` / `Disposition` / `ItemCode` / `SupplierCode` / `RCNumber` / `PlanId` / `PlanVersion` 等业务字段（新建单不记，「创建」由审计列表达） |
| `PlanBindingService.Publish` | `InspectPlan.Status`（`Draft → Published`）、`Publisher` |
| `PlanBindingService.Bind` / `Rebind` | `ItemMaster.DefaultPlanId`（按料号逐条，含换版） |
| `SupplierContactService.Save` / `Delete` | `ContactName` / `Email` / `Phone` / `IsPrimary` / `Enable`；删除额外记一条 `FieldName=*` 的整对象事件（旧值为摘要） |

**留痕清单（只记业务字段）**：`InspectionOrder` 14 个、`InspectPlan` 5 个、`ItemMaster` 5 个、`SupplierContact` 5 个；
8 个审计列与 `SortCode`/`Deleted`/`Enabled` **不在清单内** —— 它们的变化由审计列自身表达，重复记只会淹没正文。
清单用 `FieldsOf(objectType)` 统一维护，页面下拉也用它（`/options`），不前端硬编码。

**值格式**：`null → 空串`、`DateTime → yyyy-MM-dd HH:mm:ss`、布尔 → `true/false`、数值用不变文化格式，超 500 字符截断（列宽）。

**落库与回滚**：日志 `Insert()` 在业务事务内执行，业务回滚日志一起回滚 —— 不会出现「单没提交但日志说有变更」。

**分页**：`FindAll(exp, "Id Desc", null, skip, pageSize)` + `FindCount(exp)`，**数据库侧分页**（不用 `PageParameter`，它在临时 SQLite 下 `TotalCount` 恒 0）；这一条已在 `ChangeLogTests` 里用 25 条数据验过（第 3 页 5 条、越界页空但总数不变）。2026-11-21 A4 起 `ApiLog.SearchPaged` 也统一成同一写法（此前是全量取回内存切片，日志表大后吃内存）。

**权限**：`IqcPermission.ConfigurePlan`（管理员 / 主管 / QE）。审计数据是管理视角，检验员不看别人的字段改动。

**前端页面（`/change-log`）**：时间范围（默认近 7 天、页面按「含截止日」顺延一天）、对象类型、字段（随类型联动，含「整对象事件 *」）、对象 Id、操作人；列表用红删除线表示旧值、绿表示新值；分页 20/50/100/200。

---

## 3.1.5 GET /api/defect（缺陷类型字典，2026-11-23）

录入页「不合格处理」区缺陷类型下拉的取数端点。字典本身在魔方后台维护（`/Basics/Defect`，Menu 67「缺陷类型字典」），业务侧只读。

### 请求

| 参数 | 类型 | 必填 | 说明 |
|---|---|---|---|
| `category` | string | 否 | 只看某类别：`Visual` / `Dimension` / `Function` / `Material`（大小写不敏感） |

### 处理

1. 取 `Defect` 全表，过滤 `Enable=true` 且 `Deleted=0`（停用项不再下发，但历史单据上的 `DefectCode` 保留原值不动）；
2. 按 `Category → SortCode → DefectCode` 排序；
3. 始终返回数组，无数据返回 `[]`（不返回 404，前端下拉为空即可）。

### 响应（200）

```json
[{ "defectCode": "SCR", "defectName": "划伤", "category": "Visual" }]
```

**权限**：`IqcPermission.EnterResult`（检验员即可读）。

**初始数据**：16 条常见类型（BRK/DEF/DIRT/RUST/SCR/DENT/BURR/CHIP/COLOR/PRINT/DAMP/PACK/MIX/DIM/FUNC/DOC）由 `Doc/sql/19-defect-dict-and-concession-scope.sql` 的 `MERGE` 预置，幂等不覆盖已改名数据。

---

## 3.1.6 /api/rectification（轻量整改，2026-11-23，C-10）

对应《07》缺口 **C-10**。定位是「**轻量**」：只回答三件事 —— 为什么不合格（`Cause`）、当场怎么处理（`InterimAction`）、
下次到货怎么确认改好了（`LongTermAction` + 下批验证）。深度 8D / CAPA 流程（组长、阶段评审、逐阶段签核）**不进这一版**。

与 `DisposalRecord` 的分工：`DisposalRecord` 是**这一次**处置的留痕（审核时落库、随单锁定），
`Rectification` 是**跨批次**的整改跟踪（挂供应商 / 料号 / RC 行，状态会从 Open 走到 Closed，跨多次检验单存在）。

| 端点 | 方法 | 请求 / 参数 | 返回 | 权限 |
| --- | --- | --- | --- | --- |
| `/api/rectification` | GET | `orderId`（必填） | `RectificationListDto`（含单据摘要 + `Items`） | `EnterResult` |
| `/api/rectification/pending` | GET | `rcNumber`、`rcLineNo` | `RectificationListDto`（该 RC 行下**未闭环**的记录） | `EnterResult` |
| `/api/rectification` | POST | `RectificationSaveDto`（`Id=0` 新增） | `RectificationDto` | `ReviewDisposition` |
| `/api/rectification/{id}/verify` | POST | `RectificationVerifyDto` | `RectificationDto` | `ReviewDisposition` |

**服务层规则（`RectificationService`，控制器不重复判断）**

1. **只能挂不合格单**：检验单的 `Disposition` 必须是 `Reject` 或 `Concession`，否则 400 —— 接收的单子没有整改对象；
2. **快照服务端填**：`OrderNo` / `RCNumber` / `RCLineNo` / `SupplierCode` / `ItemCode` 全部由服务端从检验单回填，
   入参只接受 `OrderId` + 文本字段，前端不能伪造；
3. **`Cause` 必填**（≤500），`InterimAction` / `LongTermAction` ≤500、`Owner` ≤50、`DueDate` 可空；
4. **验证必须给批号**：`VerifyBatchNo` 必填（≤50）—— 没有批号的「验证通过」无法追溯是哪一批货验的；
5. **结论只有两个**：`Pass` → 状态置 `Closed`（闭环）；`Fail` → 状态回 `Open`（继续跟踪），`VerifyDate` 都记当前时间；
6. **闭环后不可改、不可重复验证**：`Status=Closed` 的记录再 `Save` / `Verify` 一律 400，避免事后改历史；
7. `ListPendingByRCLine` 按 `Status != Closed` 跨检验单查同一 RC 行，供复检 / 继续检验带出。

**状态码**：`orderId<=0` → 400；检验单不存在 → 404；记录不存在 → 404；违反上述规则 → 400（`IqcBusinessException`）。

**前端落地**

- 检验查询页（`/history`）操作列新增「**整改**」按钮，**只在 `Disposition` 为 `Reject` / `Concession` 时出现**
  （前端只是不给错误入口，真判断在后端）；点击打开抽屉 `components/RectificationPanel.vue`：列表 + `type="expand"` 展开
  临时/长期措施与验证说明 + 逾期标红 + 「新增整改 / 编辑 / 下批验证」。
- 录入页（`/entry`）进入时按当前 `RCNumber + RCLineNo` 调 `GET /api/rectification/pending`，
  有一条以上未闭环就在步骤条下方挂黄色横幅「该收货行还有未闭环的整改」（`suppressErrorMessage`，拉不到不挡录入）；
  换 RC 行时用请求序号丢弃过期结果，避免显示上一行的提示。
- 展示逻辑（能否新增、状态/结论文案、逾期判定、小结统计、横幅文案）抽在 `utils/rectification.ts` **纯函数**里，有 6 项前端单测覆盖。

---

## 3.2 POST /api/defect-photo（P1-2）

缺陷照片上传 / 查询（对应 Doc/04「逐件级 + 可多张」）。关联维度 = 检验单 + 检验项 + 第几件（与 `DefectPhoto` 实体一致）。

### 上传请求（multipart/form-data）

| 字段            | 类型        | 必填 | 说明                                             |
| ------------- | --------- | -- | ---------------------------------------------- |
| `OrderNo`     | string    | 是  | 检验单号（业务号）                                      |
| `ItemName`    | string    | 是  | 检验项名称（解析 ItemId，须与提交时一致）                       |
| `PieceNo`     | int       | 是  | 第几件（≥1）                                        |
| `Description` | string    | 否  | 缺陷描述（本版仅落库 `DefectPhoto.FileName` 等，描述字段后续可扩展） |
| `PhotoType`   | string    | 否  | 照片类型 `Defect`/`Package`/`Label`/`Batch`；空 → `Defect`，非法 → 400 |
| `File`        | IFormFile | 是  | 图片（jpg/png/gif/webp/bmp，≤10MB）                 |

### 处理

1. 校验 `OrderNo` → 找不到 404；解析 `ItemName` 得 `ItemId`（该单下未找到 → 400）。
2. 校验扩展名 / 大小（不合规 → 400）。
3. 同 `(OrderId,ItemId,PieceNo)` 取当前最大 `SeqInPiece` + 1（同件多张递增）。
4. 落盘 `App_Data/DefectPhotos/{orderId}/{itemId}/{pieceNo}_{seq}.{ext}`，库内仅存相对路径 `App_Data/DefectPhotos/...`。
5. 插入 `DefectPhoto`，返回元数据（`Url = /api/defect-photo/{id}/file`）。

> 存储根 = `AppContext.BaseDirectory/App_Data/DefectPhotos`（与 §7.2 SQLite 相对路径同基准）。取图走 `GET /api/defect-photo/{id}/file`（`PhysicalFileResult`，按扩展名映射 MIME），不依赖静态文件托管。

### 列表 / 取图

- `GET /api/defect-photo?orderNo=&itemName=&pieceNo=&photoType=` → 该单照片列表（按件号升序；`photoType` 为空不过滤）。
- `GET /api/defect-photo/{id}/file` → 照片字节（404 若记录或文件缺失）。

### 状态码

| 码   | 场景                    |
| --- | --------------------- |
| 200 | 上传成功 / 列表成功 / 取图成功    |
| 400 | 缺参、扩展名不符、超 10MB、单项不存在、照片类型不在词表内 |
| 404 | 检验单不存在 / 照片或文件缺失      |

> 前端用途（提交后）：`InspectionEntry.vue` 在提交成功后，对每条不合格项（`ngEntries`）提供「＋上传」入口，`onPhotoSelected` 以 `FormData` 调用 `uploadDefectPhoto`，缩略图 `src` 指向返回 `url`。

---

## 4. POST /api/inspection-order

前端「三阶段同屏录入」的落盘入口，也是 FR-04 判定的触发点。

### 请求体要点

```
InspectionOrderSubmitDto
├── UpdateOrderId?（继续检验或草稿提交时带回原 Pending/InProgress/Draft 单 Id；就地提交，不新建）
├── ItemCode / SupplierCode / RCNumber（必填） / RCLineNo
├── ProductionBatchNo?（生产批号，C-9：收货行带入或手填，≤50 字符；续录未带时不覆盖库内原值）
├── SampleMode: "Category" | "Unified"
├── SampleCountVisual / SampleCountDimension / SampleCountFunction
└── Items: OrderItemSubmitDto[]
        ├── InspectItemCode / ItemName / Category / Source / Equipment
        ├── 标准快照：StdValue / UpperLimit / LowerLimit / Unit / DecimalPlaces
        │             / IncludeUpper / IncludeLower / Ac / IsKeyItem / ForbidConcession
        ├── Basis（关键项依据：图纸号 / 规范条款 / 客诉单，随单据冻结）
        ├── SampleCount
        └── Pieces: PieceValueDto[]  { PieceNo, ValueType, MeasureValue?, PassFail, IsNa,
                                        Description?, DefectCode? }
```

### 处理流程

1. **结构校验**：`Items` 为空 → 400。
2. **RC 必填校验**：`RCNumber` 为空/空白 → 400「收货单号 RC 不能为空」。`RCNumber` 与 `RCLineNo`、`InspectCount` 组成数据库唯一索引；空 RC 曾穿透到数据库撞唯一键报 500（且空 RC 单天生只能存在一张），故必须在入口拦截。草稿端点同样校验。
3. **原单分支**：带 `UpdateOrderId` 时查该单，不存在 → 404，非 `Pending`/`InProgress`/`Draft` → 409；并按该单的 `InspectCount` 查重排除自身，防止把 RC 行改成其他单占用的行。**不带时才**按 `RCNumber + RCLineNo + InspectCount=0` 查重，已存在 → 409（提前拦住数据库唯一约束，给出可读提示）。`Draft` 分支（v2.32）在重建子表前把 `DefectPhoto` 按 `ItemName` 缓存，重建后回写新 `ItemId` 重挂，避免草稿提交把录入阶段上传的照片丢成孤儿。
4. **件数钳制**：`SamplingService.ResolveSampleCounts(...)` 按双模式规则裁剪，上限 10。
5. **方案快照（v2.16 新增）**：`ApplyOrderFields` 内调 `InspectPlan.FindDefaultPublished(dto.ItemCode)`，命中则写 `PlanId`/`PlanVersion`。手工录入没有收货单行做载体，不补这一步会丢失版本号（报告/追溯拿不到来源版本）；无可用方案时**保留原值不清零** —— 「未配方案、手工加检验项」合法，收货预建单继续检验也不能被抹掉。
6. **生产批号**（C-9）：长度 > 50 → 400；`ApplyOrderFields` 里**只在有值时才写**，避免续录时前端未回传就把预建单上的批号抹掉。
7. **开启事务**：`var dal = InspectionOrder.Meta.Session.Dal; dal.BeginTransaction(ReadCommitted);`
7. 新建分支插入 `InspectionOrder`（`Status="InProgress"`、`Disposition="Pending"`、单号由 `SamplingService.GenerateOrderNo()` 生成）；**继续检验分支就地更新原单字段、清空子表后重建**，保留原单号、创建时间与 `InspectCount`。
8. 逐项插入 `InspectOrderItem`（含标准快照）+ 逐件插入 `InspectRecord`（应用下方 D-01 规则）。
9. 每项调 `InspectionJudger.JudgeItem(...)` 回写 `ItemResult`，累积 L2 结果。
    > 逐件不合格明细（v2.35）：`Pieces[].DefectCode` + `Description` **任一有值**就落一条 `DefectRecord`（唯一索引 `OrderId+ItemId+PieceNo`），只选类型、只写文字都允许；`DefectCode` 超 50 字符在事务前 400。
10. 调 `InspectionJudger.JudgeBatch(l2)` 回写 `Disposition`，`Status` 置 `Review`（待人工审核/处置，审核端点才转 `Completed`）。
11. `Commit()`；异常 `Rollback()`。

### D-01 录入标记规则（重要）

XCode 12 **不产出可空值类型**，`Decimal?` 不存在，因此「未录入」用 `PassFail == "None"` 哨兵表达。Controller 写库时按下表翻标记：

| 情形                                       | 写入 `PassFail`                   |
| ---------------------------------------- | ------------------------------- |
| `IsNa == true`                           | `NA`                            |
| 目视型（Visual）或 性能型（Function）               | 直接用前端传来的 `PassFail`（切换判定，与目视同权） |
| 数值型（Numeric/Dimension），`MeasureValue` 有值 | `Pass`（**仅表示"已录入"**）            |
| 数值型（Numeric/Dimension），`MeasureValue` 无值 | `None`（未录入，判定走默认 Pass 策略）       |

> ⚠️ 这里的 `Pass` 只是"已录入"标记，**不代表合格**。实际合格性由 `InspectionJudger` 依 `MeasureValue` 与公差重算，结果落在 `InspectOrderItem.ItemResult` 与 `InspectionOrder.Disposition`。  
> 前端只需提交 `MeasureValue`，`PassFail` 由 API 层负责翻转。

> **性能型（Function）与目视型同权（P0-1 修复）**：`InspectionJudger.JudgePiece` 与 Controller D-01 现对 `ValueType ∈ {目视, 性能}` 一律采用前端传入的 `PassFail` 切换判定，只有 `数值` 走公差比较。修复前性能型误入数值分支，标记"不合格"会被 `MeasureValue=0` 的 `InTolerance` 误判为合格。  
> **ValueType 双语兼容（P0-2 契约英文化）**：`PieceValueDto.ValueType` 契约层收英文 `Visual/Numeric/Function`，Controller 经 `NormalizeValueType` 归一化为内部中文常量（中文亦接受），存储与判定使用内部常量，前端不再与后端中文词表强耦合。

### 响应（200）

```json
{
  "orderId": 2, "orderNo": "IQC-20260808-002",
  "disposition": "Reject", "forbidConcession": true, "hasKeyItemFail": true,
  "items": [
    { "inspectItemCode": "V001", "itemName": "外观", "itemResult": "Pass" },
    { "inspectItemCode": "D001", "itemName": "长度", "itemResult": "Fail" }
  ]
}
```

### 状态码

| 码   | 场景                    |
| --- | --------------------- |
| 200 | 提交成功，返回三级判定结果         |
| 400 | 无检验项；收货单号 RC 为空/空白；缺陷类型编码超 50 字符 |
| 409 | 同一 RC 行已存在检验单（需走复检流程） |

---

## 4.1. POST /api/inspection-order/{id}/disposition（处置/审核，FR-06/FR-07）

提交只产生系统判定结论（`InspectionOrder.Disposition` = Accept/Reject，`Status` = Review 待审核）；**最终处置由本端点经人工审核落库并锁定**。反向覆盖（拒收改接收 / 接收改拒收）不被允许，须走复检流程。

**请求体 `DispositionReviewDto`**：

```json
{
  "disposition": "Concession",
  "approver": "QC经理",
  "remark": "尺寸超差但不影响装配",
  "concessionScope": "PO-8801 共 120 件",
  "isolationRequired": true,
  "extraVerification": "全检外观",
  "supplierActionRequired": true
}
```

- `disposition`：`Accept` / `Reject` / `Concession`（让步接收）。非法值 → 400。
- `approver`：让步接收必填；拒收建议填写。
- `remark`：可选备注。
- `concessionScope`（让步范围：订单号 / 数量）：**让步接收必填**，≤200 字符。四列的口径是「让步之后怎么管」——批了哪批货、要不要隔离、还要验什么、要不要供应商整改；不写范围的让步等于没有边界的特采（C-5）。
- `isolationRequired` / `supplierActionRequired`：布尔勾选。
- `extraVerification`：额外验证要求，≤200 字符。

**响应 `DispositionResultDto`**：回传 `disposition / approver / dispositionDate / isLocked=true` 与四个让步边界字段（非让步时为 null / false）。

> **非让步清空**：`Accept`/`Reject` 时后端强制把四列清成 `null`/`false`，前端也一并置空——防止上一轮特采的范围残留到接收单上被误读。四列均已进 `ChangeLogService` 的留痕字段表，审核时逐字段写变更日志。

**状态码**：

| 码   | 场景                                        |
| --- | ----------------------------------------- |
| 200 | 处置成功并锁定                                   |
| 400 | 结论为空 / 非法值 / 让步接收未填批准人 / 让步未填范围 / 范围或额外验证超 200 字符 |
| 404 | 检验单不存在                                    |
| 409 | 已锁定（再处置）/ 拒收改接收（须复检）/ 存在禁止让步的强制不合格项却选让步接收 |

> 注：提交后 `Status` 为 `Review`，审核端点落库后转 `Completed` 且 `IsLocked=true`；`IsLocked` 是后续不可改的唯一标志（复检走新的 `InspectCount` 检验单）。

---

## 4.1.1. GET /health 与 GET /health/ready（健康检查，2026-11-23）

两个端点都显式 `[AllowAnonymous]`——负载均衡与容器编排在登录之前就要探活，走 Cube 会话会永远拿到 302 登录页。

| 端点 | 探针 | 依赖 | 成功 | 失败 |
| --- | --- | --- | --- | --- |
| `GET /health` | 存活 | 无，只返回进程时间与状态 | 200 `{status:"ok", database:"skip"}` | 进程不在／请求超时 |
| `GET /health/ready` | 就绪 | `InspectionOrder.FindCount()` 走一次真实 DB 查询 | 200 `{status:"ok", database:"ok"}` | 503 `{status:"degraded", database:"error"}`，不泄漏连接串与堆栈 |

**为什么要拆两个**：数据库抖动时只应把实例从负载均衡摘掉，不应重启还在正常服务静态页面的进程。存活探针刻意不查库。

`HealthController.DatabaseProbe` 是可替换委托，单测用它覆盖 503 分支；生产保持默认。`ApiExceptionFilter` 只拦 `/api/` 开头路径，这里自己 catch 并返回 503，避免统一过滤器把它改成 500。

> 反向代理必须把 `/health/` 也转给后端，否则监控只能探到前端静态站，探不到应用本身。

---

## 4.2. GET /api/inspection-order（检验单查询，P2-1）

检验记录查询页的列表数据源：状态 + 四维筛选（物料/供应商/处置）+ 创建日期范围 + 分页，按 `CreateTime` 倒序。

### 请求（Query）

| 参数             | 类型     | 必填 | 说明                                                      |
| -------------- | ------ | -- | ------------------------------------------------------- |
| `ItemCode` | string | 否  | 料号模糊匹配（`Contains`）                                    |
| `SupplierCode` | string | 否  | 供应商编码模糊匹配                                               |
| `ProductionBatchNo` | string | 否  | 生产批号模糊匹配（C-9：跨 RC 追溯同一生产批；台账导出共用同一条件） |
| `Status`       | string | 否  | 单据状态精确匹配：`Pending` / `InProgress` / `Draft` / `Review` / `Completed` / `Voided`。传 `Draft` 即列出全部「做到一半」的续录草稿 |
| `Disposition`  | string | 否  | 处置结论精确匹配：`Accept` / `Reject` / `Concession` / `Pending` |
| `DateFrom`     | date   | 否  | 创建时间起（含）                                                |
| `DateTo`       | date   | 否  | 创建时间止（含当日 23:59:59.9999999）                             |
| `PageIndex`    | int    | 否  | 页码，从 1 开始，默认 1                                          |
| `PageSize`     | int    | 否  | 每页条数，1..200，默认 20                                       |

### 处理

1. `WhereExpression` 拼接六个可选条件（空值跳过；`ProductionBatchNo` 用 `Contains` 而非等值——ERP 批号大小写/前后缀不统一，等值会筛不到）。
2. `InspectionOrder.FindAll(exp)` 取全量后 LINQ `OrderByDescending(CreateTime).Skip((pageIndex-1)*pageSize).Take(pageSize)`（XCode 12 无 `PageParameter`，采用手写分页）。
3. `SubmitTime` 未录入（`== default(DateTime)`）以 `null` 返回，前端显式区分草稿/已提交。

### 响应（200，`PagedResult<InspectionOrderListItemDto>`）

```json
{ "total": 3, "pageIndex": 1, "pageSize": 20, "totalPages": 1,
  "items": [ { "id": 5, "orderNo": "IQC-20260808-005", "itemCode": "M001",
    "supplierCode": "S001", "productionBatchNo": "L20261122A", "status": "Review", "disposition": "Reject",
    "isLocked": false, "creator": "QC1", "createTime": "2026-08-08T10:00:00",
    "submitTime": "2026-08-08T10:05:00" } ] }
```

### 状态码

| 码   | 场景              |
| --- | --------------- |
| 200 | 始终成功（空条件返回全量分页） |

> 前端用途：`InspectionHistory.vue` 挂载即 `store.loadOrders()`；筛选表单合并进 `ordersQuery` 后翻页复用同一查询。
> **续录入口**：历史页对 `status=Draft` 的行显示「继续录入」→ 跳 `/entry?draftId={id}`，由 `InspectionEntry.vue` 调 `GET /api/inspection-order/{id}` 回填三阶段网格（见 §4.5）；`DELETE` 按钮删草稿。页面亦支持 `/history?status=Draft` 直达。
>
> **继续检验入口**：`status=Pending` / `InProgress` 的行显示「继续检验」→ 跳 `/entry?orderId={id}`，详情回填时后端带回 `updateOrderId`，提交时走上文原单分支就地提交。这两类单由收货单/复检服务预建、已占用 RC 行，不能新建也不能删（DELETE 仅允许 Draft）。

---

## 4.2.1. GET /api/inspection-order/export（检验台账导出，2026-11-23）

把当前筛选结果导成**一张** xlsx 台账，供内部二次筛选、复制与透视；它不是对外交付报告，所以没有水印、签核或保护。权限 `[IqcPermission(ViewReport)]`，与列表查询同权限。

### 请求（Query）

参数与 §4.2 完全相同（`ItemCode` / `SupplierCode` / `Disposition` / `DateFrom` / `DateTo` / `Status`）；`PageIndex` / `PageSize` 传了也忽略——导出取全部匹配行，不受当前页影响。

### 处理

1. `InspectionOrder.SearchForExport` 与列表查询共用私有 `BuildSearchExpression`，杜绝「页面筛 A、台账导 B」；`DateTo` 同样含当日。
2. `FindCount(exp, null, null, 0, 0)` 先算真实总数，`FindAll(exp, "CreateTime Desc", null, 0, Math.Min(total, 5000))` 只取有限行。不走 `PageParameter`——它在临时 SQLite 下 `TotalCount` 恒 0；也不走列表的 `FindAll(exp)` 全表取回。
3. `InspectionLedgerExporter.Build` 用 ClosedXML 写 20 列（单号 / 料号 / 供应商 / **生产批号** / RC / PO / 到货序次 / 检验次数 / 状态 / 整批结论 / 批准人 / 处置日期 / 检验员 / 创建 / 提交 / 更新 / 锁定…），冻结首行 + 自动筛选；时间列写真 `DateTime`，数量列写真 `Int32`，便于 Excel 内排序透视。
4. 控制器有 `[NonAction] ExportLedgerCore(q, maxRows)` 测试缝：单测传小上限即可覆盖 400 分支，不必造 5001 行；MVC 不会把它注册成路由。

### 响应与状态码

| 码 | 场景 |
| --- | --- |
| 200 | `application/vnd.openxmlformats-officedocument.spreadsheetml.sheet`，文件名 `IQC-检验台账-yyyyMMddHHmmss.xlsx` |
| 404 | 无匹配检验单（`{ code: 404, message: "没有符合当前筛选条件的检验单" }`） |
| 400 | 命中数 > 5000，提示缩小日期或筛选范围；**不会截断后悄悄导出** |

> 前端 `/history` 筛选区「导出台账」按钮调用此端点；blob 错误响应由 `api/blobDownload.ts` 解出 `ApiError.message` 后自行提示，统一拦截器不重复弹红条。

---

## 4.3. POST /api/inspection-order/draft（中途存草稿，P2-2）

录入过程中断时落库保存，但**跳过三级判定**，状态置 `Draft`，供后续续录/提交。**新建草稿同样校验 RC 行唯一性**（2026-11-23 修复）：原注释写「草稿不做 RC 行重复校验」，但数据库唯一索引 `IU_IQC_InspectionOrder_RCNumber_RCLineNo_InspectCount` 不允许同 RC 行同检验次数有两张单，重复新建草稿会在 `Insert` 阶段撞键、被异常过滤器打成 **500**；现提前拦截为 **409** 并给出可读提示（已有草稿→去检验查询续录；已有正式单→走复检流程）。

### 请求体

与 `POST /api/inspection-order` 完全相同（`InspectionOrderSubmitDto`），**额外支持 `DraftId`**（可空）。结构校验：`Items` 为空 → 400；`RCNumber` 为空/空白 → 400（与提交端点一致，必填）。

| 字段 | 类型 | 说明 |
| --- | --- | --- |
| `DraftId` | int? | 大于 0 → **就地更新**该草稿；不传/0 → 新建草稿。`GET /{id}` 回填草稿时会带回该值 |

> ⚠️ **为什么要 `DraftId`**：`InspectionOrder` 上有唯一索引 `IU_InspectionOrder_RCNumber_RCLineNo_InspectCount`，同一 RC 行同一检验次序只允许一张单。续录中再存草稿若走「先建新单、再删旧草稿」，`INSERT` 阶段就会撞索引报 `Cannot insert duplicate key row`（2026-11-18 实测踩坑）。就地更新不仅避开冲突，还不会让单号跳号。

### 处理

- **新建**（`DraftId` 为空）：先在**事务外**按 `FindByRCAndLine(rc, lineNo, 0)` 查重（提前 `return` 不留悬挂事务），命中即 409；通过后复用 `CreateOrder`（状态置 `Draft` 而非 `InProgress`）+ `SaveItemsAndRecords`（仅落库，不判定）。
- **更新**（`DraftId > 0`）：先校验（事务外，避免 `BeginTransaction` 后 `return` 留下悬挂事务）——不存在 → 404；`Status != "Draft"` → 409（已提交的单不能改回草稿）。随后 `ApplyOrderFields` 覆盖业务字段（**保留原单号与创建时间**）→ `RemoveChildren(order.Id)` 清空子表 → 重建。

同一事务；`InspectOrderItem.ItemResult` 保持 `Pending`，`InspectRecord.PassFail`（含 `Fail`）原样保留，便于续录后判定。

### 响应（200，`DraftResultDto`）

```json
{ "orderId": 9, "orderNo": "IQC-20260808-009", "status": "Draft" }
```

### 状态码

| 码   | 场景 |
| --- | --- |
| 200 | 草稿保存/更新成功 |
| 400 | 无检验项；收货单号 RC 为空/空白 |
| 404 | 指定 `DraftId` 的草稿不存在 |
| 409 | 指定 `DraftId` 的单已提交（非 Draft 状态），不能改回草稿；或**新建草稿时该 RC 行已被草稿/检验单占用**，消息区分「去检验查询续录」与「走复检流程」 |

> 前端用途：`InspectionEntry.vue` 阶段三「存草稿（不判定）」按钮 → `store.saveDraftOrder()`，复用 `buildSubmitDto()` 装配并附加 `draftId: continuingDraftId`。409 被 `http.ts` 全局静默（避免重复红条），`saveDraftOrder` 的 `catch` 单独弹黄色提示，用户能看到「已有草稿 / 走复检」的可读原因。

---

## 4.3.1 GET /api/inspection-order/{id}（草稿续录/详情回填，P3-①）

录入页「载入草稿继续录入」的数据源：按 `id` 返回 `InspectionOrderSubmitDto`，把已落库的草稿/检验单反向重建为提交 DTO（含逐件值），供前端 `InspectionEntry.vue` 还原三阶段网格。逐件 `pieces[].description` 来自 `DefectRecord`（按 `ItemId+PieceNo` 关联），把「不合格处理」区写过的描述一并回填，避免续录时输入框空白。

### 处理

- `InspectionOrder.FindById(id)` 找不到 → 404。
- `BuildSubmitDto(order)` 私有静态：按 `Id` 排序 `InspectOrderItem`，每项按 `PieceNo` 排序 `InspectRecord`，逐件映射为 `PieceValueDto`（数值型带 `MeasureValue`，视觉/性能带 `PassFail`）。`None` 哨兵保留（未录即 `None`/无 `MeasureValue`），确保续录后判定与原意一致。
- 回填 Id：`Draft` 单带 `DraftId`（走 `POST /draft` 就地更新草稿）；非草稿单带 `UpdateOrderId`（走 `POST /` 就地提交原单，供「继续检验」）。

### 响应（200，`InspectionOrderSubmitDto`）

与 `POST /api/inspection-order` 请求体同构（见 §4），可直接喂回 `buildSubmitDto()` 反序列化。

### 状态码

| 码   | 场景       |
| --- | -------- |
| 200 | 返回提交 DTO |
| 404 | 检验单不存在   |

> 前端用途：`InspectionHistory.vue` 行内「续录」按钮 → `router.push({ path:'/entry', query:{ draftId } })`；`InspectionEntry.vue` 挂载时若 `route.query.draftId` 存在，调 `store.loadDraftById(id)` → `getInspectionOrder(id)` → `loadDraft(dto)` 反向映射回网格（`stage=3`）。
> 提交时先 `deleteDraft(continuingDraftId)` 再落新单（避免重复单）；**续录中再存草稿**则带着 `draftId` 走就地更新（见 §4.3），草稿始终只有一张。
> 响应中 `draftId` 仅在单据为 `Draft` 状态时返回该单 Id，已提交的单返回 `null`。

---

## 4.3.2 DELETE /api/inspection-order/{id}（删除草稿，P3-①）

仅允许删除 `Status="Draft"` 的草稿；已提交（InProgress/Completed/Review）或已处置的检验单不可删除（防止误删已生效数据）。

### 处理

1. `InspectionOrder.FindById(id)` 找不到 → 404。
2. `Status != "Draft"` → 409（提示「仅草稿可删除；已提交/已处置的检验单不可删除」）。
3. 同一事务按 `InspectRecord` → `InspectOrderItem` → `InspectionOrder` 顺序删除（先删子表再删主表，避免外键冲突）。
4. 返回 `Ok(new { code = 0, message = "草稿已删除" })`。

### 状态码

| 码   | 场景               |
| --- | ---------------- |
| 200 | 草稿已删除            |
| 404 | 检验单不存在           |
| 409 | 非草稿（已提交/已处置）不可删除 |

> 前端用途：续录提交前 `store.submit()` 内部调用 `deleteDraft(continuingDraftId)`，先清旧草稿再 `POST /api/inspection-order` 落新单；后续若需「草稿列表删除」按钮，可复用本端点（增 409 提示即可）。

---

## 4.4. POST /api/report 与 GET /api/report/{orderId}（检验报告，P2-3）

按检验单汇总项级与整批结论，返回结构化报告（`InspectionReportDto`），**不持久化**。对应 Doc/04 §4.5 / FR-08。

### 请求

- `POST /api/report`，body `{ "orderId": 5 }`（`ReportRequestDto`）；`OrderId<=0` → 400。
- `GET /api/report/{orderId}`：路径参数。

### 处理（`ReportController.BuildReport`）

1. `InspectOrderItem.FindAll(OrderId==id)` 取项；逐项 `InspectRecord.FindAll(ItemId==it.Id)` 统计 `PassFail==Fail` 件数（`FailCount`）。
2. `FailItemCount` = 单项结论为 `Fail` 的项数；`ItemResult` / `Disposition` 等直接来自库。
3. `DispositionDate` / `SubmitTime` 未录入（`== default`）以 `null` 返回；`GeneratedAt = DateTime.Now.ToString("o")`。

### 响应（200，`InspectionReportDto`）

```json
{ "orderId": 5, "orderNo": "IQC-20260808-005", "itemCode": "M001",
  "supplierCode": "S001", "status": "Completed", "disposition": "Reject",
  "dispositionApprover": "QC经理", "dispositionDate": "2026-08-08T11:00:00",
  "createTime": "2026-08-08T10:00:00", "submitTime": "2026-08-08T10:05:00",
  "itemCount": 1, "failItemCount": 1,
  "items": [ { "inspectItemCode": "V001", "itemName": "外观", "category": "Visual",
    "itemResult": "Fail", "isKeyItem": false, "forbidConcession": false,
    "sampleCount": 1, "failCount": 1 } ],
  "generatedAt": "2026-08-08T11:30:00.0000000+08:00" }
```

### 状态码

| 码   | 场景                   |
| --- | -------------------- |
| 200 | 生成/获取成功              |
| 400 | `OrderId<=0`（仅 POST） |
| 404 | 检验单不存在               |

> 前端用途：`InspectionHistory.vue` 行内「查看报告」→ `router.push(/report/:id)`；`ReportView.vue` 调 `getReport(id)` 展示，附「打印」（`window.print()`）。

---

## 4.5 POST /api/report/send（发送检验报告，FR-08，P3-② → B3 重构）

**两段式发送**：第一次不带 `Confirmed`（或 false）调用只做**预检**——解析收件人、算出主题、回预览，**不投递、不写日志**；
前端把预览摊给用户看（收件人 + 渠道 + 主题），用户确认后再带 `confirmed:true` 调一次，此时才投递并落 `SendLog`。

这样「点一下就发给供应商」这种不可撤回的动作被彻底挡住，且预检是零副作用的（取消即完全无事发生）。

### 请求体 `ReportSendRequestDto`

```json
{ "orderId": 5, "channel": "Screen", "confirmed": false, "language": "zh-CN" }
```

| 字段 | 说明 |
|---|---|
| `orderId` | 必填，`<=0` → 400 |
| `receiver` | 显式收件人（可选）。留空自动取供应商主联系人；多个以 `;` `,` `；` `，` 分隔，含 `@` 视为邮箱，否则按姓名匹配 `SupplierContact` |
| `channel` | 渠道，空 = `Screen`。大小写不敏感，当前支持 `Screen` / `Email`（**Email 需服务端 `Iqc:Smtp.Enabled=true`，未启用时投递返回 `success=false` 并写明原因**）；未知渠道 400 并列出可用渠道 |
| `confirmed` | **是否已二次确认**。false/缺省 = 只预检 |
| `language` | 主题与正文语言：`zh-CN`（默认）/ `en-US` |

### 处理（`ReportSendService.Send`）

1. 归一化渠道 → 取 `IReportChannel` 实现；未注册渠道抛 `IqcBusinessException` → 400。
2. **解析收件人**：
   - 显式 `receiver` 优先；
   - 否则取该供应商 `IsPrimary=true` 且邮箱非空的联系人（可多条）；
   - 无主联系人 → 按 Id 升序取第一条有邮箱的（**不群发整个通讯录**）；
   - 全部无邮箱 → 仍返回一个联系人，好让提示是「某某未填写邮箱」而不是含糊的「无联系人」。
   - 读联系人前 `SupplierContact.Meta.Cache.Clear(null, true)`：收件人是「马上就要发出去」的数据，缓存分钟级延迟会让人以为系统坏了。
3. `confirmed=false` → 直接返回 `needsConfirm=true` 的预览，**不投递、不写库**。
4. `confirmed=true` → 渠道投递：异常一律吞掉转 `Fail`（不允许把发送请求打成 500），随后写一条 `SendLog`。
5. 附件**延迟渲染**：只有 `IReportChannel.RequiresAttachment` 为 true 的渠道才会调 `AttachmentFactory` 生成 PDF，`Screen` 渠道零渲染开销。

### 响应（200，`ReportSendResultDto`）

```json
{ "orderId": 5, "orderNo": "IQC-20260808-005", "sentAt": "2026-11-17T07:41:55",
  "receiver": "张经理", "channel": "Screen",
  "subject": "[IQC] 进货检验报告 IQC-20260808-005 SMOKE-M-01",
  "message": "已发送（渠道 Screen）至 1 位联系人：张经理",
  "needsConfirm": false, "canSend": true, "success": true,
  "recipients": [{ "name": "张经理", "email": "zhang@smoke.com", "isPrimary": true }],
  "logId": 1, "status": "Success",
  "report": { "orderId": 5, "disposition": "Reject", "itemCount": 1 } }
```

### 状态码

| 码 | 场景 |
|---|---|
| 200 | 预检结果（`needsConfirm=true`）或发送回执 |
| 400 | `OrderId<=0` / 渠道不支持 / **已确认但收件人解析不出来** |
| 404 | 检验单不存在 |

### 渠道扩展（Q10 已答复：Screen 先行 + 可插拔）

`IReportChannel` 只有三样东西：`Name`、`RequiresAttachment`、`Dispatch(context)`。业务编排（收件人解析、二次确认、日志留痕）完全不用动。

| 渠道 | 注册方式 | 附件 | 备注 |
|---|---|---|---|
| `Screen` | `ReportSendService` 默认兜底注册 | 否 | 只生成屏幕回执，不对外投递 |
| `Email` | `Program.cs` 从 DI 注入 `SmtpReportChannel`（绑定 `Iqc:Smtp`） | **是**，自动渲染 PDF | 2026-11-21 落地，参数见《08》§8.1；未启用时仍注册，投递阶段给明确失败 |

配置形如（**密码生产用环境变量 `Iqc__Smtp__Password` 覆盖**）：

```json
"Iqc": { "Smtp": {
  "Enabled": false, "Host": "", "Port": 25, "UseSsl": false,
  "UserName": "", "Password": "", "From": "", "FromDisplayName": "NewLife.IQC", "TimeoutSeconds": 30
}}
```

`SmtpReportChannel.Dispatch` 把可预期失败（未启用 / 配置缺失 / 无邮箱 / 无附件 / SMTP 拒绝）全部吞成 `Success=false`，服务层照常写 `SendLog`；真正的程序异常才向上抛。单测用可替换的 `Sender` 委托构造邮件，不需要真 SMTP 服务器。

### 发送日志 `SendLog`（B3 重建为 11 列）

| 列 | 说明 |
|---|---|
| `OrderId` / `OrderNo` | 关联检验单 |
| `Channel` | Screen / Email / Print |
| `Receiver` | 联系人姓名（多个以 `;` 分隔） |
| `RecipientEmail` | 邮箱（多个以 `;` 分隔） |
| `Subject` | 主题 |
| `Sender` | 操作人（取 Cube 登录态；取不到则 null，不阻断发送） |
| `SendTime` | 发送时间 |
| `Status` | Success / Fail（**失败也落**，便于排查重发） |
| `Message` | 结果说明 / 失败原因（截断到 500 字符，防列溢出打断日志写入） |

> **每次发送一条日志**：同一单发两次会有两条（各自留痕），与 B1 的重放链同理，不做「更新同一条」。
> **历史列残留（已清理，2026-11-18）**：`SendLog.ReportId` 已从 `Model.xml` 移除，MSSQL 侧连同索引 `IX_SendLog_ReportId` 与默认约束一并 `DROP`。
> 删除前核对：2 行数据该列均为 `0`（占位默认值，未指向任何报告），`InspectReport` 此时无数据，故无信息丢失。

> 前端用途：`ReportView.vue`「发送给供应商」→ `previewReportSend()` 拿收件人 → `ElMessageBox` 二次确认（用 VNode 渲染，避免拼 HTML 的注入风险）→ `sendReport({ confirmed:true })` → 成功后在卡片顶部显示发送横幅（渠道 / 收件人 / 日志号 / 时间）。

---

## 5. POST /api/receipt

API-00 入口，把仓库收货单转成检验单 + 空白逐件网格，供检验员后续录入。

> **对外请用 `POST /api/integrations/receipts`**：建单逻辑完全相同（同一个 `ReceiptService.Import`），
> 差别只在认证 —— 外部端点走 `X-IQC-AppId` / `X-IQC-Token` + IP 白名单并写 `ApiLog`；
> 本节这个内部端点走 Cube 会话 + `IqcPermission`，供 SPA 与人工补录。详见《11》第 6 章。

### 请求体要点

```
ReceiptSubmitDto
├── RCNumber（必填）/ PONumber / SupplierCode / ReceivedQty / ReceiptDate
├── ExternalReceiptId  ← 幂等键
├── Source（默认 "Api"）
└── Lines: ReceiptLineDto[]
        { RCLineNo, PONumber, POLineNo(string), SequenceNo, ItemCode,
          ProductionBatchNo?, OrderQty, ReceivedQty }   // ProductionBatchNo：C-9，可空，随行快照到检验单抬头
```

> **`POLineNo` 是字符串**（与 `Model.xml` 一致），传数字会被模型绑定拒绝并返回字段级错误。

### 处理

全部委托 `ReceiptService.GenerateFromReceipt(receipt, lines)`，Controller 只做映射（创建人/时间由实体钩子按登录身份留痕，见 §13）。  
幂等命中（`ExternalReceiptId` 已存在）时返回 `isDuplicate=true` 且 `orderNos` 为空，**不重复建单**。

### 响应（200）

```json
{ "isDuplicate": false, "orderNos": ["IQC-20260808-003"] }
```

### 状态码

| 码   | 场景                                                         |
| --- | ---------------------------------------------------------- |
| 200 | 建单成功 / 幂等命中                                                |
| 400 | `RCNumber` 为空、`Lines` 为空、或物料无已发布方案（`IqcBusinessException`） |

### 生成结果形态（实测）

物料 M002 方案含外观（默认 5 件）+ 尺寸（默认 3 件）时，自动生成：

| 检验项     | 件号   | ValueType | PassFail      |
| ------- | ---- | --------- | ------------- |
| V001 外观 | 1..5 | 目视        | `Pass`（默认全合格） |
| D001 长度 | 1..3 | 数值        | `None`（未录入哨兵） |

检验单 `Status="Pending"`、`Disposition="Pending"`，等待检验员录入。

### 5.1 GET /api/receipt/lookup（RC 快速带入，2026-11-18 引入 / 2026-11-23 恢复为主入口）

录入页阶段一的**主录入入口**（2026-12-04 起位于阶段一卡片顶部，原同步横幅已按「ERP 推送为主」口径移除）：**只查已落库的收货单**，不调用 ERP。用户输入/扫码 RC 号 → 返回抬头 + 行列表 → 点「带入建单」后前端自动带入 RC / RC 行号 / 料号 / 供应商 / PO 行，并按料号加载已发布默认检验方案，五个抬头字段随即锁定；未查到收货单时才走下方手工填写兜底。

```
GET /api/receipt/lookup?rcNumber=RC-20260808-001
权限：[IqcPermission(EnterResult)]（与录入权限一致）
```

响应形态（键名为 .NET8 CamelCase 实际输出）：

```json
{
  "rcNumber": "RC-20260808-001",
  "poNumber": "PO-001",
  "supplierCode": "S001",
  "supplierName": "测试供应商",
  "receivedQty": 10,
  "receiptDate": "2026-08-08T00:00:00",
  "status": "Pending",
  "lines": [
    {
      "rcLineNo": 1,
      "poNumber": "PO-001",
      "poLineNo": "10",
      "sequenceNo": 1,
      "itemCode": "M001",
      "itemName": "测试物料",
      "orderQty": 10,
      "receivedQty": 10,
      "inspectCount": 0,
      "hasInspectionOrder": false,
      "existingOrderNo": null,
      "hasFrozenPlan": false
    }
  ]
}
```

| 字段 | 说明 |
| --- | --- |
| `hasInspectionOrder` | 用与提交端点相同的口径 `FindByRCAndLine(rc, lineNo, inspectCount)` 判定；`true` 的行前端置灰禁用，避免撞 `IU_IQC_InspectionOrder_RCNumber_RCLineNo_InspectCount` |
| `existingOrderNo` | 已建单时回传单号，前端提示「如需重检请走复检流程」 |
| `hasFrozenPlan` | `ReceiptLine.PlanId > 0`，表示该行曾冻结方案版本；当前前端按料号载入**默认已发布方案**并提示用户核对，版本级精确还原留待后续 |

状态码：

| 码 | 场景 |
| --- | --- |
| 200 | 查询成功 |
| 400 | `rcNumber` 为空/空白 |
| 404 | 未找到收货单（前端 `suppress404Message` 静默全局红条，自行给黄色提示） |

前端约定：带入成功后 RC、RC 行号、料号、供应商、PO 五个字段锁定为只读，用户需点「清除选择，手工填写」才能回到手工路径；作废单（`status=Voided`）与已有检验单的行不可带入。

### 5.2 GET /api/receipt/query（收货单查询页，2026-12-04 引入）

全员的只读查询入口，对应前端路由 `/receipts`（App.vue 一级菜单「收货单查询」）：按**收货单号 / 供应商编码 / 料号**三条件模糊查询收货单（抬头 + 行明细），每行附带其全部关联检验单（首检 + 历次复检多张全部列出），供「行已有检验单 → 链接直达」。

```
GET /api/receipt/query?rcNumber=&supplierCode=&itemCode=&pageIndex=1&pageSize=20
权限：仅类级 [EntityAuthorize]（登录即可，不加 IqcPermission——需求口径是「所有人只读查询」）
```

| 参数 | 说明 |
| --- | --- |
| `rcNumber` | 收货单号，模糊（Contains），可空 |
| `supplierCode` | 供应商编码，模糊，可空 |
| `itemCode` | 料号，模糊，可空；**经收货单行过滤**（抬头无料号列）：先查命中行的 ReceiptId 集合，再 `In` 过滤抬头，集合为空直接短路返回空分页 |
| `pageIndex`/`pageSize` | 分页；pageSize 默认 20、上限 50；全空条件 = 查最近收货单 |

实现要点（`Entities/Queries/EntityQueries.cs`）：

- `Receipt.Finder.SearchForQuery`：`FindCount + FindAll(exp, "Id Desc", null, skip, take)` 真·分页（与 `ChangeLog.SearchPaged` 同款），不做整表进内存；
- `ReceiptLine.Finder.FindReceiptIdsByItemCode` / `FindAllByReceiptIds`：料号过滤与一页行明细批查（免逐单 N+1）；
- `InspectionOrder.Finder.FindAllByRCNumbers`：按一页的 RC 号集合批查检验单，内存按 `RCNumber|RCLineNo` 分组挂到行上；
- 供应商名/物料名按编码带一次内存缓存解析（一页内同编码只查一次主数据）。

响应形态（键名为 .NET8 CamelCase 实际输出）：

```json
{
  "total": 1, "pageIndex": 1, "pageSize": 20, "totalPages": 1,
  "items": [
    {
      "rcNumber": "RC-001", "poNumber": "PO-001",
      "supplierCode": "S001", "supplierName": "测试供应商",
      "receivedQty": 10, "receiptDate": "2026-12-04T00:00:00",
      "status": "Pending", "source": "Api",
      "lines": [
        {
          "rcLineNo": 1, "poNumber": "PO-001", "poLineNo": "10", "sequenceNo": 1,
          "itemCode": "M001", "itemName": "测试物料", "productionBatchNo": "B001",
          "orderQty": 10, "receivedQty": 10,
          "inspectionOrders": [
            { "id": 42, "orderNo": "IQC-2026-0042", "status": "Completed",
              "disposition": "Accept", "inspectCount": 1, "isLocked": true }
          ]
        }
      ]
    }
  ]
}
```

前端链接收敛（`ReceiptQueryView.vue` 的 `orderLinkTarget`，后端权限仍为权威）：

| 检验单状态 | 目标 | 所需前端权限 | 无权限时 |
| --- | --- | --- | --- |
| Draft | `/entry?draftId={id}` | `EnterResult` | 纯文本单号 |
| Pending / InProgress | `/entry?orderId={id}` | `EnterResult` | 纯文本单号 |
| Review / Completed 等已流转单 | `/report/{id}` | `ViewReport` | 纯文本单号 |

状态码：200（含空分页，不返回 404）。

---

## 6. 统一异常处理

`NewLife.IQC.Web/Filters/ApiExceptionFilter.cs`，通过 `AddControllersWithViews(o => o.Filters.Add<ApiExceptionFilter>())` 全局注册。

### 作用域

仅处理 `Request.Path` 以 `/api/` 开头的请求，**不干扰 Cube 后台页面**（Cube 有自己的错误页链路）。

### 映射规则

| 异常                                  | HTTP | 响应体                                                               |
| ----------------------------------- | ---- | ----------------------------------------------------------------- |
| `IqcBusinessException`（预期业务中断，如缺方案） | 400  | `{ "code": 400, "message": "<业务文案，可直接展示>" }`                      |
| 其余未捕获异常                             | 500  | `{ "code": 500, "message": "服务器内部错误，请联系管理员" }`，完整堆栈仅写 `XTrace` 日志 |

### 统一错误体

```csharp
public class ApiError { public Int32 Code { get; set; } public String Message { get; set; } }
```

三个控制器内的 `BadRequest` / `NotFound` / `Conflict` 均返回 `ApiError`，保证前端错误处理只需一套解析逻辑。

> 修复前：`IqcBusinessException` 会直接 500 并把完整堆栈返回给调用方（开发者异常页），既不安全也不可用。

---

## 7. 落地踩坑记录（务必牢记）

### 7.1 XCode 空 ConnName 运行期崩溃 ★

**现象**：`ArgumentNullException: Value cannot be null. (Parameter 'connName')`，抛在 `EntitySession<T>.Create(connName, tableName)`。单测全绿但一跑宿主就 500。

**根因**：`Model.xml` 的 `<ConnName/>` 留空 → 生成 `[BindTable(ConnName = "")]` → 运行期解析为 null。**空串不会自动回落到配置里的 `Default` 连接**。单测之所以正常，是因为测试代码显式设置了 `Meta.ConnName`。

**正解**：在 `Model.xml` 写 `<ConnName>Default</ConnName>` 后 `xcode Model.xml` 重生成，得到 `[BindTable(..., ConnName = "Default")]`。保持"Model.xml 是单一事实源"，不手改 `.cs`。

**踩过的弯路（勿重蹈）**：

- 写启动钩子反射设置 `Meta.ConnName` —— **无效**。XCode 的 `Meta` 是**嵌套静态类**不是属性，`t.GetProperty("Meta", Static)` 恒返回 `null`，`?.SetValue` 静默空转，整个循环白跑。
- 改用 `dynamic` 赋值 —— 编译能过，运行仍 500（`Meta.ConnName` 是线程级覆盖，不影响请求线程）。
- 该启动钩子已归档留档（原 `src/NewLife.IQC/_obsolete_shims/DbConfig.cs.bak`，2026-12-01 清理垫片目录时删除，需要时从 git 历史或 `.workbuddy/tmp/shims-*` 取）。

### 7.2 XCode 驱动类型必须显式指定（2026-11-16 · 默认 MSSQL 踩坑）

- **现象**：三份 `appsettings` 连接串都已是 MSSQL，`DAL.ConnStrs["Default"]` 与 `DAL.Create("Default").ConnStr` 都显示 MSSQL，但启动日志仍是 `初始化数据库：Default/SQLite`，业务请求抛 `SQLiteMetaData.CreateDatabase` 的 500。
- **根因**：XCode 官方源码 `DbFactory.GetProviderType(connStr, provider)` 在连接串没有 `provider` 参数且实参为 null 时，**默认返回 SQLite 提供者**（末尾直接 `return _dbs[DatabaseType.SQLite].GetType()`）。连接串负责「连哪里」，驱动类型独立推断——两者不一致就走错数据库。
- **修复**：`Program.cs` 在 `AddCube()` 之前调用 `DAL.AddConnStr("Default", conn, null, "SqlServer")`，第 4 参显式指定 provider；该 API 会覆盖同名连接并重置已建 DAL 实例。
- **验证**：日志变为 `初始化数据库：Default/SqlServer`；MSSQL `IQC` 库由 XCode 自动建立 19 张业务表；登录后 `GET /api/item-masters` 返回 200。
- **注意**：`NewLife:Data:Default` 双写只保证连接串来源，不能修正驱动类型；不要只看连接串就以为切换成功，必须看启动日志的 `/SqlServer` 标记。
- **系统库同样适用**：2026-11-16 已将 `Membership` / `Log` / `Cube` 一并切到 MSSQL（`Cube` 保持 `MapTo=Membership` 继承驱动）。原有 263 行系统数据（admin、4 角色、46 菜单、113 参数等）从 SQLite 迁移至 MSSQL，源库备份在 `bin/Data/*.bak_20261116`。启动日志应见 `Default` / `Membership` / `Log` / `Cube` 四行均为 `/SqlServer`；验证 `admin` 登录（Cube 初始密码为 `admin`，**本项目开发库已改为非默认密码，向管理员索取**）与 `GET /Sso/UserInfo` 返回管理员角色（2026-11-17 切 MVC 版后端点已换，原 `/Auth/Info` 不再存在）。


### 7.3 `NewLife.Cube` 与 `NewLife.Cube.Core` 同时引用必炸（2026-11-17）

- **现象**：`CS0433: 类型"EntityController<T>"同时存在于"NewLife.Cube"和"NewLife.Cube"中`。
- **根因**：两个包**同版本号、同程序集名**（`lib/net8.0/NewLife.Cube.dll`），一个是 WebAPI 版、一个是 MVC/Razor 版，属于「二选一」而非「主包 + 扩展包」。注意报错里两个程序集显示同一个名字，极易看懵。
- **修复**：Web 与 Tests 两个 csproj 统一成同一个包。当前选 MVC 版 → 都写 `NewLife.Cube.Core`。

### 7.4 SQLite 相对路径解析基准

`Data Source=App_Data/NewLife.IQC.db` 的相对路径按**应用基目录**解析，即 `bin/Debug/net8.0/App_Data/`，**不是**进程工作目录。排障时别找错库文件。

> **2026-11-16 更新**：默认运行库已改为 SQL Server（`Initial Catalog=IQC`），SQLite 仅用于单元测试的临时隔离库。上述路径说明只对历史配置或通过环境变量临时覆盖的场景有效。

### 7.5 `[controller]` 令牌不做 kebab 转换

详见 §2 说明。路由一律写显式模板。

### 7.6 本机开发环境注意

- 用 `dotnet xxx.dll` 启动时进程名是 `dotnet`，按名 kill 不掉；改用 apphost `bin/Debug/net8.0/NewLife.IQC.Web.exe` 启动，便于 `Stop-Process -Name NewLife.IQC.Web`。
- 残留宿主进程会锁 `bin` 下 DLL 导致 MSB3021/MSB3027 构建失败，重编译前先确认已停服。

### 7.7 `sqlcmd` 执行含中文的 UTF-8 脚本必须带 `-f 65001`（2026-11-23）

`Doc/sql/**` 下脚本都是**无 BOM 的 UTF-8**，而 `sqlcmd` 15 默认按 ANSI(GBK) 读文件：中文注释/字面量被错误解码后，整批语句会**静默不执行**——`-b` 返回 0、`EXIT=0`，但库里一列都没加，极易误判成「已迁移」。表现与排查结论：

| 现象 | 结论 |
|---|---|
| `sqlcmd -i xxx.sql -b` 返回 0，但 `sys.columns` 查不到新列 | 编码没对上，脚本被当注释吞了 |
| 把脚本里非 ASCII 字符替换成 `?` 后同一命令立刻生效（中文名也变成 `????`） | 印证是编码问题，**不要**用这招当解法 |
| 加 `-f 65001` 后正常执行、幂等重跑 `(0 rows affected)` | 正解 |

另外 Git Bash 下**不要**给 `sqlcmd -i` 传 Windows 绝对路径（`C://tmp//x.sql`），该版本会报 `Error occurred while opening or operating on file C:`；先 `cd` 到目录用相对路径，或把脚本放进工程目录再执行。

---

## 8. 测试覆盖


### 单元/集成测试（xUnit，**290/290** 通过）

`NewLife.IQC.Tests/ApiControllerTests.cs` 直接调用控制器动作方法（不启 TestServer），事务与判定走真实服务层，每个测试用唯一连接名的临时 SQLite 库。引擎层另由 `JudgerTests.cs` 覆盖。

| 用例                                                                                                                                                           | 覆盖点                       |
| ------------------------------------------------------------------------------------------------------------------------------------------------------------ | ------------------------- |
| 检验单提交：落库 + 三级判定 + 整批结论 + 录入标记                                                                                                                                | L1/L2/L3 判定、D-01 翻标记、事务落库 |
| 检验单提交：同一 RC 行重复提交返回 409                                                                                                                                      | 重复拦截                      |
| 检验单提交：性能型标记不合格应判 Fail（英文 ValueType P0-1+P0-2）                                                                                                                | 性能型切换判定、ValueType 归一化     |
| 方案查询：返回已发布默认方案适用项                                                                                                                                            | 方案 + 明细 + 字典名             |
| 方案查询：无方案返回 404                                                                                                                                               | 业务分支                      |
| 物料查询：返回启用物料 + 关键字匹配 + 禁用项不出现 + 供应商联表                                                                                                                         | P1-1                      |
| 缺陷照片：上传 + 列表 + 取图字节（multipart，逐件级）                                                                                                                           | P1-2                      |
| 收货建单：生成检验单且外部单号幂等                                                                                                                                            | 幂等键、自动建单                  |
| 引擎：性能型直接采用录入判定（与目视同权）                                                                                                                                        | P0-1 引擎层回归                |
| 缺陷字典：只下发启用项 / 按类别过滤 / 提交带 DefectCode 落库并回填 / 只选类型不写描述也落库 / 编码超 50 字符 400（`DefectTests` 5 项）                                                              | C-2 字典口径                  |
| 照片分类：类型落库（大小写归一）/ 按类型过滤 / 非法类型 400 且不落库不落文件（`DefectPhotoTypeTests` 2 项）                                                                                     | C-3 照片分类                  |
| 关键项依据：方案接口下发 / 提交落 `InspectOrderItem.Basis` 并回填 / 报告项目列折行追加（中英）（`BasisTests` 3 项）                                                                                    | C-4 依据追溯                  |
| 缺陷分析：只统计已出结论批次 / Pareto 降序与累计占比（分母只算已分类）/ 字典缺失回落编码与 Unknown 类别 / 关键项按批次去重且非关键项不计 / top 截断保留类型总数 / 空区间不抛（`DefectAnalysisTests` 6 项）
| 让步边界：缺范围 400 且不锁定 / 四字段落库并写变更日志 / 改为接收时清空（`ConcessionBoundaryTests` 3 项）                                                                                        | C-5 让步边界                  |
| 检验单查询：物料/供应商筛选 + 无匹配 + 分页（PageSize=2→Items=2/Total=3/TotalPages=2）                                                                                           | P2-1 四维筛选 + 手写分页          |
| 存草稿：含 1 件不合格视觉件 → 200 + Status=Draft；库内 ItemResult=Pending、PassFail=Fail 保留、不判定                                                                              | P2-2 draft 端点             |
| 报告：提交 Reject 单 → Post/Get 均返回 Disposition=Reject、ItemCount=1、FailItemCount=1、Items[0].FailCount=1；Get(99999)→404                                             | P2-3 报告端点                 |
| 草稿续录详情：Draft 单（视觉 Fail + 尺寸 2 件超差）→ GetById 还原 ItemCode/SampleMode/2 项，dim.Pieces=2 且 PieceNo=2 的 MeasureValue=51.00、视觉 PassFail=Fail；GetById(99999)→404 | P3-① 详情回填                 |
| 草稿删除：Draft → Delete 200 → GetById 404；重提同 DTO 后 Delete 返回 409（已提交不可删）                                                                                        | P3-① 删除草稿                 |
| 报告推送：提交 Reject 单 → Send 返回 SentAt 非空、Channel=Screen、Report.Disposition=Reject；Send(99999)→404                                                                | P3-② 报告推送（FR-08）          |
| 外部接口认证 9 项：合法凭证 / 错误 Token / 未登记 appId / IP 不命中 / CIDR 命中 / 关闭 IP 校验 / 通配符 / 配置禁用 / 缺请求头                                               | A1 `ExternalApiAuthenticator` |
| 主数据同步 6 项：供应商与物料 Upsert 幂等、联系人与本地质量字段不被覆盖、事务提交可见、缺自然键跳过                                                                    | A2/A3 `MasterDataSyncService` |
| 对外结果查询 3 项：按 PO 行精确命中、单号精确不误命中、分页总数正确                                                                                              | A4 `SearchForIntegration`     |
| 收货单取消 2 项：关联检验单全部置 `Voided`、重复调用幂等（第二次 affected=0）                                                                                     | A5 `VoidByRCNumber`           |
| 复检 3 项：生成 `InspectCount+1` 且逐件网格重置、未完成单拒绝复检、已作废单拒绝复检                                                                                 | A5 `RecheckService`           |
| 接口日志写入 5 项：成功落库（路径/账号/状态码/完整入参）、400 记 Fail、异常记 500、非外部路径不写、GET 不存入参                                        | B1 `ApiLogFilter`             |
| 接口日志查询 4 项：结果与路径过滤 + 分页、逐页不重复与越界页（数据库侧分页）、区间超 90 天拒绝、分页返回 `CanReplay`                                     | B1 `ApiLog.SearchPaged`       |
| 重放 8 项：供应商同步重放写链、重复重放两条链、缺入参 409、未知路径 400、收货单不存在 404、结果查询复用查询串、日志不存在 404、路径/查询串解析                  | B1 `IntegrationReplayService` |
| 报告导出 27 项：Excel 合法性/中英表头、PDF 合法性/60 项跨页、字体解析、ZIP 重名、格式与语言解析、公差文本 4 例、单份与批量端点 7 例、**水印 4 例（文案口径 2、Excel 页眉 1、PDF 透明度 1）**                          | B2 / C4 `Reporting/*`              |
| 报告发送 29 项：收件人解析 7（主联系人优先/无主取最早/无联系人/显式邮箱/显式姓名命中与未命中/多收件人去重）、二次确认与日志 4、渠道 7（默认/大小写/未知/投递失败/抛异常/附件按需与跳过）、通知内容 3、端点 6 | B3 `ReportSendService`        |
| 邮件渠道 6 项：渠道元数据、未启用拦截、缺配置/收件人/附件拦截、邮件构造与收件人去重、SMTP 异常吞成失败、渠道注册与大小写匹配 | A2 `SmtpReportChannel`       |
| 台账导出 5 项：字段列数、筛选生效、无匹配 404、超 5000 行 400、与列表查询口径一致 | P2-6 `InspectionLedgerExporter` |
| 生产批号：ERP 随行下发落收货行并带入抬头 / 未下发仍建单 / 手工提交落库并回填 / 超 50 字符 400 / 续录未带不抹原值 / 按批号跨 RC 模糊筛与台账口径一致（`ProductionBatchTests` 6 项）
| 健康检查 4 项：存活端点匿名可达、就绪端点正常 200、DB 探针失败 503、不泄漏堆栈；日志归档 3 项：按日期名归档、超期打包、源文件删除幂等 | `HealthController` / `LogArchiver` |
| 草稿 409 1 项：新建草稿撞 RC 行唯一索引返回 409 且提示可读 | RC 行唯一性 |
| 不合格描述 1 项：提交落 `DefectRecord`、详情回填 `pieces[].description`、草稿续录不重复写 | `PieceValueDto.Description` |
| 草稿就地提交 1 项：保留单号 + 草稿阶段照片按检验项重挂到新 `ItemId` | v2.32 `UpdateOrderId=Draft` |
| 复检 3 项：生成 `InspectCount+1` 且逐件网格重置、未完成单拒绝、已作废单拒绝；**v2.33 补 1 项**：同 RC 行已有未完成复检单时端点返回 409 且不发新单 | A5 `RecheckService` / `{id}/recheck` |
| DI 守卫 1 项：反射扫描全部控制器构造函数，禁止裸 `*Options` 参数（容器里只有 `IOptions<T>`）；并断言确实扫到了参数，避免测试形同虚设 | `DependencyInjectionTests` |
| 整改 8 项：登记快照与默认值 / 只有拒收或让步单可登记 / `Cause` 必填与超长 / `Pass` 闭环 `Fail` 保持 Open / 验证必须给批号且结论限定枚举 / 闭环后不可改不可重复验证 / 按 RC 行带出未闭环跨单 / 控制器 400-404-正常路径（`RectificationTests` 8 项） | C-10 `RectificationService` |

> 测试总数演进：47（含 P3 三项）→ 56（A1 认证 9 项）→ 62（A2/A3 同步 6 项）→ 70（A4/A5 共 8 项）→ 86（B1 接口日志与重放 16 项）→ 109（B2 报告导出 23 项）→ 138（B3 报告发送 29 项）→ **139**（草稿续录就地更新 1 项）→ **147**（审计字段填充/更新/无上下文/全表接入 8 项）→ **148**（显式 null 兜底 1 项）→ **189**（拉取模式 API-07/08/09、方案模板化、RC 带入等批次累计）→ **203**（方案绑定、料号后台标题回显等再累计）→ **212**（B4 统计 6 + C1 工作台 3）→ **221**（C2 供应商联系人 9 项）→ **229**（C3 变更日志 8 项）→ **233**（C4 报告水印 4 项）→ **239**（A2 邮件渠道 6 项）→ **240**（A4 接口日志分页 1 项）→ **252**（台账导出 5 + 健康检查/日志归档 7 项）→ **253**（草稿 RC 行查重 409）→ **254**（不合格描述 1 项）→ **255**（草稿就地提交重挂照片 1 项）→ **256**（复检并行拦截 1 项）→ **257**（DI 守卫：控制器不得注入裸 Options 1 项）→ **270**（C-2 缺陷字典 / C-3 照片分类 / C-4 关键项依据 / C-5 让步边界 13 项）→ **276**（C-11 缺陷分析 6 项）→ **282**（C-9 生产批号 6 项）→ **290**（C-10 轻量整改 8 项）。

### 端到端冒烟（真实宿主 + SQLite，7 项全通）

| #  | 请求                                                            | 期望           | 实测                                             |
| -- | ------------------------------------------------------------- | ------------ | ---------------------------------------------- |
| 1  | `GET /api/inspect-plan`（缺参）                                   | 400          | ✅ `{"code":400,...}`                           |
| 2  | `GET /api/inspect-plan?itemCode=NOTEXIST`                     | 404          | ✅ `{"code":404,...}`                           |
| 3  | `POST /api/inspection-order`                                  | 200 + Reject | ✅ `disposition:"Reject"`、`hasKeyItemFail:true` |
| 4  | `POST /api/receipt`（物料无方案）                                    | 400 业务提示     | ✅ 业务文案，无堆栈                                     |

> 注：#4 为 v2.56 前口径的历史实测。v2.56 起「物料无方案」改为**降级建空单 200**（响应带 `noPlanWarnings[]`），缺物料主数据仍 400——与前端录入页「未配置方案可手动添加检验项」口径对齐。
| 5  | `POST /api/inspection-order`（重复 RC 行）                         | 409          | ✅ 含已存在单号提示                                     |
| 6  | `POST /api/receipt`（首次）                                       | 200 + 单号     | ✅ `IQC-20260808-003`                           |
| 7  | `POST /api/receipt`（重放）                                       | 200 + 幂等     | ✅ `isDuplicate:true`                           |
| 8  | `POST /api/inspection-order/{id}/disposition`（让步接收未填批准人）      | 400          | ✅ 必填校验                                         |
| 9  | `POST /api/inspection-order/{id}/disposition`（让步+批准人）         | 200 + 锁定     | ✅ `IsLocked:true`、`Disposition:Concession`     |
| 10 | `POST /api/inspection-order/{id}/disposition`（已锁定再处置 / 拒收改接收） | 409          | ✅ 不可覆盖                                         |

落库核验：单号规则 `IQC-yyyyMMdd-NNN` 正确、逐件网格件数与 `ValueType` 正确、`None` 哨兵按预期写入、超差项 `ItemResult=Fail` 且整批 `Reject`。

### A 批次外部接口冒烟（真实宿主，2026-11-16）

| # | 请求 | 期望 | 实测 |
|---|---|---|---|
| 1 | `GET /api/integrations/results`（无凭证） | 401 | ✅ `HTTP 401` |
| 2 | `GET /api/integrations/results`（有凭证、无任何条件） | 400 | ✅ `{"code":400,"message":"请至少提供一个查询条件（...）"}` |
| 3 | `GET /api/integrations/results?poNumber=X&pageSize=5` | 200 | ✅ `{"total":0,"pageIndex":1,"pageSize":5,"totalPages":0,"items":[]}` |
| 4 | `POST /api/integrations/receipts/cancel`（不存在的 RC） | 404 | ✅ `HTTP 404` |
| 5 | `POST /api/inspection-order/{id}/recheck`（未登录） | 401 | ✅ `HTTP 401` |

### B1 接口日志与重放冒烟（真实宿主 + SQL Server，2026-11-16）

| # | 请求 | 期望 | 实测 |
|---|---|---|---|
| 1 | `POST /api/integrations/suppliers`（带 body） | 200 | ✅ `{"inserted":1,...}`，落库 1 行日志、`ReplayPayload` 94 字节 |
| 2 | `POST /api/integrations/item-masters` | 200 | ✅ `{"inserted":1,...}`，日志 `ReplayPayload` 106 字节 |
| 3 | `GET /api/integrations/results`（无条件） | 400 | ✅ 日志 `Result=Fail`、`StatusCode=400`、无入参 |
| 4 | `POST /api/integrations/receipts/cancel`（不存在 RC） | 404 | ✅ 日志 `Result=Fail`、`StatusCode=404` |
| 5 | `GET /api/integration-log`（未登录） | 401 | ✅ `HTTP 401` |
| 6 | `GET /api/integration-log?pageSize=5`（admin） | 200 + 5 条 | ✅ `total:5`，字段齐备（`callerIp=127.0.0.1`、`canReplay=true`） |
| 7 | `GET /api/integration-log/1` | 200 + 空重放链 | ✅ `replays:[]` |
| 8 | `POST /api/integration-log/1/replay`（首次） | 200 + 新日志 | ✅ `newLogId:6`、`供应商同步完成：新增 0，更新 1，跳过 0` |
| 9 | 同一日志再重放一次 | 200 + 第二条链 | ✅ `newLogId:7`，详情 `replays` 变 2 条、`operator=admin` |
| 10 | `POST /api/integration-log/5/replay`（取消不存在 RC） | 200 + `success:false` | ✅ `statusCode:404`、新日志 `Result=Fail` |
| 11 | `POST /api/integration-log/999999/replay` | 404 | ✅ `HTTP 404` |

落库核验（SQL 直查 `ApiLog`）：原始调用 `IsReplay=0 / SourceLogId=0 / Operator=null`；重放行 `IsReplay=1 / SourceLogId=源Id / Operator=admin`，`Insert` 语句中 `ReplayPayload` 原文完整。

### B2 报告导出冒烟（真实宿主 + SQL Server，2026-11-17）

| # | 请求 | 期望 | 实测 |
|---|---|---|---|
| 1 | `GET /api/report/1/export?format=xlsx` | 200 + xlsx | ✅ 7,956 B，`PK` 魔数，`filename=IQC-SMOKE-B2-1.xlsx` |
| 2 | `GET /api/report/1/export?format=pdf` | 200 + PDF | ✅ 61 KB（含字体子集），`%PDF-` |
| 3 | 同上 `lang=en-US` | 200 + 英文版 | ✅ 50 KB，抬头 `Order No.:`、表头 `Description / Specification / Sampled` |
| 4 | `format=docx` | 400 | ✅ `{"code":400,"message":"format 仅支持 xlsx 或 pdf"}` |
| 5 | 不存在的单号 | 404 | ✅ `HTTP 404` |
| 6 | `POST /api/report/export` body `{orderIds:[1,999999],format:"pdf"}` | 200 + zip（1 条） | ✅ `IQC-Reports-20261117072328.zip`，含 `IQC-SMOKE-B2-1.pdf`，脏 Id 被跳过 |
| 7 | PDF 渲染比对（PyMuPDF 出图） | 无溢出 | ✅ 中英文各一版人工核对，表头/抬头/页码/签核区均正常 |

> 冒烟期间修掉三处排版缺陷：英文抬头标签压值、`Sampled` 与 `Inspection Item` 断词、表头单行溢出。均为实测发现，非推测。

### B3 报告发送冒烟（真实宿主 + SQL Server，2026-11-17）

| # | 请求 | 期望 | 实测 |
|---|---|---|---|
| 1 | `POST /api/report/send` `{orderId:1}`（无联系人） | 200 预检 + 拦截提示 | ✅ `needsConfirm:true, canSend:false`，文案「供应商 SMOKE-B1-01 未维护联系人…」，`SendLog` 仍 0 条 |
| 2 | SQL 直插联系人（`张经理 / zhang@smoke.com / IsPrimary=1`） | — | ✅ 插入成功；**首次预检仍读不到**（命中实体缓存）→ 已改为发送前清缓存 |
| 3 | 再次预检 | 200 + 收件人 | ✅ `canSend:true`、`recipients:[{name:张经理, email:zhang@smoke.com, isPrimary:true}]`，`logId:0` |
| 4 | `{orderId:1, confirmed:true}` | 200 + 落日志 | ✅ `success:true, status:Success, logId:1, receiver:张经理`，`subject:"[IQC] 进货检验报告 IQC-SMOKE-B2-1 SMOKE-M-01"` |
| 5 | 同单再确认一次 | 200 + 第二条日志 | ✅ `logId:2` |
| 6 | `{channel:"Email"}` | 400 | ✅ `不支持的发送渠道「Email」，当前可用：Screen` |
| 7 | `{orderId:999999, confirmed:true}` | 404 | ✅ `HTTP 404` |
| 8 | 后台路由注册校验 | 与既有基础数据一致 | ✅ `/api/Basics/SupplierContact` → 403（已注册），`/api/Basics/NoSuchThing` → 404（对照） |
| 9 | SQL 核验 `SendLog` | 字段完整 | ✅ 2 行；`OrderId/OrderNo/Channel/Receiver/RecipientEmail/Sender=admin/Status=Success/Message` 均正确，`SendTime` 为发送时刻 |

> 列结构核验（`INFORMATION_SCHEMA.COLUMNS`）：新增 `OrderNo(50)/Channel(20)/Receiver(200)/RecipientEmail(300→原 100)/Message(500)` 全部到位，宿主首启自动 `ALTER TABLE`。
> **`ReportId` 历史残留已清除**（2026-11-18）：`Model.xml` 早前已移除该列，MSSQL 侧本次连同索引与默认约束一并 `DROP`，启动日志不再有 `禁止手工修改表[SendLog]` 提示。
> 冒烟暴露的真实缺陷：**实体缓存让「刚维护的联系人发不出去」**（第 2 步）。修复为发送前 `Meta.Cache.Clear(null, true)`，并在第 3 步复验通过。

---


## 9. 下一步

1. ~~**查询类接口**：`GET /api/inspection-order`（列表 + 详情），供检验记录查询页与录入页回填。~~ ✅ **已实施（P2-1）**：列表查询 + 四维筛选 + 分页，前端 `InspectionHistory.vue` 已接入。
2. ~~**Cube 后台基础数据**：`EntityController<T>` 驱动物料/供应商/检验项字典/方案维护 + `ConfigController<T>` 系统参数（未录默认判定、抽样上限），替代当前手工播种。~~ ✅ **已实施（P3-③，2026-11-17 修正）**：`Areas/Basics/Controllers/` 下 7 个 `EntityController<T>` 子类（`ItemMaster`/`Supplier`/`SupplierContact`/`InspectItem`/`InspectPlan`/`InspectPlanLine`/`SysParam`），打 `[BasicsArea]` 后由 Cube 自动建菜单（根 `Basics` + 7 子项），中文 `[DisplayName]` 标注，提供 CRUD 维护页；命名空间与特性约束见 §10.2。
3. ~~**报告接口**：`POST /api/report`、`POST /api/report/send`（FR-08）。~~ ✅ **已实施（P2-3 + P3-②）**：`POST /api/report` + `GET /api/report/{orderId}` 生成/获取结构化报告（不持久化），前端 `ReportView.vue` 已接入；`POST /api/report/send`（FR-08）已按 B3 重构为两段式（预检 → 二次确认）+ `SendLog` 留痕 + 渠道可插拔，`ReportView.vue` 已加「发送给供应商」按钮与确认弹窗。
4. ~~**草稿续录/提交链路**：当前 `draft` 仅落库，`InspectionEntry.vue` 尚未提供「载入草稿继续录入」回填入口（待 P3 或录入页增强）。~~ ✅ **已实施（P3-①）**：新增 `GET /api/inspection-order/{id}`（反向重建 SubmitDto）+ `DELETE /api/inspection-order/{id}`（仅草稿可删，已提交/处置 409）；前端 `InspectionHistory.vue` 加「续录」按钮、`InspectionEntry.vue` 挂载时按 `route.query.draftId` 回填网格、`submit()` 先删旧草稿再落新单。
5. ~~**认证与权限**：当前 API 未鉴权。~~ ✅ **已实施（2026-11-16）**：Cube 内置 Membership + 自定义角色策略，详见 §11。
6. ~~**提交锁定与审核流**：FR-06/FR-07 特采/让步流程编排。~~ ✅ **已实施（P1-3）**：`POST /api/inspection-order/{id}/disposition` 独立审核端点，处置三态 + 批准人 + 锁定，前端三态流程已接入。

---


## 10. Cube 后台基础数据维护（P3-③）

`Program.cs` 已 `builder.Services.AddCube()` + `app.UseCube(env)`，NewLife.Cube 会为**每个 `[BindTable]` 实体自动生成约定路由的 CRUD 页**。本步在此基础上新增 9 个显式 `EntityController<T>` 子类（`NewLife.IQC.Web/Areas/Basics/Controllers/`），以获得**可中文标注、可覆写、可加权限**的维护页，而非依赖纯约定。

| 控制器                         | 实体                | 后台菜单名（[DisplayName]） |
| --------------------------- | ----------------- | -------------------- |
| `ItemMasterController`        | `ItemMaster`        | 物料主数据                |
| `SupplierController`        | `Supplier`        | 供应商主数据               |
| `InspectItemController` | `InspectItem` | 检验项目字典               |
| `InspectPlanController`     | `InspectPlan`     | 检验方案                 |
| `InspectPlanLineController` | `InspectPlanLine` | 检验方案明细               |
| `SysParamController`        | `SysParam`        | 系统参数                 |
| `SupplierContactController` | `SupplierContact` | 供应商联系人（B3 新增，报告发送收件人来源） |
| `ReceiptController`         | `Receipt`         | 收货单（RC 快速带入联调；远期由 ERP 推送）        |
| `ReceiptLineController`     | `ReceiptLine`     | 收货单行（与收货单配对，`RCNumber` 必须一致）      |

- 基类 `NewLife.Cube.EntityController<TEntity>`（来自当前使用的 `NewLife.Cube` 6.17.2026.1202；两个工程须引同一个包，与 `NewLife.Cube.Core` 二选一，详见 §10.1），`[DisplayName]` 驱动菜单 label。
- 未写种子/Init 代码：基础数据由上述维护页人工录入，替代原「手工播种」设想。
- 后续增强：在基控制器上加权限过滤（对应《01》权限矩阵）、系统参数（未录默认判定、抽样上限）从 `SysParam` 读取。

### 10.1 包选型：WebAPI 版 vs MVC 版（**当前：WebAPI 版**，2026-12-01 定案；2026-11-17 曾先用 MVC 版）★

**`NewLife.Cube` 与 `NewLife.Cube.Core` 是二选一，不能同时引用**：两者**同版本号、同程序集名**（`lib/net8.0/NewLife.Cube.dll`），同时引用必 `CS0433`。

| 包 | 形态 | HTML 管理界面来自 |
|---|---|---|
| `NewLife.Cube` | **WebAPI 版**：`EntityController<T>` 动作走特性路由 `api/[area]/[controller]`，**恒返回 JSON**（带 `Accept: text/html` 也一样） | 需另引皮肤包 `NewLife.Cube.Vue` |
| `NewLife.Cube.Core` | **MVC/Razor 版**：ASP.NET Core MVC 宿主 + Razor 视图（包内含 `/Areas/Admin/Views/User/Login.cshtml` 等真视图）+ SSO/OAuth + 导出 | 自带，不需皮肤包 |

**当前选型：`NewLife.Cube`（WebAPI 版）+ 皮肤包 `NewLife.Cube.Vue`**（2026-12-01 定案，切换实测见 §12.7），
两个工程（Web + Tests）必须引用同一个核心包，混用会冲突；皮肤包只需 Web 工程引用。

```xml
<!-- Web：魔方 WebAPI 版 + Vue 皮肤；与 NewLife.Cube.Core 同程序集名，二选一 -->
<PackageReference Include="NewLife.Cube" Version="6.17.2026.1202" />
<PackageReference Include="NewLife.Cube.Vue" Version="1.1.2026.1202" />
<!-- Tests：只需核心包，与 Web 保持一致 -->
<PackageReference Include="NewLife.Cube" Version="6.17.2026.1202" />
```

> **版本核对（2026-12-02 更新）**：官方已发布兼容 XCode 12.4 的稳定版，`NewLife.Cube` / `Cube.Vue` 升到 **`6.17.2026.1202` / `1.1.2026.1202`**（beta 组合退役，见 §12.7 第三轮）、`NewLife.XCode 12.4.2026.1201`、`NewLife.Core 12.1.2026.1201`、`NewLife.Agent 10.19.2026.1201`。升级过程、四条边的实测矩阵与验证协议见 **§12.7**。

#### 路由装配（两版都要；MVC 版缺则 `/Sso/*` 全 404）

`Program.cs` 末尾按官方 `dotnet new cube` 模板顺序写：

```csharp
app.UseCube(app.Environment);
app.UseAuthorization();                    // 官方模板要求：UseCube 之后必须紧跟
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=CubeHome}/{action=Index}/{id?}");   // 默认控制器是 CubeHome，不是 Index
app.MapControllers();                      // 我们的 [ApiController] + [Route("api/...")] 并存
```

- 缺 `MapControllerRoute` → **非区域控制器全 404**（`SsoController` 的 `/Sso/Token`、`/Sso/UserInfo` 等全靠约定路由匹配）。区域控制器（`/Admin/*`、`/Basics/*`）由魔方内部注册，不受影响。
- 默认控制器写成 `Index` 或省略 → **`/` 404**。魔方用 `CubeHome` 承担首页/皮肤选择。
- 不要再加 `app.MapGet("/", () => Results.Redirect("/Admin"))` 之类的兜底（曾这么写过，`ImplicitUsings=disable` 下还会因缺 `using Microsoft.AspNetCore.Http` 报 `CS0103: Results`），官方默认控制器方案更简洁。

#### 历史：Skin 方案（已不适用）

切 MVC 版之前用的是 WebAPI 版 + 皮肤包：`NewLife.Cube.Vue 1.0.2026.1030`，前端产物**编译时嵌入 DLL**（约 45MB），引用即生效、`UseCube()` 自动发现、不需改 `Program.cs`/不需物理 wwwroot/不需 npm 构建。启用后日志出现 `Enabled SPA skin: Vue3 + Element Plus (Vue)`。若将来切回 WebAPI 版，此方案仍有效。

### 10.2 自建区域的两个硬约束（2026-11-17 · 403 根因）★

基础数据区曾在**接口全部 `403`**，日志只说：

```
Design error! Menu [....SupplierContactController/Index] was not found during permission validation.
```

真因不是权限配置，而是**自建区域没被 Cube 认领**，两个约束必须同时满足：

1. **命名空间必须是 `<区域类命名空间>.Controllers`**。`AreaBase.RegisterArea` 里写死 `var ns = areaType.Namespace + ".Controllers"`，`MenuHelper.ScanController` 只挑 `Namespace` **完全相等**的类型建菜单；`AreaBase.Contains` 还要求控制器命名空间以 `.Controllers` 结尾。
   曾把区域类放 `NewLife.IQC.Web.Controllers.Basics`、控制器也放同名命名空间 → 推导出 `...Controllers.Basics.Controllers` → 一个控制器都扫不到 → 菜单表不建行 → 恒 403。
   **正确布局**：区域类 `NewLife.IQC.Web.Areas.Basics`（`Areas/Basics/BasicsArea.cs`）+ 控制器 `NewLife.IQC.Web.Areas.Basics.Controllers`（`Areas/Basics/Controllers/*.cs`）。
2. **控制器必须打区域子类特性 `[BasicsArea]`，不能写 `[Area("Basics")]`**。`AreaAttribute` 是普通特性，实例化它不会触发 `BasicsArea` 的构造函数；而 `AreaBase` 的**实例构造函数**里才调 `RegisterArea`（→ 自动建菜单 + 登记 `CubeService.AreaNames`）。Cube 自带区域同理：`MenuController` 打的是 `[AdminArea]` 而不是 `[Area("Admin")]`。
   用 `[Area("Basics")]` 时路由仍能匹配（`[area]` 令牌有了），所以**现象极具迷惑性**：接口可访问（401/403），但菜单永远不生成。

修正后启动日志出现：

```
Registering administration area [Basics], controller namespace [NewLife.IQC.Web.Areas.Basics.Controllers]
start------Initializing menu system of [Basics]------start
Insert Into Menu(...) Values('Basics',...,0,'NewLife.IQC.Web.Areas.Basics.Controllers',0,'/Basics',...)
Insert Into Menu(...) Values('ItemMaster','物料主数据',...,47,'/Basics/ItemMaster',...)
...（7 个子菜单，ParentId=47）
```

菜单落库形态（`Menu` 表）：根节点 `Basics` / `/Basics` / `ParentId=0` / `Sort=55`（取 `[Menu(55, true, Icon="fa-database")]`），7 个控制器菜单 `ParentId=47`、`Url=/Basics/{Controller}`（`WebHelper.TrimApiPrefix` 去掉 `/api` 前缀）。首次扫描会提示「没有任何角色拥有菜单[Basics]的权限」，超级管理员不受影响；普通角色需在后台「系统管理 → 角色」里勾选该菜单。

**验证**（MVC 版，`admin` 登录拿到会话 Cookie 后；开发库密码非默认，见 §7.2 注）：`/api/Basics/SupplierContact`、`/api/Basics/ItemMaster`、`/api/Basics/SysParam` 均 200；后台维护页 `/Basics/ItemMaster`、`/Basics/SupplierContact`、`/Basics/SysParam`、`/Basics/InspectPlan`、`/Admin/User` 均 200 `text/html` 且渲染真实数据（如「冒烟物料」）；`Menu` 表根节点 `/Basics` 存在，`/Admin/Menu` 列表首项即 `/Basics`。


---

## 11. 认证与权限（2026-11-16 立项 · 2026-11-17 改为魔方 MVC 版 OAuth2 + 会话 Cookie）

用户已确认两项决策：**认证走 Cube 内置 Membership**；**供应商数据隔离本期一起做**。
供应商账号与 SupplierCode 的绑定采用 **Cube 用户部门名（User.DepartmentName = SupplierCode）**，不新增映射表。
2026-11-17 切换到魔方 MVC 版（`NewLife.Cube.Core`）后，**认证链路整体换成魔方自带的 OAuth2 服务端**（用户拍板「魔方有类似的方案」，不自建令牌体系）。

### 11.1 认证链路（MVC 版 · 实测契约）

| 环节 | 实际契约 | 落地位置 |
|---|---|---|
| ① 换令牌 | `POST /Sso/Token`，`application/x-www-form-urlencoded`：`client_id`/`client_secret`/`username`/`password`/`grant_type=password` → `{"access_token","refresh_token","expires_in":7200,"scope":null}`（**snake_case**）；出错返回 `{"errcode":..,"error":".."}` | 前端 `api/auth.ts` → `login()` |
| ② 换会话 | `GET /Sso/Verify?access_token=..&redirect_uri=/` → **302**（`location: /`）+ `Set-Cookie: .Cube.Session=..` | 前端 `establishSession()` |
| ③ 取用户 | `GET /Sso/UserInfo?access_token=..` → `{"userid":1,"username":"admin","nickname":"管理员","rolename":"管理员","rolenames":"..","departmentname":..}`（`rolenames` 是**逗号分隔字符串**，不是数组） | 前端 `fetchAuthInfo()` |
| 会话载体 | `.Cube.Session` Cookie（`path=/`，非 HttpOnly）。**之后的 `/api/*` 完全靠它认证** | `axios` 实例 `withCredentials: true` |
| 登录认证 | 6 个 API 控制器类标 `[EntityAuthorize]`（无参 = 只需登录，不查菜单）+ `[Menu(0,false)]` 隐藏自动创建的菜单 | `Controllers/Api/*.cs` |
| 业务权限 | action 标 `[IqcPermission(IqcPermission.X)]`，`IAuthorizationFilter` 复用 `ManagerProviderHelper.TryLogin` 取用户，再交给 `CurrentUser.HasPermission`（**Cube 菜单授权为主，角色名映射兜底**，见 §11.4） | `Filters/IqcPermissionAttribute.cs`、`Security/IqcPermissionCatalog.cs`、`Security/IqcAccessPolicy.cs` |
| 未授权响应 | 按请求头分流：`Accept: application/json` 或 AJAX → **401 JSON** `{"code":401,"message":"没有登录或登录超时！"}`；普通浏览器 → **302** 跳 `/Admin/User/Login?r=..` | 前端 401 拦截因此**无需改动** |
| 登出 | `GET /Sso/Logout` 清服务端会话 | 前端 `logout()` |
| 其他端点 | `POST /Sso/PasswordToken`（JSON body，字段名是 `clientId` 而非 `client_id`，易踩坑）；`GET /.well-known/openid-configuration` | 备用 |

**注意**：`/Sso/Token` 的响应**也会下发一个 `.Cube.Session`，但那是未登录态**（拿它访问 `/api/*` 仍 302）。真正建立登录态的是第 ② 步 `/Sso/Verify`，**两步都不能省**。

### 11.2 `OAuthApp`（后台「Cube 区域 → 应用」）配置 ★

| 字段 | 要求 | 踩坑 |
|---|---|---|
| `Name` | 即 `client_id`，本项目用 `iqc-spa` | **未知 `client_id` 首次请求会被自动登记成 `Enable=0` 的空行**，表现为「应用[iqc-spa]不可用」 |
| `Enable` | 必须 `1` | 同上 |
| `Scopes` | **必须含 `password`**（`password`、`password,token`、`authorization_code,password` 均可） | 为空时报「应用[IQC 业务前端]不允许使用密码授权」 |
| `Secret` | 即 `client_secret`，前端 `VITE_IQC_CLIENT_SECRET` 必须一致 | 当前是**开发占位值 `IQC-SPA-DEV-SECRET`**，上线前须改为真实密钥 |

相关全局参数：`JwtSecret='HS256:bpyhxuhUleGgejG8'`、`TokenExpire=7200`、`TokenRefreshThreshold=900`、`TokenCookie=false`（保持默认，不要为了让 Bearer 生效去改它）。

### 11.3 为何放弃 `Authorization: Bearer`（耗时最久的坑）

MVC 版的 `EntityAuthorize` **不认单独携带的 JWT**。四种传法全部 401，且 `TokenCookie=true` 也无效：

```
Authorization: Bearer <token>   → 401
X-Token: <token>                → 401
?token=<token>                  → 401
?jwtToken=<token>               → 401
```

手工验签定位到根因：**签发端用 `client_secret` 原始串做 HMAC key**（实测 `key='bpyhxuhUleGgejG8'` 与 `key='HS256:bpyhxuhUleGgejG8'` 都能验过），而校验端 `TokenService.ParseSecret` / `CubeSetting.JwtSecret` 会按 `算法:密钥` 拆分、只取后半段。即使把 `OAuthApp.Secret` 改成纯 key 让两端签名一致，Bearer 仍然 401 —— 说明问题不在签名，而在 MVC 版的授权过滤器只走会话/登录态。

**结论**：JWT 在 MVC 版里只当「登录凭证兑换券」用 —— 拿到它立刻换会话 Cookie，之后一切靠 Cookie。服务端日志受安全策略限制读不到，此结论由「二分探测端点 + 手工验签」推出。

### 11.4 权限模型：Cube 菜单授权为主，角色名映射兜底（2026-11-23）★

**目标**：审核、删除这类动作「谁来做」由**魔方后台配置**决定，改配置即生效，不写死在代码里、不自建角色表。

#### 权限资源 = 一条隐藏菜单

魔方的权限模型是「**菜单即资源**」：`Menu` 表每行是一个可授权资源，`Menu.Permission` 声明该资源有哪些子权限位
（本项目统一写 `1#查看,2#添加,4#修改,8#删除`）；`Role.Permission` 存「授权结果」，格式 `菜单ID#权限位组合`，逗号分隔，
如 `52#4` 表示拥有 52 号菜单的「修改」位、`52#-1` 表示全部权限位。判定用 `User.Has(menu, flags)`，会把用户**多个角色**的权限位合并。

因此本项目把 11 个业务动作各映射成**一条隐藏菜单**（`Visible=0`，不进导航，只作权限资源）：

| 业务权限点 | 菜单 `Name` | 后台显示名 | 所需权限位 |
|---|---|---|---|
| `CreateOrder` | `IQC_CreateOrder` | IQC 创建检验单 | 修改 |
| `EnterResult` | `IQC_EnterResult` | IQC 录入检验结果 | 修改 |
| `SubmitOrder` | `IQC_SubmitOrder` | IQC 提交检验单 | 修改 |
| `DeleteOrder` | `IQC_DeleteOrder` | IQC 删除检验单 | **删除** |
| `ReviewDisposition` | `IQC_ReviewDisposition` | IQC 审核处置结论 | 修改 |
| `ManageRectification` | `IQC_ManageRectification` | IQC 整改登记与验证 | 修改 |
| `ConfigurePlan` | `IQC_ConfigurePlan` | IQC 配置基础数据 | 修改 |
| `SendReport` | `IQC_SendReport` | IQC 发送检验报告 | 修改 |
| `ViewReport` | `IQC_ViewReport` | IQC 查看内部报告 | **查看** |
| `ViewSupplierReport` | `IQC_ViewSupplierReport` | IQC 查看供应商报告 | **查看** |
| `SystemAdmin` | `IQC_SystemAdmin` | IQC 系统管理 | 修改 |

映射表在 `Security/IqcPermissionCatalog.cs` 的 `All` 里，`Sort` 9001–9011 排在框架菜单之后。
**新增权限点必须同步三处**：`IqcPermission` 枚举、`IqcPermissionCatalog.All`、`IqcAccessPolicy.RoleMap`（兜底用）；漏登记会被单测 `PermissionCatalog_CoversAllPermissions` 拦下。

#### 登记与授权（运维动作）

1. **自动登记**：宿主启动后 `IqcPermissionMenuHostedService` 调 `EnsureMenus()`，按菜单名判重，缺哪条补哪条（幂等，重复启动不会重复插）。
2. **兜底授权**：新登记的资源默认谁都没有。为避免「登记完新资源，现存管理员立刻全部 403」，`EnsureMenus` 在**本次有新建**时，
   给**权限串里出现任意 `#-1`（即「全部权限」）的角色**追加这些资源；没有 `-1` 的角色不动（自动扩张普通角色的授权属于越权）。
3. **人工授权**：Cube 后台「系统管理 → 角色」→ 选角色 → 勾选 `IQC_*` 菜单的对应权限位 → 保存。
   权限走实体缓存，保存后刷新页面即生效，**不需要重启**。

#### 解析流程（`IqcPermissionCatalog.Resolve`）

```
当前用户（IManageUser）
  └─ 是 XCode 用户实体？否 ──→ 解析不出，走兜底
  └─ 逐个权限点：Menu.FindByName("IQC_Xxx") 存在？
        ├─ 不存在 ──→ 跳过（并保持 resolved=false）
        └─ 存在 ──→ resolved=true；User.Has(menu, 所需位) ? 授予 : 不授予
```

- `resolved = true`（至少一条资源菜单存在）→ **严格模式**：以 Cube 授权为准，没授权就 403，角色名不再参与判断
  （否则等于留了一个「按角色名自动通过」的后门）。
- `resolved = false`（首次部署尚未登记、或登记异常）→ **兼容模式**：回退 `IqcAccessPolicy` 角色名映射，
  避免「刚上线还没配权限」把所有人挡在门外。启动日志里出现「回退到角色名映射」即表示处于此模式。

> **为何不直接用 `EntityAuthorize(PermissionFlags)`**：Cube 6.16 的 `PermissionFlags` 仅 `None/Detail/Insert/Update/Delete/All`
> 五个粗粒度位，无法区分「提交」与「审核」、「查看报告」与「发送报告」；带权限位的 `EntityAuthorize` 还要求菜单存在，否则拒绝。
> 把每个动作映射成一条隐藏菜单既保留了魔方的授权模型，又能表达细粒度动作 —— 管理员在同一个界面里配，不需要理解两套权限。
>
> **注意**：`RolePermissionHelper.OwnedFlags` 在 6.16.x 里是 `internal`（XML 文档有、调不到，编译报 `CS0117`），
> 故一律改用等价的公开 API `User.Has(menu, flags)`——这条与具体版本无关，升级后无需再验。

### 11.5 角色权限矩阵（兼容期默认映射）

下表是 `IqcAccessPolicy.RoleMap`，**只在 `resolved=false` 时生效**；严格模式下一切以角色管理里的勾选为准。

| 权限点 | 管理员 | 主管 | QE | 检验员 | 供应商 |
|---|---|---|---|---|---|
| `CreateOrder` 建单 | ✅ | ✅ | — | ✅ | — |
| `EnterResult` 录入/草稿 | ✅ | ✅ | — | ✅ | — |
| `SubmitOrder` 提交 | ✅ | ✅ | — | ✅ | — |
| `DeleteOrder` 删草稿 | ✅ | ✅ | — | — | — |
| `ReviewDisposition` 审核处置 | ✅ | ✅ | ✅ | — | — |
| `ManageRectification` 整改登记/验证 | ✅ | ✅ | ✅ | — | — |
| `ConfigurePlan` 方案配置 | ✅ | ✅ | ✅ | — | — |
| `SystemAdmin` 系统管理 | ✅ | — | — | — | — |
| `ViewReport` 内部报告 | ✅ | ✅ | ✅ | ✅ | — |
| `ViewSupplierReport` 供应商报告 | ✅ | ✅ | ✅ | — | ✅ |
| `SendReport` 发送报告 | ✅ | ✅ | ✅ | — | — |

角色名兼容中英文（如 `管理员`/`Admin`、`检验员`/`Inspector`、`供应商`/`Supplier`）；管理员恒有全权限。角色由 Cube 后台维护，`IqcAccessPolicy` 只做映射，不自建角色表。

**2026-11-23 收紧**：删单与整改从「录入/审核」里拆出来独立授权 —— 能录入不等于能删单，能审核不等于能登记整改。

### 11.6 GET /api/auth/me（当前用户与业务权限点，2026-11-23）

SPA 启动时取一次，用于**按钮显隐**。不标 `[IqcPermission]`：登录即可读自己的权限 —— 没权限的人也要能区分「我没权限」和「接口坏了」。

**请求**：无参数（认证靠会话 Cookie / Bearer）。

**响应（200）**

```json
{
  "id": 1,
  "name": "admin",
  "displayName": "管理员",
  "roles": ["管理员"],
  "permissions": ["CreateOrder", "EnterResult", "SubmitOrder", "DeleteOrder", "ReviewDisposition", "ManageRectification", "ConfigurePlan", "SendReport", "ViewReport", "ViewSupplierReport", "SystemAdmin"],
  "permissionsResolved": true,
  "isSupplier": false,
  "supplierCode": null
}
```

| 字段 | 说明 |
|---|---|
| `permissions` | 业务权限点名称集合，与 `IqcPermission` 枚举同名 |
| `permissionsResolved` | 是否已交由 Cube 授权解析。`false` 表示后端正在回退角色名映射（首次部署未授权时会出现），前端此时同样按角色名兜底，两边口径一致 |
| `isSupplier` / `supplierCode` | 供应商账号判定与绑定（部门名即 SupplierCode） |

**状态码**：200 正常；未登录由魔方 `[EntityAuthorize]` 统一处理（AJAX/JSON 请求 401、普通浏览器 302 跳登录页）。

**前端约定**（`stores/auth.ts` + `utils/permission.ts`）：

- `hasPermission(name)` 与后端 `CurrentUser.HasPermission` **逐条对齐**：`permissionsResolved=true` 时严格看集合，`false` 时看角色名（映射表 `PERMISSION_ROLES` 与 `IqcAccessPolicy.RoleMap` 一一对应，两边改动必须同步）；
- 读取失败**不抛错**，退回角色名判断 —— 权限接口异常不应该让人用不了系统；
- 隐藏/置灰按钮只是少给一个错误入口，**后端 `[IqcPermission]` 才是权威**：绕过前端直接调接口照样 403（`{"code":403,"message":"当前账号无权执行该操作（缺少权限 X）"}`）；
- 目前接入的四处：`/entry` 的「提交审核」按钮（无权限置灰 + 提示交由主管/QE）、`/workbench` 待审核行的「去审核」（无权限显示「无审核权限」）、`/history` 的「删除」（`DeleteOrder`）与「整改」（`ManageRectification`）。

### 11.7 供应商数据隔离

- 端点：`GET /api/report/supplier`（供应商角色无参调用；内部角色须带 `?supplierCode=xxx` 代查）。
- 供应商账号从 `User.DepartmentName` 取 SupplierCode；未绑定部门返回 403。
- 查询复用生成实体的 `FindAllBySupplierCode`（精确匹配，非 `Search` 的 `Contains`，避免 `SUP01` 看到 `SUP011`）。
- 响应 DTO 仅含 PO 号 / 行号 / 物料 / 报告份数 / 最近结论 / 报告编号+结论+提交时间；**不含 SequenceNo、检验项、逐件记录、FailCount、关键项与内部判定字段**（单测用反射断言字段不存在）。
- 供应商角色对内部报告、建单、录入、审核等端点无权限（403），前端路由守卫同步限制页面访问。

### 11.8 前端接入（2026-11-17 改造后）

| 文件 | 变更 |
|---|---|
| `src/api/auth.ts` | 独立 axios 实例（`withCredentials: true`）；`/Sso/Token` → `/Sso/Verify` → `/Sso/UserInfo` 三步；兼容 `access_token`/`accessToken`、`errcode`/`code`；`rolenames` 逗号串按 `,` 拆分 |
| `src/stores/auth.ts` | Pinia：`token/user/roles/isAdmin/isSupplier`；**用户信息缓存到 `localStorage.iqc_user`**（JWT 只有 2 小时，会话 Cookie 活得更久，缓存避免刷新页面被误踢）；`clearAuth()` 统一清本地态。**2026-11-23 增**：`permissions/permissionsResolved/hasPermission()/loadPermissions()`，`loadInfo()` 顺带取一次 `/api/auth/me` |
| `src/api/authMe.ts` | **2026-11-23 新增**：`GET /api/auth/me` + `AuthMeDto`（走业务 `http` 实例，baseURL `/api`） |
| `src/utils/permission.ts` | **2026-11-23 新增**：权限判定纯函数（`resolvePermission` / `roleHasPermission` / `PERMISSION_ROLES`），与后端 `IqcAccessPolicy.RoleMap` 逐条对齐，11 项单测覆盖 |
| `src/api/http.ts` | `withCredentials: true`；**删除 Bearer 注入拦截器**；401 时动态 `import` store 调 `clearAuth()`（避免与 store 的顶层循环依赖），再跳 `#/login` |
| `src/router/index.ts` | `/login`、`/supplier-report` 与角色守卫（沿用，未改） |
| `src/views/LoginView.vue` | 登录表单（沿用，未改） |
| `src/views/SupplierReportView.vue` | 供应商 PO Line 报告只读页（沿用，未改） |
| `src/App.vue` | 按角色显示菜单 + 当前用户/退出（沿用，未改） |
| `vite.config.ts` | `/api` + **`/Sso`** 代理到后端宿主（原 `/Auth` 已移除）；`VITE_PROXY_TARGET` 可覆盖目标 |
| `env.d.ts` | 补 `VITE_IQC_CLIENT_Id` / `VITE_IQC_CLIENT_SECRET` 声明 |

前端环境变量：

```bash
# 开发期默认值即可跑通；正式环境必须改为后台「应用」里的真实 client_id / Secret
VITE_IQC_CLIENT_Id=iqc-spa
VITE_IQC_CLIENT_SECRET=IQC-SPA-DEV-SECRET
VITE_PROXY_TARGET=http://localhost:5131
```

### 11.9 验证结果（2026-11-17 MVC 版）

- `dotnet build` 0 警告 0 错误；`dotnet test` **257/257**（含角色映射、供应商隔离、MSSQL 配置契约、外部接口认证、主数据同步、对外结果查询与复检、接口日志写入与重放、报告导出、报告发送、草稿续录就地更新、草稿就地提交重挂照片、复检并行拦截、DI 裸 Options 守卫）。
- 前端 `vue-tsc --noEmit` 0 error；`vite build` 成功（1.14 MB，仅体积提示）。
- **端到端链路实测**（vite 5173 代理 → 后端 5134，全部同源）：
  1. `POST /Sso/Token`（`iqc-spa` / `IQC-SPA-DEV-SECRET` / `admin` / `admin`）→ **200** + `access_token`（JWT，`expires_in=7200`）
  2. `GET /Sso/Verify?access_token=..` → **302**（`location: /`）+ `Set-Cookie: .Cube.Session=..`
  3. `GET /Sso/UserInfo?access_token=..` → **200**
  4. `GET /api/item-masters` 带 Cookie → **200**，返回真实数据（`MSMOKE1` / `SMOKE-M-01`，「冒烟物料」）
- 未登录分流验证：带 `Accept: application/json`（axios 默认）→ **401 JSON** `{"code":401,"message":"没有登录或登录超时！"}`；带 `X-Requested-With: XMLHttpRequest` → **401**。故前端 401 拦截逻辑无需改动。

---



## 12. 宿主形态可切换性（WebAPI 版 ↔ MVC 版）

**目标**：IQC 的业务 API 只用一套技术实现，不因魔方换形态而改代码。后续可能切回 WebAPI 版，因此把「形态差异」全部挡在业务层之外。

### 12.1 设计原则

业务层（8 个 `/api/*` 控制器 + 过滤器 + 服务层）**不引用任何 Cube 的认证类型**，只依赖一个接缝：

```
业务控制器 ──► ICurrentUserProvider ──► CubeCurrentUserProvider ──► ManagerProviderHelper
              （本项目抽象，POCO）        （唯一接触魔方类型的地方）
```

| 文件 | 职责 |
|---|---|
| `Security/CurrentUser.cs` | 当前用户快照 POCO：`Id/Name/DisplayName/Roles/DepartmentName` + `IsSupplier`/`SupplierCode`/`HasPermission()`。**不含任何 Cube/XCode 类型** |
| `Security/ICurrentUserProvider.cs` | 接缝接口：`CurrentUser GetCurrentUser(HttpContext)` |
| `Security/CubeCurrentUserProvider.cs` | **唯一**直接接触 `NewLife.Cube` 认证类型的业务侧文件（另有 `Program.cs` 的宿主装配）。`ManagerProviderHelper.TryLogin` 在 WebAPI 版与 MVC 版签名一致，且自动适配 Bearer / 会话 Cookie 两种载体 |
| `Security/CurrentUserAccessor.cs` | 从 `HttpContext.RequestServices` 取实现，取不到用兜底实例。**不用构造函数注入**——单测有数十处 `new XxxController()`，加构造参数会全部编译失败 |

改造后：`IqcPermissionAttribute` 不再 `using NewLife.Cube`；3 处业务控制器里的 `ManagerProviderHelper.TryLogin(...)` 全部换成 `CurrentUserAccessor.Get(HttpContext)`。

### 12.2 已验证：两个包都能零改动编译

把 Web 工程 csproj 的包在两个形态之间来回切换，分别构建：

| 包 | 结果 |
|---|---|
| `NewLife.Cube.Core`（MVC 版） | 0 警告 0 错误 |
| `NewLife.Cube`（WebAPI 版） | 0 警告 0 错误 |

两次构建之间**业务代码一行未改**，单测均 **138/138**。运行期也已验证（MVC 版）：登录换会话 Cookie 后 `/api/item-masters`、`/api/report/supplier`、`/api/integration-log` 均 200，未登录 401。

### 12.3 差异矩阵（哪些随形态变、哪些不变）

| 关注点 | WebAPI 版（`NewLife.Cube`） | MVC 版（`NewLife.Cube.Core`） | 业务层受影响？ |
|---|---|---|---|
| 业务 API 路由/授权/判定 | 特性路由 + `[EntityAuthorize]` + `[IqcPermission]` | **完全相同** | 否 |
| 用户态载体 | `Authorization: Bearer` | `.Cube.Session` 会话 Cookie | 否（由 provider 吸收） |
| 登录入口 | `POST /Auth/Login` → `/Auth/Info` | `POST /Sso/Token` → `/Sso/Verify` → `/Sso/UserInfo` | 否（在前端策略里） |
| HTML 管理后台 | 需另引皮肤包 `NewLife.Cube.Vue` | 自带 Razor 视图 | 否 |
| 裸访问 `/` | 由皮肤包 SPA 接管 | 需 `{controller=CubeHome}` 默认路由 | 否 |
| 未授权响应 | 恒 401 JSON | AJAX→401 JSON；普通浏览器→302 登录页 | 否（前端只判 401） |
| 前端代理 | 需 `/Auth` | 需 `/Sso` | 否（两个代理都留着） |

### 12.4 切换清单

**后端**

1. `NewLife.IQC.Web.csproj` 与 `NewLife.IQC.Tests.csproj` **两个都改**（同名程序集，混用 `CS0433`）：
   ```xml
   <!-- MVC 版 -->  <PackageReference Include="NewLife.Cube.Core" Version="6.16.2026.1030" />
   <!-- WebAPI 版 --> <PackageReference Include="NewLife.Cube" Version="6.17.2026.1202" />
   ```
2. 要 HTML 管理后台时，WebAPI 版追加 `<PackageReference Include="NewLife.Cube.Vue" Version="1.1.2026.1202" />`。**`NewLife.Cube` 与 `NewLife.Cube.Vue` 必须同批次**，否则皮肤与宿主的视图/路由约定可能对不上。
3. `Program.cs` 的 `MapControllerRoute("{controller=CubeHome}/...")` **可以保留不删**：WebAPI 版没有 `CubeHome` 控制器，该路由永不匹配，不影响 `MapControllers()` 的 `/api/*`。
4. 无需改动：`Controllers/Api/*`、`Filters/*`、`Security/*`、`Services/*`、`NewLife.IQC.Entities/*`。

**前端**

5. 改一个环境变量即可：
   ```bash
   VITE_AUTH_MODE=mvc      # 默认，MVC 版（/Sso + 会话 Cookie）
   VITE_AUTH_MODE=webapi   # 切回 WebAPI 版（/Auth + Bearer）
   ```
6. `vite.config.ts` 已同时代理 `/api`、`/Sso`、`/Auth`，不必再改。
7. 前端两套策略**均已实测**（对照表见 §12.6）：mvc 走 `/Sso/Token`（form）+ `/Sso/Verify`；webapi 走 `/Auth/Login`（**只吃 JSON**，发 form 会 415）+ `/Auth/Info`（Bearer）。字段归一化已兼容 `roleNames`/`roleName`/`rolename`/`roles`。

**人工确认**

8. MVC 版配 `OAuthApp`（`Enable=1` + `Scopes` 含 `password`）；WebAPI 版配 `CubeSetting` 的令牌项。
9. 切换后重跑：`dotnet build` → `dotnet test`（应仍 138/138）→ 前端 `npm run typecheck && npm run build` → 登录冒烟。

### 12.5 已知残留（不影响切换，但要知道）

- `Areas/Basics/Controllers/*` 的 7 个 `EntityController<T>` 是 Cube 后台维护页，**本身属于宿主形态**（WebAPI 版下它们返回 JSON、界面靠 Vue 皮肤包）。这部分不追求中立，它属「后台」而非「业务 API」。
- `IntegrationController`（`/api/integrations/*`）走自有 `X-IQC-AppId` + `X-IQC-Token` + IP 白名单，本来与魔方无关，两形态下行为一致。

### 12.6 端点语义实测对照（两个包 6.16.2026.1030）

直接扫两个包的 `lib/net8.0/NewLife.Cube.dll` 并起实例实测，结论如下：

| 端点 | WebAPI 版 `NewLife.Cube` | MVC 版 `NewLife.Cube.Core` |
|---|---|---|
| `POST /Auth/Login` | ✅ 密码登录，**只吃 JSON** `{username,password}` → `data.access_token`；发 form-urlencoded 得 **415** | ❌ 不存在 |
| `POST /Auth/Logout` | ✅ 只支持 POST（GET → 405） | ❌ 不存在 |
| `GET /Auth/Info`（Bearer） | ✅ 返回 `data.name/displayName/roleName/roleNames/departmentId`，**无 departmentName** | ❌ 不存在 |
| `POST /Sso/Token` | ⚠ **存在但语义相反**：用于 **refresh_token** 换令牌，传账号密码报 `refresh_token field is required` | ✅ **密码模式**换令牌（本项目登录入口） |
| `GET /Sso/Verify?access_token=` | ✅ 存在（SSO 基座两版共用） | ✅ 换 `.Cube.Session` 会话 Cookie |
| `GET /Sso/UserInfo` | ✅ 存在 | ✅ 存在 |
| 业务 API 认证载体 | `Authorization: Bearer` → `/api/item-masters` **200** | `.Cube.Session` Cookie → **200** |
| 未授权响应 | **恒 401 JSON**（带不带 `Accept: application/json` 都一样） | AJAX→401 JSON；普通浏览器→302 登录页 |

**结论一：不能「统一用 /Sso 一套」。** 两个包里都有 `SsoController`（看起来能统一），但 `POST /Sso/Token` 的语义恰好相反 —— WebAPI 版是刷新令牌、MVC 版是密码授权。密码登录入口必须按形态区分，这就是前端需要两套策略的原因。

**结论二：WebAPI 版的 `/Auth/Info` 不给 `departmentName`**，只给 `departmentId`。所以前端无法按部门名判定供应商身份；但供应商隔离在后端做（`CubeCurrentUserProvider` 直接用 `User` 实体的 `DepartmentName`），**不受影响**。

**结论三：解耦层在两种形态下都正确。** WebAPI 版下 `GET /api/item-masters` 与 `GET /api/integration-log`（后者要求 `SystemAdmin`，会走 `[IqcPermission]` → `CurrentUserAccessor` → `CubeCurrentUserProvider`）带 Bearer 均返回 **200**，说明业务层确实对宿主形态无感。

### 12.7 2026-12-01 正式切到 WebAPI 版（实测记录）

按用户决策「WebAPI 版是魔方大方向」，正式把包从 `NewLife.Cube.Core` 换成 `NewLife.Cube` + 皮肤包 `NewLife.Cube.Vue`。切换前重做了全库复核（当时 330 项单测），结论与改动如下。

**复核方式**：临时换包编译 → 跑单测 → 起两个版本宿主（同机同库）做端点 A/B → 还原。之后按结论正式切换。

| 检查项 | 结果 |
|---|---|
| Web / Tests 编译（WebAPI 版） | 0 警告 0 错误，业务代码一行未改 |
| 后端单测 | 330/330（切完补令牌桥测试后 335/335，再补契约唯一性守卫后 337/337，抽完写入编排服务后 343/343，抽完审核/复检编排后 353/353，补生成链路守卫后 358/358） |
| 宿主启动 | 正常连 SQL Server，日志 `Enabled SPA skin: Vue3 + Element Plus (Vue)` |

**运行期 A/B（未登录）**

| 请求 | MVC 版 | WebAPI 版 |
|---|---|---|
| `/health`、`/health/ready` | 200 JSON | 200 JSON（`database: ok`） |
| `/api/item-masters` | 302 跳登录页 | 401 JSON |
| `/` | 自有 Razor 首页 | 皮肤 SPA |
| `/Basics/Supplier` 等实体维护页 | 302（命中 Cube 控制器） | 200 皮肤 SPA 外壳，数据走 `/api/Basics/*` |
| `POST /Auth/Login` JSON | 不存在 | 200（错密码 `code:-1`），form → 415 |
| `POST /Sso/Token` password | 密码模式 | 语义反向（要 refresh_token） |

**切换带来的两个真问题与处理**

1. **三个自建后台运维页失去路由**。`/Basics/DataPull`（Menu 65）、`/Basics/InspectPlanBinding`（Menu 66）、`/Basics/DimensionSpecImport`（Menu 69）不是 `EntityController`、也没有特性路由，MVC 版由魔方内部注册的区域约定路由自动兜住；WebAPI 版不再注册区域约定路由，三条路径会掉进皮肤 SPA 的兜底路由变成空白页。
   → 在 `Program.cs` 用三条 `MapControllerRoute` 显式映射（带 `area = "Basics"` 默认值），只映射这三个控制器，实体维护页仍交给皮肤 SPA。实测三条路径由「200 + 457B SPA 外壳」变为「401 JSON」（`[EntityAuthorize]` 生效，说明路由已命中）。
2. **浏览器导航带不了 Bearer 头**。业务凭证在 WebAPI 版是 `Authorization: Bearer`，而点菜单打开后台页是浏览器导航，页面与页面内的 `fetch` 都会 401。
   → 新增 `Security/TokenCookieBridgeMiddleware`：前台 SPA 登录后把令牌同时写一份到同源 Cookie `iqc_at`（`SameSite=Lax`），中间件在管道最前面把它还原成 Bearer 头，于是「后台页导航 + 页面内 fetch」与「SPA 的 XHR」共用一套认证，不需要给后台页开匿名，`[EntityAuthorize]` 与 `[IqcPermission]` 原样保留。跨站来源（`Sec-Fetch-Site: cross-site|same-site`）不注入，避免被第三方借 Cookie 发请求；令牌真伪仍由魔方校验。中间件有 5 项单测。

**新增文件/改动点**

| 文件 | 改动 |
|---|---|
| `NewLife.IQC.Web.csproj` / `NewLife.IQC.Tests.csproj` | 包换成 `NewLife.Cube` 6.16.2026.1030；Web 追加 `NewLife.Cube.Vue` 1.0.2026.1030 |
| `Program.cs` | 三条后台页路由 + `UseMiddleware<TokenCookieBridgeMiddleware>()`（在审计中间件之前） |
| `Security/TokenCookieBridgeMiddleware.cs` | 新增，令牌 Cookie → Bearer |
| `Security/CubeCurrentUserProvider.cs` | 仅补注释：`IManageUser.ID` 不能改成 `Id`，见下方升级红线 |
| 前端 `api/auth.ts` | `VITE_AUTH_MODE` 默认值由 `mvc` 改为 `webapi` |
| 前端 `stores/auth.ts` | `setToken` 同步写/清 `iqc_at` Cookie；store 初始化时补写一次 |
| 测试 | 新增 `TokenCookieBridgeTests`（5 项） |

**包升级记录（2026-12-01 最终定为「最新批次，含 Cube beta」）**

先按「只升稳定版」试过一轮，发现被四条边锁死；与用户确认后改为**连 beta 一起升到最新**，通过。两轮实测矩阵如下（每格都是真跑出来的，不是推断）：

| 组合 | Core | XCode | Cube | Agent | 结果 |
|---|---|---|---|---|---|
| A 升级前 | 12.0.2026.1024 | 12.3.2026.1024 | 6.16.2026.1030（稳定） | 10.18.2026.1024 | ✅ 基线全绿 |
| B 只升 XCode | 12.1.2026.1201 | 12.4.2026.1201 | 6.16.2026.1030 | 10.18.2026.1024 | ❌ 启动崩 `MissingMethodException: XCode.EntityInterceptors Meta.get_Interceptors()` |
| C 只升 Core | 12.1.2026.1201 | 12.3.2026.1024 | 6.16.2026.1030 | 10.18.2026.1024 | ❌ `TypeLoadException: Method 'get_Id' in type 'XCode.Membership.User' ... does not have an implementation` |
| D 只升 Agent | 12.1.2026.1201 | 12.3.2026.1024 | 6.16.2026.1030 | 10.19.2026.1201 | ❌ 单测 45 项失败（`Tests` 引用 `SyncAgent`，Core 12.1 被拖进同一测试进程） |
| **E 全升（采用）** | **12.1.2026.1201** | **12.4.2026.1201** | **6.16.2026.1128-beta0715** | **10.19.2026.1201** | ✅ 宿主 `/health` 200、**358/358**、0 警告 |

**最终版本集（E）**：

| 包 | 版本 | 说明 |
|---|---|---|
| `NewLife.Core` | 12.1.2026.1201 | 由 XCode 12.4 拉起 |
| `NewLife.XCode` | 12.4.2026.1201 | Entities / Services |
| `NewLife.Cube` | 6.16.2026.1128-beta0715 | **beta**：稳定版 6.16.2026.1030 不兼容 XCode 12.4 |
| `NewLife.Cube.Vue` | 1.0.2026.1128-beta0715 | **beta**：与 Cube 同批次 |
| `NewLife.Agent` | 10.19.2026.1201 | SyncAgent |
| `NewLife.Office` | 1.6.2026.1201 | **显式钉版**：Cube beta 的 nuspec 只钉到 `1.5.2026.1120-beta`，稳定新版已发布 |
| `NewLife.Remoting` | 4.1.2026.1201 | **显式钉版**：同上，Cube 钉的是 `4.0.2026.1122-beta` |
| `NewLife.Stardust` / `.Extensions` | 3.11.2026.1201 | **显式钉版**：同上，Cube 钉的是 `3.10.2026.1126-beta` |
| `NewLife.AI` | 1.7.2026.1026-beta0221 | 全生态最新**只有 beta**（无稳定版），保持 |
| `NewLife.IP` | 2.6.2026.1024 | 已是最新稳定 |
| `System.Data.SqlClient` | 4.9.1 | **显式钉版**，见下方「驱动离线化」 |
| `xcodetool` | 11.25.2026.1201 | 工具清单同步升级（见《08》§5.4） |

**第二轮：把「传递依赖」也拉到最新稳定（2026-12-01 追加）**

第一轮只升了直接依赖，留下一个半吊子状态：**主包是最新 beta，底座却是更旧的 beta**。Cube `6.16.2026.1128-beta0715` 的 nuspec 仍钉着 `Remoting 4.0.2026.1122-beta` / `Office 1.5.2026.1120-beta` / `Stardust 3.10.2026.1126-beta`，而这三个包当时**已有更新的稳定版**（4.1 / 1.6 / 3.11，日期都是 2026-12-01）。做法是在 `NewLife.IQC.Web.csproj` 里显式引用这三个包的最新稳定版覆盖传递版本——只是抬版本，不引入新能力；真有二进制不兼容会在编译或启动立刻炸。实测：编译 0 警告 0 错误、358/358、宿主 `/health` 200，无任何适配代码需要写。

**第三轮：官方稳定版发布，beta 组合退役（2026-12-02 追加）**

官方发布兼容 XCode 12.4 的稳定版，beta 绑定组合正式退役。**升级面极小**：Core / XCode / Agent / Office / Remoting / Stardust / IP 在 `1201`/`1024` 批次已是最新，只有三个包要动——

| 包 | 升级前（beta） | 升级后（稳定） |
|---|---|---|
| `NewLife.Cube` | 6.16.2026.1128-beta0715 | **6.17.2026.1202** |
| `NewLife.Cube.Vue` | 1.0.2026.1128-beta0715 | **1.1.2026.1202** |
| `NewLife.AI` | 1.7.2026.1026-beta0221（传递） | **1.8.2026.1202**（随 Cube 传递升级，无需手动引用） |

关键事实：Cube `6.17.2026.1202` 的 nuspec 已把 Office / Remoting / Stardust 钉到 `1201` 稳定版（不再钉旧 beta），**第二轮加的显式覆盖依然保留**（无害且承载「驱动离线化」等同批策略）。顺带收益：皮肤 axios 白名单缺 `/Notify/` 导致的站内信 404（Doc/16 Issue 2）在新版 `1.1.2026.1202` 中已随官方修复。

实测（2026-12-02）：`dotnet build` 0 警告 0 错误；后端 **366/366**；前端 vitest **59/59**；宿主 `/health` 200、皮肤首页 200、`/Basics/DataPull` 未登录 401 JSON（认证链路不变）；启动日志仅存量已知噪声（`SqlGuidCaster` 反射噪声、列描述 DDL 提示）。适配代码：**零行**。

排查方法（`--outdated` 只看直接依赖会漏，必须看解析结果）：

```bash
cd "<仓库根>/src/NewLife.IQC"
dotnet list NewLife.IQC.Web/NewLife.IQC.Web.csproj package --include-transitive | grep -i newlife
```

**驱动离线化：`System.Data.SqlClient` 必须显式引用（2026-12-01，生产阻塞级）**

真起宿主时日志暴露了一个此前没注意的事实：

```
System.Data.SqlClient.dll不存在或平台版本不正确，准备联网获取 http://x.newlifex.com/adonet;http://x.newlifex.com/
下载完成，共443,064字节 → 解压缩到 ...\NewLife.IQC.Web\bin\Plugins
Driver file [System.Data.SqlClient.dll] SHA-256 is [...]; pin it in DriverLoader.KnownHashes to enforce integrity.
```

也就是说 **XCode 的 DriverLoader 在找不到 SQL Server 驱动时会自己做 HTTP 下载**，解压进 `Plugins/`。本项目是**内网部署**，这条出向链路不存在：干净机器首启就会拿不到驱动、连不上库。而且 `Plugins/` 在 `bin/` 下（`.gitignore` 已忽略），既不入库也不随 `dotnet publish` 走 —— 等于把生产可用性押在一次运行时下载上。

处置：`NewLife.IQC.Web.csproj` 显式引用 `System.Data.SqlClient 4.9.1`，驱动随包走 `runtimes/` 落到发布产物。实测两处都验过：

- `dotnet run`（Development）：日志改为 `[System.Data.SqlClient.Sql]驱动 ...\bin\Debug\net8.0\runtimes\win\lib\net8.0\System.Data.SqlClient.dll`，**不再出现「准备联网获取」**，也不再创建 `Plugins/`；
- `dotnet publish -c Release -o ...` 后直接跑发布产物：`/health` 200、`/health/ready` 200、发布目录里**自带** `System.Data.SqlClient.dll`、运行后仍无 `Plugins/`。

> **已知非致命噪声**：XCode 的插件扫描（`AssemblyX.FindPlugins` → `Module.GetTypes()`）会对 `System.Data.SqlClient` 抛
> `TypeLoadException: Could not load type 'SqlGuidCaster' ... incorrectly aligned or overlapped by a non-object field`。
> 该异常被 XCode 捕获并只记日志，数据库访问不受影响（探针与 358 项测试均正常）。`SqlGuidCaster` 的布局问题在任何版本的
> `System.Data.SqlClient` 里都存在（4.9.1 的 assembly version 也是 4.6.1.6），换版本消不掉，只能等 XCode 把插件扫描改宽。

**为升级必须做的三处迁移**（都是新包主动提示的，不是猜的）：

1. **`Meta.Interceptors` → `Meta.Filters`**：Cube beta / XCode 12.4 把拦截器机制换成过滤器，`TimeInterceptor` → `TimeFilter`。新生成器**自动完成**：`Meta.Interceptors.Add<TimeInterceptor>()` → `Meta.Filters.Add<TimeFilter>()`，跑一次 `xcode Model.xml` 即迁移，49 个生成文件、约 680 行。
2. **`ID` → `Id`**：`IManageUser.ID`、`Menu.ID`、`Menu.ParentID` 全部标记 `[Obsolete("请使用 Id")]`。已改 `Security/CubeCurrentUserProvider.cs`（`user.ID` → `user.Id`）与 `Security/IqcPermissionCatalog.cs`（`Menu.ParentID`/`Menu.ID` → `Menu.ParentId`/`Menu.Id`）。**这条是此前「不要改 Id」结论的正式反转**——XCode 12.4 的 `User` 已同时实现 `ID` 与 `Id`，旧限制消失。
3. **`XC0001` 分析器 → 条件组装收进实体工程（v2.50 定稿，两轮迭代）**：XCode 12.4 新增诊断「`Entity._.Field` 属于数据层字段句柄，只能在实体程序集内使用；应用层请调用实体查询方法，字段名或排序用字符串」。诊断来自包内 `analyzers/dotnet/cs/XCode.Analyzers.dll` 的 `FieldHandleAccessAnalyzer`，**与 Cube 无关**。实测告警 148 **条**，但那是 MSBuild 每条打两遍，**真实代码位置 74 处**（Services 31、Tests 42、Web 1，17 个文件 / 24 个「实体.字段」组合 / 11 个实体）。

   **第一轮（v2.49，已废弃）**：给 11 个实体加 `Col` 别名层，74 处改写成 `实体.Col.字段`。事后复核发现这是**改名绕过**——分析器的判定条件是 `containingType.Name == "_"`，改叫 `Col` 自然放行，而"应用层不该拼条件"这件事一点没变。

   **第二轮（v2.50，现行）**：按规则原意把条件组装搬进实体程序集。
   - 新增手写文件 `Entities/Queries/EntityQueries.cs`：9 个实体各一个嵌套 `public static class Finder`，共 14 个方法（`FindAllInRange` / `CountRejectedSince` / `SearchPaged` / `FindHistory` / `FindAllByOrderIds` / `FindByKey` / `FindByCode` / `FindAllSucceeded` / `FindAllPublishedSiblings` 等），内部用 `_` 拼 `WhereExpression`——此时 `_` 与调用方同程序集，分析器本就不报。
   - Services 30 处 + Web 1 处全部改为调 `Finder`，`.Col.` 在 Services/Web 归零。
   - **`Finder` 一律直接查库、不读实体缓存**：生成器产出的 `FindAllByXxx` 在 `Meta.Session.Count < MaxCacheCount` 时会改读 `Meta.Cache`，而 `SysParam`（同步水位）由 SyncAgent 另进程写入，读缓存会拿到旧值。
   - **类名不叫 `Query`**：会遮蔽基类 `public static IQueryable<TEntity> Query`（CS0108）。基类这条 LINQ 通道本身也不适合承载业务口径——反编译 `XCode.Linq.LinqExpressionVisitor` 确认它只支持 `= <> > >= < <=`、`AndAlso/OrElse/Not` 与字段上的 `Contains/StartsWith/EndsWith`，且 `TranslateBinary` 取不到字段时返回 null、`TranslateLogical` 遇单边 null 直接返回另一侧，**翻不出来时静默丢条件**（"排除作废""区间右开"会变成多算且不报错）。
   - `Col` 降级为**测试专用**断言句柄（测试要"随便挑个字段查一下"验证落库，无实体方法可表达），并按"只登记实际用到"从 24 项裁到 13 项 / 7 个实体。
   - 守卫三处（`EntityFieldsTests`）：别名与 `Meta` 字段同名校验；应用层禁止 `实体._.字段`；Services/Web 禁止 `实体.Col.字段`。实体名来源改为"实现 `XCode.IEntity` 的全部类型"——原实现取自 `ColTypes()`，裁剪别名后会让未登记实体漏扫。另新增 `EntityFinderTests` 5 项锁边界语义（区间含 `end` 当天不含次日零点、排除作废、拒收计数、批量 `IN` 空集合短路、分页总数不变且越界页为空）。
   - 反向验证：`end.AddDays(1)` 改回 `end` → 2 项区间测试红；`WorkbenchService` 写回 `InspectionOrder.Col.Status` → 守卫精确报 `WorkbenchService.cs:89`。
   - 维护口径：新增组合查询去 `Finder` 加方法并补 `EntityFinderTests` 断言；测试需要新字段句柄去 `Col` 加一行并把 `ExpectedFieldCount` 加 1。

**升级验证协议（重要，别再只看 build）**：

1. `dotnet build` 过 ≠ 能跑。组合 B **编译 0 错误 0 警告**，一启动就崩。必须真起宿主：
   `dotnet run --project src/NewLife.IQC/NewLife.IQC.Web --urls http://127.0.0.1:5099`，再 `curl /health`（应 200），并检查日志里 24 张业务表与 `AppModule` 是否完成初始化。
2. 改包后必须核对测试进程实际拿到的 Core 版本：
   `dotnet list src/NewLife.IQC/NewLife.IQC.Tests/NewLife.IQC.Tests.csproj package --include-transitive | grep NewLife.Core`
   —— 它受 `SyncAgent` 牵引，很容易被悄悄换版，只看 csproj 会漏。
3. 降级 / 换包后若出现 `Access to the path ... is denied` 且伴随 `Connection string keyword 'initial catalog' is not supported`，是测试输出目录被污染（SQLite 建库失败后回落到 SQL Server 连接串），清 `NewLife.IQC.Tests/bin|obj` 重建即可。
4. 包升降后建议全量 `dotnet test` 连跑 2–3 次：偶发一次单项失败（如「联系人：最后一个可用联系人被删」）复跑即恢复，属环境态而非逻辑回归，但**要复跑确认**再下结论。

**遗留的版本风险**：Cube / Cube.Vue 现为 beta。Cube 出跟随 XCode 12.4 的**稳定版**时，按同版本号替换即可（`Cube` 与 `Cube.Vue` 必须同批次），无需其它改动。



**遗留验证项**：登录后目视三个后台页（需真实账号）；皮肤 SPA 的菜单跳转是否会把实体维护页菜单正确落到 `/api/Basics/*`。

*文档 06 v2.4 结束（2026-11-17 切魔方 MVC 版 + OAuth2 会话认证 + 业务层与宿主解耦）。API 层已落地，**138** 项单测 + 端到端冒烟全绿；判定仍以 `InspectionJudger` 为单一事实源，Controller 保持薄层。P0-1/P0-2 已修复，P1-1（GET /api/item-masters）、P1-2（缺陷照片上传/取图）、P1-3（处置/审核端点 FR-06/FR-07）、P2-1（检验单查询）、P2-2（存草稿）、P2-3（检验报告）、P3-①（草稿续录详情/删除）、P3-②（报告推送 send，FR-08）、P3-③（Cube 基础数据 7 个 EntityController）、认证与权限/供应商报告隔离、**A1～A5（外部接口认证 / 主数据同步 / 对外结果查询 / 收货单取消 / 复检单）**、**B1（接口日志写入 + 查询 + 手工重放）**、**B2（报告 Excel/PDF 导出 + 批量 ZIP + 双语模板）**、**B3（报告发送 SendLog + 二次确认 + 渠道可插拔）**均已新增并前端接入，详见《07》及已归档的契约评审文档。*

---

## 13. 审计字段契约（v2.7，2026-11-18）

所有业务表统一 9 个审计字段（`Id` + 创建侧 4 + 更新侧 4），规范见《14-业务表审计字段规范》。对 API 契约的影响：

### 入参：不再接受客户端指定

| 端点 | 移除字段 | 原因 |
| --- | --- | --- |
| `POST /api/inspection-order`、`POST /api/inspection-order/draft` | `creator` | 创建人取登录会话，客户端可伪造 |
| `POST /api/receipt` | `creator` | 同上 |
| `POST /api/defect-photo` | `Uploader`（表单字段） | 同上 |

服务端在实体 `OnInsert` 钩子里写 `CreateUserId` / `CreateUserName` / `CreateTime` / `CreateIP`，外部接口走 `api:{appId}` 身份。
**传了也不会报错**（模型绑定忽略未知字段），但值会被服务端覆盖或忽略。

### 出参：字段名对齐实体

| 端点 | 变更 |
| --- | --- |
| `GET /api/inspection-order` | `creator` → `createUserName`；**新增** `updateUserName`、`updateTime` |
| `GET /api/inspection-order/{id}`（回填） | 不再返回 `creator`（该 DTO 是提交契约） |
| `GET /api/defect-photo` | `uploader`/`uploadTime` → `createUserName`/`createTime` |
| `GET /api/report/{orderId}` | 抬头 `creator` → `createUserName`（PDF/Excel 的 "Inspector" 标签同步取值） |

> JSON 键名遵循 .NET 8 的 CamelCase 智能规则：`CreateUserName` → `createUserName`（直译），
> 但 `CreateIP` → **`createIP`**（`IP` 仅两字母，不触发智能规则）。

### 数据迁移

旧列（`Creator`/`Uploader`/`UploadTime`/`Generator`/`GenerateTime`/`Handler`/`HandleTime`）数据已于 2026-11-18
搬迁到新列并**物理 DROP**（脚本与坑位说明见《09》§7）。历史单据的「创建人」现已正常显示。

### 数据库级约束（v2.8，2026-11-18 补）

审计值不只由代码保证，19 张表的 8 个审计列在数据库层面**均为 `NOT NULL` 且带 `DEFAULT`**：

| 列 | `DEFAULT` | 约束名 |
| --- | --- | --- |
| `CreateUserId` / `UpdateUserId` | `0` | `DF_{表名}_CreateUserId` / `_UpdateUserId` |
| `CreateUserName` / `UpdateUserName` | `N'system'` | `DF_{表名}_CreateUserName` / `_UpdateUserName` |
| `CreateTime` / `UpdateTime` | `GETDATE()` | `DF_{表名}_CreateTime` / `_UpdateTime` |
| `CreateIP` / `UpdateIP` | `N''`（空串） | `DF_{表名}_CreateIP` / `_UpdateIP` |

对调用方可见的影响：**取不到 IP 时落空串而不是 `null`**（出参同理，前端不必判 `null`）；
若显式向这些列写 `NULL`，SQL Server 会直接报错而不是静默留空。

> 开发阶段不保留存量升级脚本：上述约束已写进 `Model.xml`（`Nullable="False"` + `DefaultValue`），删库重建时由 XCode 自动建出；
> 时间列 `CreateTime`/`UpdateTime` 例外（XCode 无法表达 `DEFAULT GETDATE()`，由实体层 `AuditStamp` 写入），详见《09》§7。
