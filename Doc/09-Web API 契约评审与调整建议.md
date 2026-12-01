# 09 · Web API 契约评审与调整建议（前端接入视角）

| 文档版本 | v1.0（2026-11-23 补不合格描述 `PieceValueDto.description` 契约；v0.9：P0-1/P0-2 已修复；P1-1 物料 / P1-2 缺陷照片 / P1-3 处置审核端点 / P2 查询·草稿·报告 / P3 草稿续录详情·删除·报告推送·Cube 基础数据 / A1～A5 外部接口 / B1 接口日志与重放 / B2 报告导出 均已实施并前端接入，2026-11-17） |
| 编制日期 | 2026-08-08 |
| 测试数说明 | 正文各阶段 `40/40`、`43/43` 为当时实测快照；当前全量 **147/147**（2026-11-18 审计字段批次后）。 |
| 背景 | 前端骨架（`src/NewLife.IQC.Frontend/`，Vue3+Vite+Element Plus）按《08》契约接入三个端点时发现若干偏差与缺口。本文档列出**必须修正（P0）**与**建议增强（P1/P2）**，供后端契约调整决策。 |

> 原则：判定逻辑以 `InspectionJudger` 为单一事实源，前端仅传值、不计算（已落实）。本文档只谈**契约层**问题。

---

## 0. 现状契约速查（已落地）

| 端点 | 方法 | 用途 | 状态 |
|---|---|---|---|
| `/api/inspect-plan?itemCode=` | GET | 物料默认方案适用项（预载勾选） | ✅ 可用 |
| `/api/item-masters` | GET | 物料主数据列表（启用项 + 关键字过滤，替换前端 Mock） | ✅ 可用（P1-1） |
| `/api/defect-photo` | POST/GET | 缺陷照片上传 / 列表（逐件级，可多张） | ✅ 可用（P1-2） |
| `/api/defect-photo/{id}/file` | GET | 取照片字节 | ✅ 可用（P1-2） |
| `/api/inspection-order` | POST | 提交检验单（含逐件值）+ 三级判定落库 | ✅ 可用 |
| `/api/receipt` | POST | 收货单幂等生成检验单 | ✅ 可用 |
| `/api/receipt/lookup?rcNumber=` | GET | 按 RC 查落库收货单抬头/行，供录入页快速带入（行含已有检验单标记） | ✅ 可用 |
| `/api/inspection-order/{id}/disposition` | POST | 审核/处置（含批准人，锁定 FR-06/FR-07） | ✅ 可用（P1-3） |
| `/api/inspection-order` | GET | 检验单列表查询（四维筛选 + 分页，倒序） | ✅ 可用（P2-1） |
| `/api/inspection-order/draft` | POST | 中途存草稿（落库不判定，Status=Draft） | ✅ 可用（P2-2） |
| `/api/report` | POST | 生成检验报告（按 OrderId 汇总，不持久化） | ✅ 可用（P2-3） |
| `/api/report/{orderId}` | GET | 获取检验报告 | ✅ 可用（P2-3） |
| `/api/inspection-order/{id}` | GET | 草稿续录/详情回填（`InspectionOrderSubmitDto`） | ✅ 可用（P3-①） |
| `/api/inspection-order/{id}` | DELETE | 删除草稿（仅 Draft 可删，已提交/处置 409） | ✅ 可用（P3-①） |
| `/api/report/send` | POST | 推送检验报告（FR-08，渠道/接收人回执，不持久化） | ✅ 可用（P3-②） |

