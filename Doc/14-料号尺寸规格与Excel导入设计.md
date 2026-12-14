# 14 - 料号尺寸规格与 Excel 导入设计

> 版本：v1.1 ｜ 日期：2026-11-30 ｜ 状态：**已实施**（长表 / 缺规格报错中断 / 测量项按类别不同 / 加 ChangeLog 不设生效日期；含「从料号复制」与「导出单料号规格」两条维护路径，见 §5）
> 关联文档：《01》FR-03 检验方案、《03》数据模型（§3.2 方案与尺寸规格）、《04》§4.4 后台运维页、《07》开发进度、《12》迁移清单 27 号、《13》分类模板与族复用

## 1. 背景与决策

分类模板落地后（《13》），外观/尺寸/功能模板按产品分类复用，料号可逐槽位例外覆盖（《13》v2.0）。但**测量项的标准值因料号而异**（长宽高内径等），3000 款原材料逐条在界面上设置不现实。用户确认四点：

| # | 决策点 | 结论 |
|---|---|---|
| 1 | 数据形态 | **长表**：一料号一测量项一行，不搞 3000 列宽表 |
| 2 | 缺规格处理 | **报错中断建单**，绝不静默用 0（0 在判定层表示「不设限」，会误判合格 → 质量事故） |
| 3 | 测量项集合 | **不是固定 11 项**，由测量模板槽位决定，按类别不同 |
| 4 | 变更留痕 | **加 ChangeLog**，不设生效日期（避免维护时间表复杂度） |

## 2. 数据模型：ItemDimensionSpec（长表）

新增业务表 `IQC_ItemDimensionSpec`（主键铁律：自增 `Id`；审计钩子 + 默认构造 + TestDb 注册，表数 23 → 24）。

| 字段 | 类型 | 说明 |
|---|---|---|
| Id | int PK 自增 | 编号 |
| ItemCode | nvarchar(50) | 料号，唯一键第一列 |
| InspectItemCode | nvarchar(50) | 检验项目编码，唯一键第二列（**必须 Dimension 类别**） |
| StdValue | decimal(18,4) | 标准值 |
| UpperDeviation / LowerDeviation | decimal(18,4) | 上/下偏差（对称公差时 ±dev，非对称时 = 上下限 − 标准值） |
| UpperLimit / LowerLimit | decimal(18,4) | 上下限（**判定层直接读这两列**；0 = 该侧不设限） |
| Unit | nvarchar(10) | 单位 |
| DecimalPlaces | int | 判定前四舍五入位数 |
| IncludeUpper / IncludeLower | bit | 含/不含边界 |
| Equipment | nvarchar(50) | 检具，空 = 取测量模板原值 |
| ReferenceValue | nvarchar(100) | 接受标准，空 = 取模板原值 |
| Enable / Enabled | bit / tinyint | 启停（停用规格按「缺规格」处理） |
| SortCode / Deleted + 8 审计列 | — | Doc/09 统一审计字段 |

**唯一索引** `IU_IQC_ItemDimensionSpec_ItemCode_InspectItemCode` 保证一料号一测量项一行；**普通索引** `IX_IQC_ItemDimensionSpec_ItemCode` 支撑 `FindAllByItemCode` 批量取数。

迁移脚本：`Doc/sql/27-item-dimension-spec.sql`（幂等，开发库已执行 + 复跑验证，26 列 + 2 索引就位）。

## 3. 建单合并逻辑（PlanResolveService）

`FindEffectiveItems(itemCode)` 按《13》的「外观 → 测量 → 功能」汇总三份模板明细：

1. 一次性 `ItemDimensionSpec.FindAllByItemCode(itemCode)` 建字典，避免 3000 料号 × N 项逐条查询；
2. 仅对 `Category == Dimension` 的明细，用规格行的 `StdValue / UpperDeviation / LowerDeviation / UpperLimit / LowerLimit / Unit / DecimalPlaces / IncludeUpper / IncludeLower` 覆盖模板原值；`Equipment` / `ReferenceValue` 仅在规格行非空时覆盖（空表示沿用模板）；
3. 规格行缺失或 `Enable == false` → 收集到 `missing`，全部明细扫完后抛 `IqcBusinessException`，列出缺项编码与名称；
4. 不静默跳过、不填 0——缺一项也中断整单。