统一错误体：`{ code:int, message:string }`；业务异常 400，其他 500，重复 RC 行 409。
- **不合格描述契约（2026-11-23 接通）**：`PieceValueDto.description`（可空，≤500 字）由录入页「不合格处理」区按件填写，随 `POST /api/inspection-order` 与 `POST /api/inspection-order/draft` 提交；后端按「检验项 + 第几件」落 `DefectRecord`（唯一索引 `OrderId+ItemId+PieceNo`），空值不落库。`GET /api/inspection-order/{id}` 在 `pieces[].description` 原样回填，供草稿续录/继续检验编辑。前端只带当前仍判不合格的件，改合格后残留描述不落库。此前该 textarea 无 `v-model`、DTO 无字段、后端无写入，属于三处未接通的半成品。
- **提交/草稿必填契约**：`POST /api/inspection-order` 与 `POST /api/inspection-order/draft` 的 `RCNumber` 必填（空/空白 → 400「收货单号 RC 不能为空」）。原因：`RCNumber + RCLineNo + InspectCount` 为唯一索引，空 RC 曾穿透到数据库撞键报 500（2026-11-18 实测踩坑）。前端录入页同步在「生成检验单」及提交/存草稿前拦截。只读查询/作废/主数据同步等端点的 RC 为可选条件，不受此约束。

---

## 1. P0 — 必须修正

### 1.1 性能型(Function)逐件判定被后端静默忽略（正确性缺陷）✅ 已修复 2026-08-08

**状态**：P0-1 已修复。修复是**两层**的——

1. **引擎层** `InspectionJudger.JudgePiece`：原仅 `ValueType=="目视"` 走切换判定，现改为 `ValueType ∈ {目视, 性能}` 均直接采用 `PassFail` 切换判定（见 `JudgerTests.L1_Function_TrustEntry` 回归）。
2. **Controller 层** D-01：原 `else` 数值分支会覆盖性能项 `PassFail` 为 `None/Pass`，现与引擎一致——`{目视, 性能}` 保留前端切换判定，仅 `数值` 走 `MeasureValue` 比较（见 `ApiControllerTests.InspectionOrder_Post_FunctionItem_FailIsHonored` 端到端回归，用**英文** `ValueType` 验证 P0-2 同时成立）。

**现象（修复前）**：前端性能项按原型是「合格/不合格 切换 + 可选参考值」（与外观同逻辑，非数值测量）。但 `InspectionOrderController` 的 D-01 分支仅对 `ValueType == "目视"` 采用切换判定：

```csharp
if (p.IsNa) rec.PassFail = NA;
else if (p.ValueType == InspectionJudger.ValueTypeVisual) rec.PassFail = p.PassFail; // 仅目视
else rec.PassFail = p.MeasureValue.HasValue ? Pass : None;                            // 其余按数值
```

性能项 `ValueType="性能"` 落入 `else` 数值分支 → `PassFail` 由 `MeasureValue` 是否有值决定。而性能项 `MeasureValue` 恒为 null（参考值走 `ReferenceValue` 字段）→ `PassFail=None`（未录）→ 判定默认合格。**即用户在性能项标记的「不合格」会被后端当作合格。** 外观项若词表对齐后同理（见 1.2）。

**修复（推荐）**：把 Function 与 Visual 同等对待，仅 Dimension 走数值分支：

```csharp
if (p.IsNa) rec.PassFail = NA;
else if (p.ValueType == ValueTypeVisual || p.ValueType == ValueTypeFunction)
    rec.PassFail = p.PassFail;            // 目视/性能：用前端切换判定
else
    rec.PassFail = p.MeasureValue.HasValue ? Pass : None; // 数值：用实测值
```

`InspectionJudger.JudgeItem` 内部按 `ValueType` 区分的逻辑（目视/性能按 PassFail 计、数值按超差计）需一并核对，确保 Function 走与 Visual 相同的判定。

### 1.2 ValueType 词表前后端不一致（中文 vs 英文）✅ 已修复 2026-08-08

**状态**：P0-2 已修复（契约英文化 + 双语兼容，零数据迁移）。

**现象（修复前）**：`InspectionJudger` 常量实际为**中文**——`ValueTypeVisual="目视"`、`ValueTypeNumeric="数值"`、`ValueTypeFunction="性能"`（见 `InspectionJudger.cs`）。而 `Category` 用的是**英文** `Visual/Dimension/Function`（DTO 注释一致）。前端最初按英文发送 `ValueType`，导致 1.1 的 `== "目视"` 比较恒为假、所有项都被当成数值分支。