测试：`DimensionSpecTests` 4 项（覆盖 / 缺项中断 / 不同类别不同槽位 / 停用按缺项处理）。

## 4. Excel 长表导入

### 4.1 分层

| 层 | 文件 | 职责 |
|---|---|---|
| Services | `DimensionSpecImportService.cs` | 纯解析/校验/落库 + ChangeLog，不依赖 ClosedXML，可脱离 Excel 单测 |
| Web/Reporting | `DimensionSpecExcel.cs` | 模板生成 + 单元格读写（ClosedXML 0.105，`XLCellValue` 按 `XLDataType` 分支取值） |
| Web/API | `DimensionSpecController.cs` | 模板下载、上传导入、源料号/规格查询、复制、单料号导出（端点见 §5.4） |
| Cube 后台 | `/Basics/DimensionSpecImport`（Menu 85） | IQC 自建皮肤 SPA（2026-12-06 起，见《21》）：从料号复制 / 导出单料号 / 模板下载 / 上传导入 / 结果反馈 |

### 4.2 Excel 列（顺序即模板列序）

料号 · 检验项目编码 · 标准值 · `公差(±绝对值/±%)` · 上限 · 下限 · 单位 · 小数位数 · 含上限 · 含下限 · 检具 · 接受标准 · 启用

- **公差与上下限二选一**：公差写 `±0.02` 或 `±5%`（与前端 `utils/dimension.ts` 的 `toleranceToDeviations` 同口径——百分比按标准值换算、`round4` 到 4 位），对称偏差 `upperDev = dev / lowerDev = -dev`；非对称公差直接写上下限。
- 两者都留空 → 该侧 0（不设限），判定层跳过该侧——填写说明里明确提示用户确认这是预期。
- 小数位数默认 2（0~6）；含上限/含下限/启用空 = 是；检具/接受标准空 = 沿用模板。

### 4.3 校验与落库（全有或全无）

逐行校验，任一失败则**整批不落库**、返回全部错误行（行号 + 料号 + 项目编码 + 原因）：

- 料号非空且存在、项目编码存在且为 Dimension 类别；
- 文件内同料号同项目不得重复；
- 标准值非负数字，公差格式合法（`±` 前缀），上限 ≥ 下限，小数位数 0~6；
- 单次 ≤ 10000 行、文件 ≤ 10MB、仅 `.xlsx`。

通过后单事务 upsert：按 `(ItemCode, InspectItemCode)` 查已有行，有则更新、无则插入；重复导入同一表不会产生重复行。写后清 `ItemDimensionSpec` 实体缓存（不清会表现为「导入成功但建单仍报缺规格」）。

### 4.4 ChangeLog

`ChangeLogService` 新增对象类型 `ItemDimensionSpec`，留痕字段覆盖 14 列（料号/项目码/标准值/偏差/上下限/单位/小数位/含边界/检具/接受标准/启用）。新建行写 `*` 事件「Excel 导入新增（第 N 行）」，更新行写字段级 diff。不设生效日期。

## 5. 从料号复制与单料号导出（v1.1）

用户决策（2026-11-30）：**按 A+D 实施**——A 在 Cube 页面加「从料号复制」批量派生，D 加「导出单料号规格」供改料号后再导入。四点细化：

| # | 决策 | 落地 |
|---|---|---|
| 1 | 复制粒度可勾选，默认全部 | 源规格行逐项 checkbox，默认全选；空选择=全部；选中项在源中不存在则报错 |
| 2 | 目标已有规格给三种选择 | `Overwrite` 覆盖 / `Skip` 跳过（保留目标原值）/ `Error` 报错（整批取消） |
| 3 | 连带复制测量模板 | 写源料号**实际生效**的测量模板 Id（`InspectPlan.ResolvePlanId`：料号例外 > 产品分类默认）到目标 `DefaultDimensionPlanId` 例外槽位 |
| 4 | 目标料号批量粘贴 | 文本框支持逗号/中文逗号/分号/中文分号/空格/换行/Tab 分隔，去重，单次 ≤500 |

### 5.1 为什么复制"实际生效"模板而不是原始槽位