**采用的修复（轻量、无迁移）**：不强行改内部常量（避免动数据模型与已存数据），而是在 **API 边界**做归一化——`InspectionOrderSubmitService.NormalizeValueType` 接受英文 `Visual/Numeric/Function` 或内部中文 `目视/数值/性能`（含 `Category` 别名 `Dimension`），统一映射为 `InspectionJudger` 内部中文常量。契约层正式收**英文** `Visual/Numeric/Function`，存储/判定仍用内部常量，前后端解耦。详见《08》§4 D-01 说明。

**当前对齐**：前端 `buildSubmitDto` 已改为发送英文 `ValueType`（Dimension→`Numeric`，Visual→`Visual`，Function→`Function`），后端归一化后落库为内部中文常量（见 `ApiControllerTests.InspectionOrder_Post_FunctionItem_FailIsHonored` 断言 `r.ValueType == "性能"`）。

### 1.3 枚举规范需在《08》固化

建议在《08》单设「枚举规范」小节，固定以下取值（避免后续端点各自发挥）：
- `Category`：`Visual` / `Dimension` / `Function`
- `ValueType`：与 Category 对齐（现状中文 `目视/数值/性能`，建议英文化后 `Visual/Numeric/Function`）
- `PassFail`（逐件）：`Pass` / `Fail` / `NA` / `None`（未录哨兵） / `Pending`
- `Disposition`（整批）：`Accept` / `Reject` / `Concession`（让步接收；需批准人，强制不合格项禁止让步）
- `ItemResult`（单项）：`Pass` / `Fail` / `NA` / `Pending`

---

## 2. P1 — 建议增强（影响前端完整性）

### 2.1 缺 `GET /api/item-masters` 主数据列表 ✅ 已实施 2026-08-08

**状态**：P1-1 已实施。新增 `ItemMasterController`（`GET /api/item-masters`）+ `ItemMasterDto`，返回启用物料列表（编码/名称/规格/单位/默认供应商编码+名称）；支持 `keyword` 按编码或名称模糊匹配（不区分大小写）。
- 前端：删除 `src/mock/itemMasters.ts` 占位，改用 `GET /api/item-masters`（`useInspectionStore.loadItemMasters()` 在挂载时拉取，`InspectionEntry.vue` 物料下拉绑定 `itemCode/itemName`）；选物料自动带出 `DefaultSupplierCode`。
- 测试：`ApiControllerTests.ItemMasters_Get_ReturnsActive`（启用过滤 + 关键字 + 供应商联表 + 禁用项不出现）。
- 说明：主数据未含默认 PO 行（PO 行来自收货单，不在物料主数据内）；如确需「物料→默认 PO 行」联动，属业务配置，不在本端点范围。

### 2.2 处置三态(accept/reject/deviation) + 批准人（✅ 已实施 2026-08-08，决策 A）

前端有处置选择 + 批准人输入；`POST /api/inspection-order` 不接收 `Disposition`/`Approver`（提交只出系统判定结论，且 `Status=Review` 待审核）。
- **决策 A（已采用）**：判定权威保留在提交；最终处置归独立的**审核/处置端点** `POST /api/inspection-order/{id}/disposition`（对应 FR-06/07 审核与锁定）。校验：让步接收必填批准人；存在禁止让步的强制不合格项则拒绝让步；反向覆盖（拒收改接收/接收改拒收）须走复检。落库 `IsLocked=true`、`Status=Completed`。
- 决策 B（未采用）：在 `InspectionOrderSubmitDto` 增加 `ManualDisposition`/`Approver` 覆盖字段。
- 前端：`InspectionEntry.vue` 提交后进入「待审核」态，按系统判定动态呈现选项（Reject→拒收/让步接收；Accept→确认接收），填批准人/备注后「提交审核」锁定。
- 测试：`ApiControllerTests.InspectionOrder_Review_*` 覆盖让步需批准人、锁定、拒收改接收 409、不存在 404。