源料号若走产品分类默认，其 `DefaultDimensionPlanId = 0`；若把 0 复制到目标，目标会落到**自己的**分类默认，得到不同模板。故取解析后的实际 Id 写入目标例外槽位，确保目标与源用同一份测量模板；源本身无模板（0）时不写，目标保持原样。

### 5.2 服务层 `DimensionSpecCopyService`

- 一次性校验（源存在、目标存在且非源、勾选项目合法、Error 策略冲突预检），失败整批不落库；
- 单事务内逐目标 upsert，字段映射复用 `DimensionSpecImportService.CopyValues`，与 Excel 导入口径一致；
- ChangeLog：新建写 `*` 事件、覆盖写字段级 diff、模板槽位变更按 `ItemMaster` 留痕；
- 写后清 `ItemDimensionSpec` 与 `ItemMaster` 缓存（否则建单仍按旧模板/旧规格）；
- 停用的源规格行不参与复制。

### 5.3 单料号导出（方案 D）

`DimensionSpecExcel.BuildForItem(itemCode, specs)` 导出与模板同列序的长表，公差列**留空**、上下限填实际值（避免与公差互斥校验冲突）。用户改「料号」列或标准值后走 §4 导入即可派生新料号——比逐条填表快。

### 5.4 端点

| 端点 | 方法 | 用途 |
|---|---|---|
| `/api/Basics/DimensionSpecImport/sources` | GET | 已有规格的源料号列表（含规格数、测量模板标题） |
| `/api/Basics/DimensionSpecImport/rows?itemCode=` | GET | 源料号规格行，供页面勾选 |
| `/api/Basics/DimensionSpecImport/copy` | POST | `{ sourceItemCode, targetItemCodes, inspectItemCodes[], strategy, copyDimensionPlan }` |
| `/api/Basics/DimensionSpecImport/export?itemCode=` | GET | 单料号规格 xlsx |

## 6. 测试与验证

- 后端新增 **12 项**（v1.0）：`DimensionSpecImportTests` 8 项 + `DimensionSpecExcelTests` 4 项。
- 后端新增 **8 项**（v1.1）：`DimensionSpecCopyTests` 7 项（多目标/勾选/跳过 vs 覆盖/报错回滚/模板连带/继承模板取实际 Id/停用行与目标解析）+ `DimensionSpecExcelTests` 1 项（导出→改料号→导入往返）。
- 全量后端 **330/330** 通过；前端 59/59 保持（本次纯后台页面，无 SPA 改动）。
- 前端无代码改动（当时后台导入页还是自包含 HTML；2026-12-06 已迁入自建皮肤 SPA，见《21》），业务前端测试数不变。

## 6.1 上线操作

1. 开发/生产库按序执行迁移脚本 18 → … → 27（全部 `sqlcmd -f 65001`）；
2. 重启宿主以加载新实体与控制器；
3. Cube 角色管理给 QE / 主管角色勾 `IQC_ConfigurePlan`（导入端点要求该权限点）；
4. 后台「尺寸规格导入」下载模板，按料号填测量项标准值后上传；
5. 录入页建单验证：有规格的料号正常带出标准值，缺规格的料号报错中断并列出缺项。

## 7. 料号页自助维护（v1.2，2026-12-14）

**动机**：原来检验员只能在「缺规格」时补录；已有规格要改（图纸改版、录入抄错）只能找 QE 走后台 Excel 导入。本节把「随时给指定料号维护尺寸规格」交给检验员本人。

### 7.1 读：维护清单端点

`GET /api/Basics/DimensionSpecImport/Maintenance?itemCode=`（`EnterResult`）

返回 `{ itemCode, itemName, categoryId, dimensionPlanTitle, noTemplate, rows[] }`：

| 字段 | 说明 |
|---|---|
| `rows[].inspectItemCode / itemName / equipment` | 模板适用项（含**未配**的）；模板外已配行也返回，`inTemplate=false` |
| `rows[].configured / enable` | 是否已配、是否启用 |
| `rows[].stdValue / upperDeviation / lowerDeviation / upperLimit / lowerLimit / unit / decimalPlaces / referenceValue` | 已配值；未配为 null（`unit`/`decimalPlaces` 由补录时按 2 位兜底） |
| `noTemplate` | 该料号尺寸槽位与分类默认都为空（此时 rows 只剩模板外历史行） |

口径与 `missing-specs` **同源**：`PlanResolveService.FindDimensionTemplateItems` 出全量，`FindMissingSpecs` 改为「全量 − 已配且启用」，后者对外行为逐字不变（既有测试守住）。收集实现在两者共用的 `CollectDimensionItems`，避免维护清单与建单提示各说各话。

`FindDimensionTemplateItems` 只解析尺寸槽位、**不要求外观模板就绪**（维护规格与建单解耦）：走 `FindEffectivePlans` 会因外观未配直接报错，等于把基础资料维护卡在建单前置条件上。

### 7.2 写：复用就地补录端点

`POST /api/Basics/DimensionSpecImport/Quick`（`EnterResult`）已具备 upsert + 全有或全无 + `ChangeLog` + 清实体缓存，不新增写端点。

新增可选字段 `reason`（Web DTO 与服务请求同名，服务侧截断 50 字）：
- 缺省 = `检验录入页就地补录`（旧调用不受影响）；
- 维护抽屉传 `料号页尺寸规格维护`，否则审计里会把人工维护记成"现场补录"；
- 新建行写 `*` 事件 `{reason}新增`；覆盖已有值且**显式**给了 `reason` 时，字段级 diff 之外再补一条 `*` 事件 `(已配规格) → {reason}`——`ChangeLog` 没有原因列，字段级旧值/新值看不出这次改动来自哪个入口。

前端**只提交改动过的行**（Quick 为整批校验，提交未填全的行会导致整批 400）。

### 7.3 边界与影响

- **零数据模型变更**，沿用唯一键 `(ItemCode, InspectItemCode)`；不新增迁移脚本。
- **已建单不受影响**：判定用 `InspectOrderItem` 快照，新规格只对之后新建的检验单生效。
- **不做停用/删除**：`missing-specs` 把 `Enable=false` 视为缺，停用会与缺项提示互相打架；要做得先统一口径（P2）。
- **模板外行可改值**（防历史数据卡死），但不在模板内就不会被建单使用，抽屉里标注「模板外·不参与检验」。
- 权限 `EnterResult`，与 `Quick` 同档；所有写入落 `ChangeLog`（操作人取当前登录用户）。

### 7.4 端点与页面

| 端点 | 方法 | 权限 | 用途 |
|---|---|---|---|
| `/api/Basics/DimensionSpecImport/Maintenance?itemCode=` | GET | `EnterResult` | 维护清单（模板全量 + 已配值） |

页面：`/item-master`（料号分类与模板）行操作「尺寸规格」→ 抽屉 `components/DimensionSpecDrawer.vue`：

- 列：测量项（名称 + 编码 + 「待录入 / 模板外·不参与检验 / 已停用（保存后恢复）」角标）/ 标准值 / 上偏差 + / 下偏差 − / **换算区间**（前端按标准值 + 偏差预览，服务端重算）/ 单位 / 检具；
- 不给手工录上下限：上限 = 标准值 + 上偏差，两套口径必然打架；
- 未配尺寸模板时禁止新增行（没有模板就没有「该配哪些项」的依据），模板外历史行仍可改值；
- `canEdit` 跟料号页同源（`canBindPlans` = `EnterResult`），只读时全部输入禁用并说明原因；
- 提交只带改动行，`categoryId` 固定传 `0`（顺手改归属容易把料号挪错分类）。

测试：后端 `DimensionSpecMaintenanceTests` 6 项（清单口径 / 模板外行 / 无模板不要求外观 / 与缺规格同源 / reason 留痕 / 缺省文案），前端 `dimensionSpec.spec.ts` 12 项（改动行识别 / 缺项拦截 / 只提交改动行 / 区间换算）+ `dimensionSpecApi.spec.ts` 5 项（响应解包 / 业务失败抛异常 / 补录被拒带逐行明细）。

**顺带修掉的既有缺陷**：`api/dimensionSpec.ts` 原先把 `{ code, message, data }` 包装体直接当业务值返回——「补产品分类」下拉因此渲染成空（`getCategories` 拿到对象而非数组），补录整批被拒时 `res.message` 为空还会走成功分支（`quickAddSpecs` 是 `HTTP 200 + code=400`，不进 axios 错误拦截）。现统一 `unwrap` + `SpecQuickError`（带 `errors` 明细），录入页 catch 改读该异常。

*文档 14 v1.2 结束。*