### 2.3 缺陷照片上传端点缺失 ✅ 已实施 2026-08-08

**状态**：P1-2 已实施。新增 `DefectPhotoController`（`POST/GET /api/defect-photo` + `GET /api/defect-photo/{id}/file`）。
- 上传 `multipart`：`OrderNo` + `ItemName` + `PieceNo` + `File`；经 `ItemName` 解析 `ItemId`（与提交时一致），同件多张以 `SeqInPiece` 递增；落盘 `App_Data/DefectPhotos/{orderId}/{itemId}/`，库内存相对路径。
- 取图：`GET /api/defect-photo/{id}/file` 返回字节（按扩展名映射 MIME），缩略图 `src` 直接指向该 URL。
- 前端：`InspectionEntry.vue` 提交成功后对每条不合格项提供「＋上传」入口（`onPhotoSelected` → `uploadDefectPhoto`）。
- 测试：`ApiControllerTests.DefectPhoto_Upload_List_And_Serve`（上传 + 列表 + 取图字节 + 扩展名/大小校验）。
- 说明：照片在**提交后**上传（需已存在的 `orderNo`；录入阶段不合格项在提交后才有对应 `ItemId`），与原型"录入时即拍"略有差异——因 `DefectPhoto` 关联 `ItemId`，而 `ItemId` 提交时才生成。如需录入中即拍，需引入"暂存草稿/临时键"，属后续增强。

---

## 3. P2 — 后续模块端点（路线图层）

| 端点 | 用途 | 状态 |
|---|---|---|
| `GET /api/inspection-order?itemCode=&supplier=&dateFrom=&dateTo=&disposition=&pageIndex=&pageSize=` | 我的检验单 / 记录查询（四维筛选 + 分页） | ✅ 已实施 2026-08-08（P2-1） |
| `POST /api/inspection-order/draft` | 中途存草稿（落库不判定，Status=Draft） | ✅ 已实施 2026-08-08（P2-2） |
| `POST /api/report`、`GET /api/report/{orderId}`、`POST /api/report/send` | 报告生成、获取与推送（不持久化，《04》§4.5，FR-08） | ✅ 已实施 2026-08-08（P2-3 + P3-②）；`send` 推送已新增并前端接入 |

### P3 — 录入增强与后台维护（路线图层，均已实施 2026-08-08）
| 端点 | 用途 | 状态 |
|---|---|---|
| `GET /api/inspection-order/{id}` | 草稿续录/详情回填（反向重建 SubmitDto） | ✅ 已实施（P3-①） |
| `DELETE /api/inspection-order/{id}` | 删除草稿（仅 Draft 可删，已提交/处置 409） | ✅ 已实施（P3-①） |
| `POST /api/report/send` | 推送检验报告（FR-08） | ✅ 已实施（P3-②） |
| Cube `EntityController<T>` ×6 | 物料/供应商/检验项字典/方案/方案明细/系统参数 后台维护 | ✅ 已实施（P3-③） |

---

## 4. 前端骨架当前处理（对齐说明）

- `ValueType`：✅ 已切回英文（`Visual`/`Numeric`/`Function`），后端 `NormalizeValueType` 双语兼容并归一化（见 1.2）。
- 物料下拉：✅ 已接入 `GET /api/item-masters`，删除 Mock 占位（见 2.1）。
- 处置选择器：✅ 已接入独立审核端点 `POST /api/inspection-order/{id}/disposition`；提交后按系统判定（Reject→拒收 / Accept→接收）动态呈现选项，选处置 + 填批准人后「提交审核」锁定（见 2.2）。
- 缺陷照片区：✅ 已接入（提交后逐件上传，见 2.3）。
- 实时判定：前端本地预览（件→项→批），**权威以后端返回为准**；1.1 已修复，性能项本地预览与后端结果现一致。
- 检验单查询：✅ 已接入 `GET /api/inspection-order`（`InspectionHistory.vue` 四维筛选 + 分页，挂载即 `store.loadOrders()`，见 P2-1）。
- 存草稿：✅ 已接入 `POST /api/inspection-order/draft`（`InspectionEntry.vue` 阶段三「存草稿（不判定）」按钮 → `store.saveDraftOrder()`，复用 `buildSubmitDto()`，见 P2-2）。
- 检验报告：✅ 已接入 `POST /api/report` + `GET /api/report/{orderId}`（`InspectionHistory.vue` 行内「查看报告」→ `ReportView.vue` 展示 + 打印，见 P2-3）。
- 草稿续录：✅ 已接入 `GET /api/inspection-order/{id}` + `DELETE /api/inspection-order/{id}`（`InspectionHistory.vue`「续录」按钮 → `/entry?draftId=`；`InspectionEntry.vue` 挂载按 `draftId` 回填网格、`submit()` 先删旧草稿再落新单，见 P3-①）。
- 报告推送：✅ 已接入 `POST /api/report/send`（`ReportView.vue`「发送报告」按钮 → `sendReport`，成功后顶部显示发送横幅，见 P3-②）。

---

## 5. 建议的调整顺序

1. ✅ **1.1**（Function 判定忽略）—— 已修复（引擎 + Controller 两层）。
2. ✅ **1.2/1.3 词表**（ValueType 英文化 + 双语兼容归一化）—— 已修复，枚举规范在《08》§4 D-1 已固化。
3. ✅ **2.1 `GET /api/item-masters`** —— 已实施（后端 + 单测 + 前端接入，替换 Mock）。
4. ✅ **2.3 缺陷照片上传/取图** —— 已实施（后端 + 单测 + 前端提交后上传）。
5. ✅ **2.2 处置/审核端点（P1-3）** —— 已实施（独立 `POST /api/inspection-order/{id}/disposition`，后端 + 单测 + 前端接入，40/40 单测全绿）。
6. ✅ **P2 端点（查询 / 草稿 / 报告）** —— 已实施（后端 `GET /api/inspection-order` + `POST /api/inspection-order/draft` + `ReportController`，+3 单测；前端 `InspectionHistory.vue` / `ReportView.vue` / 录入页「存草稿」按钮，typecheck + build 全绿）。
7. ✅ **P3-① 草稿续录详情/删除** —— 已实施（后端 `GET /api/inspection-order/{id}` + `DELETE /api/inspection-order/{id}` +3 单测；前端 `InspectionHistory.vue`「续录」+ `InspectionEntry.vue` 回填，typecheck + build 全绿，43/43 单测全绿）。
8. ✅ **P3-② 报告推送 send（FR-08）** —— 已实施（后端 `POST /api/report/send` + 单测；前端 `ReportView.vue`「发送报告」按钮）。
9. ✅ **P3-③ Cube 基础数据维护** —— 已实施（`Areas/Basics/Controllers/` 下 7 个 `EntityController<T>` 子类，打 `[BasicsArea]` 后由 Cube 自动建菜单，中文 `[DisplayName]` 标注；曾因命名空间未按 `<区域类命名空间>.Controllers` 约定而全 403，2026-11-17 修正，详见《08》§10.2）。

*文档 09 v0.9 结束。P0-1/P0-2 已修复并通过单测；P1-1 物料、P1-2 缺陷照片、P1-3 处置审核端点、P2 查询/草稿/报告、P3 草稿续录详情/删除·报告推送 send(FR-08)·Cube 基础数据维护、A1～A5 外部接口批次、B1 接口日志与重放、B2 报告导出（Excel/PDF/ZIP + 双语）、B3 报告发送（SendLog + 二次确认 + 渠道可插拔）均已落地并前端接入（当前 **138/138** 单测 + 前端 typecheck/build 全绿；阶段快照见正文）。*
