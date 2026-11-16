# 08 · Web API 接口实现（Controller Layer）

> 版本：v1.7 ｜ 状态：已落地（代码 + 单测 61 项全绿 + 端到端冒烟通过）｜ 日期：2026-08-08（续：P0-1/P0-2 已修复；P1-1 物料、P1-2 缺陷照片、P1-3 处置/审核端点、P2 查询/草稿/报告已实施并前端接入；P3 草稿续录详情/删除 + 报告推送 send + Cube 基础数据维护已实施；认证与权限、供应商 PO Line 报告隔离已实施）  
> 关联文档：《04》页面结构与交互设计 §接口契约、《07》应用服务层设计、《03》数据模型  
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

---


## 2. 端点总览

三个端点均落在 `NewLife.IQC.Web/Controllers/Api/`，命名空间 `NewLife.IQC.Web.Controllers.Api`。

| 端点                                       | 方法       | 控制器                         | 说明                                                            |
| ---------------------------------------- | -------- | --------------------------- | ------------------------------------------------------------- |
| `/api/inspect-plan?material={code}`      | GET      | `InspectPlanController`     | 查询物料默认已发布方案的适用项                                               |
| `/api/materials`                         | GET      | `MaterialsController`       | 物料主数据列表（启用项 + 关键字过滤）                                          |
| `/api/defect-photo`                      | POST/GET | `DefectPhotoController`     | 缺陷照片上传 / 列表（逐件级，可多张）                                          |
| `/api/defect-photo/{id}/file`            | GET      | `DefectPhotoController`     | 取照片字节（供缩略图/原图）                                                |
| `/api/inspection-order`                  | POST     | `InspectionOrderController` | 提交检验单（含逐件值），服务端判定并落库                                          |
| `/api/inspection-order`                  | GET      | `InspectionOrderController` | 检验单列表查询（四维筛选 + 分页，按创建时间倒序）                                    |
| `/api/inspection-order/draft`            | POST     | `InspectionOrderController` | 中途存草稿（落库但不判定，状态置 Draft）                                       |
| `/api/inspection-order/{id}/disposition` | POST     | `InspectionOrderController` | 审核/处置（Accept/Reject/Concession + 批准人），锁定检验单（FR-06/FR-07，决策 A） |
| `/api/inspection-order/{id}`             | GET      | `InspectionOrderController` | 草稿续录/详情回填：返回 `InspectionOrderSubmitDto`（含逐件值），供录入页还原网格        |
| `/api/inspection-order/{id}`             | DELETE   | `InspectionOrderController` | 删除草稿（仅 `Status=Draft` 可删；已提交/已处置 409）                         |
| `/api/report`                            | POST     | `ReportController`          | 生成检验报告（按 OrderID 汇总，不持久化）                                     |
| `/api/report/{orderId}`                  | GET      | `ReportController`          | 获取检验报告                                                        |
| `/api/report/send`                       | POST     | `ReportController`          | 推送检验报告（FR-08：生成报告 + 渠道/接收人回执，不持久化）                            |
| `/api/receipt`                           | POST     | `ReceiptController`         | 推送收货单，自动生成检验单与逐件网格                                            |
| `/api/report/supplier`                   | GET      | `ReportController`          | 供应商只读报告（按 SupplierCode 精确隔离，PO Line 层级，不含 Sequence/逐件/内部判定）             |
| `/api/integrations/suppliers`            | POST     | `IntegrationController`     | 外部接口：供应商主数据批量 Upsert（FR-09 API-02，A2）                              |
| `/api/integrations/materials`            | POST     | `IntegrationController`     | 外部接口：物料主数据批量 Upsert（FR-09 API-03，A3）                               |

### 2.1 外部系统接口认证（A1，2026-11-16）

`api/integrations/*` 为外部系统专用通道，**不走 Cube 会话认证**，改用 appId + Token + IP 白名单：

- 请求头：`X-IQC-AppId`、`X-IQC-Token`（常量定义于 `ExternalApiAuthenticator`）。
- 配置节点：`Iqc:ExternalApi`（三份 appsettings 均有），含 `Enabled`、`RequireIpWhitelist`、`AllowedIps`、`Accounts`（appId→Token）。
- IP 白名单支持精确 IPv4 与 CIDR（如 `10.0.0.0/8`），`*` 表示不限；开发环境 `RequireIpWhitelist=false` 便于联调，生产必须开启并填实际内网 IP。
- 生产部署前必须替换 `Accounts` 中的 `CHANGE_ME_EXTERNAL_API_TOKEN` 占位符，并限制 appsettings 文件权限。
- 过滤器 `[ExternalApiAuth]` 放在控制器上；不与 `EntityAuthorize`/`IqcPermission` 叠加（否则会被 Cube 登录态拦截）。
- 反向代理后部署须在 `Program.cs` 启用 `ForwardedHeaders`，否则 IP 白名单拿到的是代理地址。
- Upsert 保护边界：物料 `DefaultSupplierCode` 等本地质量字段、供应商 `SupplierContact` 均不被同步覆盖。

> **路由必须写死 kebab-case**。`[Route("api/[controller]")]` 的 `[controller]` 令牌取的是**类名原文**（`InspectPlanController` → `/api/InspectPlan`），与《04》约定的 `/api/inspect-plan` 不符。三个控制器均已改为显式模板。

---

## 3. GET /api/inspect-plan

### 请求

| 参数         | 位置    | 类型     | 必填 | 说明   |
| ---------- | ----- | ------ | -- | ---- |
| `material` | Query | string | 是  | 物料编码 |

### 处理

按 `MaterialCode + IsDefault=true + Status="Published"` 定位方案，再取 `IsApplicable=true` 的明细。  
`ItemName` 优先取检验项目字典 `InspectItemDict.FindByKey(ItemCode)`，**字典缺失时回落为 ItemCode**（不报错，保证前端可用）。

### 响应（200）

```json
{
  "materialCode": "M002", "planCode": "P-M002", "version": 1,
  "items": [
    { "itemCode": "D001", "itemName": "长度", "category": "Dimension",
      "equipment": "卡尺", "stdValue": 50, "upperLimit": 50.1, "lowerLimit": 49.9,
      "unit": "mm", "decimalPlaces": 2, "includeUpper": true, "includeLower": true,
      "ac": 0, "isKeyItem": true, "forbidConcession": true,
      "defaultSampleCount": 3, "referenceValue": "0" }
  ]
}
```

### 状态码

| 码   | 场景                   |
| --- | -------------------- |
| 200 | 找到方案（`items` 可能为空数组） |
| 400 | `material` 为空        |
| 404 | 该物料无已发布默认方案          |

> 前端用途：录入界面「检验项动态配置」阶段预载默认勾选项。返回 404 属正常业务分支，前端应引导用户手工添加检验项，而非报错。

---

## 3.1 GET /api/materials（P1-1）

物料主数据查询，供前端阶段一「物料下拉」选择（替换骨架期 Mock，见《09》§2.1）。

### 请求

| 参数        | 位置    | 类型     | 必填 | 说明                               |
| --------- | ----- | ------ | -- | -------------------------------- |
| `keyword` | Query | string | 否  | 按物料编码或名称模糊匹配（不区分大小写）；省略则返回全部启用物料 |

### 处理

按 `IsActive=true` 取全部启用物料，内存过滤 `keyword`（避免 XCode 字符串 Contains 的方言差异）；按 `MaterialCode` 升序；`DefaultSupplierName` 由 `Supplier.FindByKey(DefaultSupplierCode)` 联表带出（编码为空则为 null）。

> 主数据量小，内存过滤足够；若后续物料规模大，再改为 XCode 条件拼接。

### 响应（200，始终返回数组，空列表表示无匹配）

```json
[
  { "materialCode": "M002", "materialName": "工程塑料壳", "specification": "ABS",
    "unit": "PCS", "defaultSupplierCode": "S001", "defaultSupplierName": "鸿运精密", "isActive": true }
]
```

### 状态码

| 码   | 场景         |
| --- | ---------- |
| 200 | 始终成功（含空数组） |

> 前端用途：录入页挂载时 `store.loadMaterials()` 拉取；选物料自动带出 `DefaultSupplierCode` 到供应商字段。

---

## 3.2 POST /api/defect-photo（P1-2）

缺陷照片上传 / 查询（对应 Doc/04「逐件级 + 可多张」与 Doc/09 §2.3）。关联维度 = 检验单 + 检验项 + 第几件（与 `DefectPhoto` 实体一致）。

### 上传请求（multipart/form-data）

| 字段            | 类型        | 必填 | 说明                                             |
| ------------- | --------- | -- | ---------------------------------------------- |
| `OrderNo`     | string    | 是  | 检验单号（业务号）                                      |
| `ItemName`    | string    | 是  | 检验项名称（解析 ItemID，须与提交时一致）                       |
| `PieceNo`     | int       | 是  | 第几件（≥1）                                        |
| `Description` | string    | 否  | 缺陷描述（本版仅落库 `DefectPhoto.FileName` 等，描述字段后续可扩展） |
| `Uploader`    | string    | 否  | 上传人                                            |
| `File`        | IFormFile | 是  | 图片（jpg/png/gif/webp/bmp，≤10MB）                 |

### 处理

1. 校验 `OrderNo` → 找不到 404；解析 `ItemName` 得 `ItemID`（该单下未找到 → 400）。
2. 校验扩展名 / 大小（不合规 → 400）。
3. 同 `(OrderID,ItemID,PieceNo)` 取当前最大 `SeqInPiece` + 1（同件多张递增）。
4. 落盘 `App_Data/DefectPhotos/{orderId}/{itemId}/{pieceNo}_{seq}.{ext}`，库内仅存相对路径 `App_Data/DefectPhotos/...`。
5. 插入 `DefectPhoto`，返回元数据（`Url = /api/defect-photo/{id}/file`）。

> 存储根 = `AppContext.BaseDirectory/App_Data/DefectPhotos`（与 §7.2 SQLite 相对路径同基准）。取图走 `GET /api/defect-photo/{id}/file`（`PhysicalFileResult`，按扩展名映射 MIME），不依赖静态文件托管。

### 列表 / 取图

- `GET /api/defect-photo?orderNo=&itemName=&pieceNo=` → 该单照片列表（按件号升序）。
- `GET /api/defect-photo/{id}/file` → 照片字节（404 若记录或文件缺失）。

### 状态码

| 码   | 场景                    |
| --- | --------------------- |
| 200 | 上传成功 / 列表成功 / 取图成功    |
| 400 | 缺参、扩展名不符、超 10MB、单项不存在 |
| 404 | 检验单不存在 / 照片或文件缺失      |

> 前端用途（提交后）：`InspectionEntry.vue` 在提交成功后，对每条不合格项（`ngEntries`）提供「＋上传」入口，`onPhotoSelected` 以 `FormData` 调用 `uploadDefectPhoto`，缩略图 `src` 指向返回 `url`。

---

## 4. POST /api/inspection-order

前端「三阶段同屏录入」的落盘入口，也是 FR-04 判定的触发点。

### 请求体要点

```
InspectionOrderSubmitDto
├── MaterialCode / SupplierCode / RCNumber / RCLineNo
├── SampleMode: "Category" | "Unified"
├── SampleCountVisual / SampleCountDimension / SampleCountFunction
└── Items: OrderItemSubmitDto[]
        ├── ItemCode / ItemName / Category / Source / Equipment
        ├── 标准快照：StdValue / UpperLimit / LowerLimit / Unit / DecimalPlaces
        │             / IncludeUpper / IncludeLower / Ac / IsKeyItem / ForbidConcession
        ├── SampleCount
        └── Pieces: PieceValueDto[]  { PieceNo, ValueType, MeasureValue?, PassFail, IsNa }
```

### 处理流程

1. **结构校验**：`Items` 为空 → 400。
2. **重复拦截**：按 `RCNumber + RCLineNo + InspectCount=0` 查重，已存在 → 409（提前拦住数据库唯一约束，给出可读提示）。
3. **件数钳制**：`SamplingService.ResolveSampleCounts(...)` 按双模式规则裁剪，上限 10。
4. **开启事务**：`var dal = InspectionOrder.Meta.Session.Dal; dal.BeginTransaction(ReadCommitted);`
5. 插入 `InspectionOrder`（`Status="InProgress"`、`Disposition="Pending"`、单号由 `SamplingService.GenerateOrderNo()` 生成）。
6. 逐项插入 `InspectOrderItem`（含标准快照）+ 逐件插入 `InspectRecord`（应用下方 D-01 规则）。
7. 每项调 `InspectionJudger.JudgeItem(...)` 回写 `ItemResult`，累积 L2 结果。
8. 调 `InspectionJudger.JudgeBatch(l2)` 回写 `Disposition`，`Status` 置 `Completed`。
9. `Commit()`；异常 `Rollback()`。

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
  "orderID": 2, "orderNo": "IQC-20260808-002",
  "disposition": "Reject", "forbidConcession": true, "hasKeyItemFail": true,
  "items": [
    { "itemCode": "V001", "itemName": "外观", "itemResult": "Pass" },
    { "itemCode": "D001", "itemName": "长度", "itemResult": "Fail" }
  ]
}
```

### 状态码

| 码   | 场景                    |
| --- | --------------------- |
| 200 | 提交成功，返回三级判定结果         |
| 400 | 无检验项                  |
| 409 | 同一 RC 行已存在检验单（需走复检流程） |

---

## 4.1. POST /api/inspection-order/{id}/disposition（处置/审核，FR-06/FR-07）

提交只产生系统判定结论（`InspectionOrder.Disposition` = Accept/Reject，`Status` = Review 待审核）；**最终处置由本端点经人工审核落库并锁定**（Doc/09 决策 A）。反向覆盖（拒收改接收 / 接收改拒收）不被允许，须走复检流程。

**请求体 `DispositionReviewDto`**：

```json
{ "disposition": "Concession", "approver": "QC经理", "remark": "尺寸超差但不影响装配" }
```

- `disposition`：`Accept` / `Reject` / `Concession`（让步接收）。非法值 → 400。
- `approver`：让步接收必填；拒收建议填写。
- `remark`：可选备注。

**响应 `DispositionResultDto`**：回传 `disposition / approver / dispositionDate / isLocked=true`。

**状态码**：

| 码   | 场景                                        |
| --- | ----------------------------------------- |
| 200 | 处置成功并锁定                                   |
| 400 | 结论为空 / 非法值 / 让步接收未填批准人                    |
| 404 | 检验单不存在                                    |
| 409 | 已锁定（再处置）/ 拒收改接收（须复检）/ 存在禁止让步的强制不合格项却选让步接收 |

> 注：提交后 `Status` 为 `Review`，审核端点落库后转 `Completed` 且 `IsLocked=true`；`IsLocked` 是后续不可改的唯一标志（复检走新的 `InspectCount` 检验单）。

---

## 4.2. GET /api/inspection-order（检验单查询，P2-1）

检验记录查询页（Doc/09 P2-1）的列表数据源：四维筛选（物料/供应商/处置）+ 创建日期范围 + 分页，按 `CreateTime` 倒序。

### 请求（Query）

| 参数             | 类型     | 必填 | 说明                                                      |
| -------------- | ------ | -- | ------------------------------------------------------- |
| `MaterialCode` | string | 否  | 物料编码模糊匹配（`Contains`）                                    |
| `SupplierCode` | string | 否  | 供应商编码模糊匹配                                               |
| `Disposition`  | string | 否  | 处置结论精确匹配：`Accept` / `Reject` / `Concession` / `Pending` |
| `DateFrom`     | date   | 否  | 创建时间起（含）                                                |
| `DateTo`       | date   | 否  | 创建时间止（含当日 23:59:59.9999999）                             |
| `PageIndex`    | int    | 否  | 页码，从 1 开始，默认 1                                          |
| `PageSize`     | int    | 否  | 每页条数，1..200，默认 20                                       |

### 处理

1. `WhereExpression` 拼接四个可选条件（空值跳过）。
2. `InspectionOrder.FindAll(exp)` 取全量后 LINQ `OrderByDescending(CreateTime).Skip((pageIndex-1)*pageSize).Take(pageSize)`（XCode 12 无 `PageParameter`，采用手写分页，见 Doc/09 §3 踩坑）。
3. `SubmitTime` 未录入（`== default(DateTime)`）以 `null` 返回，前端显式区分草稿/已提交。

### 响应（200，`PagedResult<InspectionOrderListItemDto>`）

```json
{ "total": 3, "pageIndex": 1, "pageSize": 20, "totalPages": 1,
  "items": [ { "id": 5, "orderNo": "IQC-20260808-005", "materialCode": "M001",
    "supplierCode": "S001", "status": "Review", "disposition": "Reject",
    "isLocked": false, "creator": "QC1", "createTime": "2026-08-08T10:00:00",
    "submitTime": "2026-08-08T10:05:00" } ] }
```

### 状态码

| 码   | 场景              |
| --- | --------------- |
| 200 | 始终成功（空条件返回全量分页） |

> 前端用途：`InspectionHistory.vue` 挂载即 `store.loadOrders()`；筛选表单合并进 `ordersQuery` 后翻页复用同一查询。

---

## 4.3. POST /api/inspection-order/draft（中途存草稿，P2-2）

录入过程中断时落库保存，但**跳过三级判定**，状态置 `Draft`，供后续续录/提交。草稿不做 RC 行重复校验（中间态，最终 `POST /api/inspection-order` 提交时再校验）。

### 请求体

与 `POST /api/inspection-order` 完全相同（`InspectionOrderSubmitDto`）。结构校验：`Items` 为空 → 400。

### 处理

复用 `CreateOrder`（状态置 `Draft` 而非 `InProgress`）+ `SaveItemsAndRecords`（仅落库，不判定），同一事务；`InspectOrderItem.ItemResult` 保持 `Pending`，`InspectRecord.PassFail`（含 `Fail`）原样保留，便于续录后判定。

### 响应（200，`DraftResultDto`）

```json
{ "orderID": 9, "orderNo": "IQC-20260808-009", "status": "Draft" }
```

### 状态码

| 码   | 场景     |
| --- | ------ |
| 200 | 草稿保存成功 |
| 400 | 无检验项   |

> 前端用途：`InspectionEntry.vue` 阶段三「存草稿（不判定）」按钮 → `store.saveDraftOrder()`，复用 `buildSubmitDto()` 装配。

---

## 4.3.1 GET /api/inspection-order/{id}（草稿续录/详情回填，P3-①）

录入页「载入草稿继续录入」的数据源：按 `id` 返回 `InspectionOrderSubmitDto`，把已落库的草稿/检验单反向重建为提交 DTO（含逐件值），供前端 `InspectionEntry.vue` 还原三阶段网格。

### 处理

- `InspectionOrder.FindByID(id)` 找不到 → 404。
- `BuildSubmitDto(order)` 私有静态：按 `ID` 排序 `InspectOrderItem`，每项按 `PieceNo` 排序 `InspectRecord`，逐件映射为 `PieceValueDto`（数值型带 `MeasureValue`，视觉/性能带 `PassFail`）。`None` 哨兵保留（未录即 `None`/无 `MeasureValue`），确保续录后判定与原意一致。

### 响应（200，`InspectionOrderSubmitDto`）

与 `POST /api/inspection-order` 请求体同构（见 §4），可直接喂回 `buildSubmitDto()` 反序列化。

### 状态码

| 码   | 场景       |
| --- | -------- |
| 200 | 返回提交 DTO |
| 404 | 检验单不存在   |

> 前端用途：`InspectionHistory.vue` 行内「续录」按钮 → `router.push({ path:'/entry', query:{ draftId } })`；`InspectionEntry.vue` 挂载时若 `route.query.draftId` 存在，调 `store.loadDraftById(id)` → `getInspectionOrder(id)` → `loadDraft(dto)` 反向映射回网格（`stage=3`），提交时先 `deleteDraft(continuingDraftId)` 再落新单，避免重复单。

---

## 4.3.2 DELETE /api/inspection-order/{id}（删除草稿，P3-①）

仅允许删除 `Status="Draft"` 的草稿；已提交（InProgress/Completed/Review）或已处置的检验单不可删除（防止误删已生效数据）。

### 处理

1. `InspectionOrder.FindByID(id)` 找不到 → 404。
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

- `POST /api/report`，body `{ "orderID": 5 }`（`ReportRequestDto`）；`OrderID<=0` → 400。
- `GET /api/report/{orderId}`：路径参数。

### 处理（`ReportController.BuildReport`）

1. `InspectOrderItem.FindAll(OrderID==id)` 取项；逐项 `InspectRecord.FindAll(ItemID==it.ID)` 统计 `PassFail==Fail` 件数（`FailCount`）。
2. `FailItemCount` = 单项结论为 `Fail` 的项数；`ItemResult` / `Disposition` 等直接来自库。
3. `DispositionDate` / `SubmitTime` 未录入（`== default`）以 `null` 返回；`GeneratedAt = DateTime.Now.ToString("o")`。

### 响应（200，`InspectionReportDto`）

```json
{ "orderID": 5, "orderNo": "IQC-20260808-005", "materialCode": "M001",
  "supplierCode": "S001", "status": "Completed", "disposition": "Reject",
  "dispositionApprover": "QC经理", "dispositionDate": "2026-08-08T11:00:00",
  "createTime": "2026-08-08T10:00:00", "submitTime": "2026-08-08T10:05:00",
  "itemCount": 1, "failItemCount": 1,
  "items": [ { "itemCode": "V001", "itemName": "外观", "category": "Visual",
    "itemResult": "Fail", "isKeyItem": false, "forbidConcession": false,
    "sampleCount": 1, "failCount": 1 } ],
  "generatedAt": "2026-08-08T11:30:00.0000000+08:00" }
```

### 状态码

| 码   | 场景                   |
| --- | -------------------- |
| 200 | 生成/获取成功              |
| 400 | `OrderID<=0`（仅 POST） |
| 404 | 检验单不存在               |

> 前端用途：`InspectionHistory.vue` 行内「查看报告」→ `router.push(/report/:id)`；`ReportView.vue` 调 `getReport(id)` 展示，附「打印」（`window.print()`）。

---

## 4.5 POST /api/report/send（推送检验报告，FR-08，P3-②）

在 `POST /api/report`（生成结构化报告）基础上增加**推送动作**：生成报告后附带渠道与接收人回执（`ReportSendResultDto`）。报告本身不持久化（与 §4.4 一致），推送动作亦不落库（仅返回回执，便于后续接邮件/消息总线）。

### 请求体 `ReportSendRequestDto`

```json
{ "orderID": 5, "receiver": "QC经理", "channel": "Screen" }
```

- `orderID`：必填，`<=0` → 400。
- `receiver`：接收人（可选）。
- `channel`：推送渠道（可选，默认 `Screen`；预留 `Email`/`Message` 等）。

### 处理

1. `InspectionOrder.FindByID(orderID)` 找不到 → 404。
2. `BuildReport(order)` 生成 `InspectionReportDto`（同 §4.4）。
3. `channel` 为空归默认 `Screen`；组装 `ReportSendResultDto`（含 `SentAt=DateTime.Now`、`Receiver`、`Channel`、`Message`、`Report`）。

### 响应（200，`ReportSendResultDto`）

```json
{ "orderID": 5, "orderNo": "IQC-20260808-005", "sentAt": "2026-08-08T11:35:00.0000000+08:00",
  "receiver": "QC经理", "channel": "Screen",
  "message": "检验报告已发送（渠道 Screen） 至 QC经理",
  "report": { "orderID": 5, "disposition": "Reject", "itemCount": 1 } }
```

### 状态码

| 码   | 场景             |
| --- | -------------- |
| 200 | 推送成功，返回回执 + 报告 |
| 400 | `OrderID<=0`   |
| 404 | 检验单不存在         |

> 前端用途：`ReportView.vue` 新增「发送报告」按钮 → `sendReport({ orderID, channel:'Screen' })`，成功后顶部显示 `✓ 报告已于 {sentAt} 发送（渠道 Screen）` 横幅。

---

## 5. POST /api/receipt

API-00 入口，把仓库收货单转成检验单 + 空白逐件网格，供检验员后续录入。

### 请求体要点

```
ReceiptSubmitDto
├── RCNumber（必填）/ PONumber / SupplierCode / ReceivedQty / ReceiptDate
├── ExternalReceiptId  ← 幂等键
├── Source（默认 "Api"）/ Creator
└── Lines: ReceiptLineDto[]
        { RCLineNo, PONumber, POLineNo(string), SequenceNo, MaterialCode, OrderQty, ReceivedQty }
```

> **`POLineNo` 是字符串**（与 `Model.xml` 一致），传数字会被模型绑定拒绝并返回字段级错误。

### 处理

全部委托 `ReceiptService.GenerateFromReceipt(receipt, lines, creator)`，Controller 只做映射。  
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
- 该启动钩子已归档至 `src/NewLife.IQC/_obsolete_shims/DbConfig.cs.bak`。

### 7.5 XCode 驱动类型必须显式指定（2026-11-16 · 默认 MSSQL 踩坑）

- **现象**：三份 `appsettings` 连接串都已是 MSSQL，`DAL.ConnStrs["Default"]` 与 `DAL.Create("Default").ConnStr` 都显示 MSSQL，但启动日志仍是 `初始化数据库：Default/SQLite`，业务请求抛 `SQLiteMetaData.CreateDatabase` 的 500。
- **根因**：XCode 官方源码 `DbFactory.GetProviderType(connStr, provider)` 在连接串没有 `provider` 参数且实参为 null 时，**默认返回 SQLite 提供者**（末尾直接 `return _dbs[DatabaseType.SQLite].GetType()`）。连接串负责「连哪里」，驱动类型独立推断——两者不一致就走错数据库。
- **修复**：`Program.cs` 在 `AddCube()` 之前调用 `DAL.AddConnStr("Default", conn, null, "SqlServer")`，第 4 参显式指定 provider；该 API 会覆盖同名连接并重置已建 DAL 实例。
- **验证**：日志变为 `初始化数据库：Default/SqlServer`；MSSQL `IQC` 库由 XCode 自动建立 19 张业务表；登录后 `GET /api/materials` 返回 200。
- **注意**：`NewLife:Data:Default` 双写只保证连接串来源，不能修正驱动类型；不要只看连接串就以为切换成功，必须看启动日志的 `/SqlServer` 标记。
- **系统库同样适用**：2026-11-16 已将 `Membership` / `Log` / `Cube` 一并切到 MSSQL（`Cube` 保持 `MapTo=Membership` 继承驱动）。原有 263 行系统数据（admin、4 角色、46 菜单、113 参数等）从 SQLite 迁移至 MSSQL，源库备份在 `bin/Data/*.bak_20261116`。启动日志应见 `Default` / `Membership` / `Log` / `Cube` 四行均为 `/SqlServer`；验证 `admin/admin` 登录与 `/Auth/Info` 返回管理员角色。


### 7.2 SQLite 相对路径解析基准

`Data Source=App_Data/NewLife.IQC.db` 的相对路径按**应用基目录**解析，即 `bin/Debug/net8.0/App_Data/`，**不是**进程工作目录。排障时别找错库文件。

> **2026-11-16 更新**：默认运行库已改为 SQL Server（`Initial Catalog=IQC`），SQLite 仅用于单元测试的临时隔离库。上述路径说明只对历史配置或通过环境变量临时覆盖的场景有效。

### 7.3 `[controller]` 令牌不做 kebab 转换

详见 §2 说明。路由一律写显式模板。

### 7.4 本机开发环境注意

- 用 `dotnet xxx.dll` 启动时进程名是 `dotnet`，按名 kill 不掉；改用 apphost `bin/Debug/net8.0/NewLife.IQC.Web.exe` 启动，便于 `Stop-Process -Name NewLife.IQC.Web`。
- 残留宿主进程会锁 `bin` 下 DLL 导致 MSB3021/MSB3027 构建失败，重编译前先确认已停服。

---

## 8. 测试覆盖


### 单元/集成测试（xUnit，61/61 通过）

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
| 检验单查询：物料/供应商筛选 + 无匹配 + 分页（PageSize=2→Items=2/Total=3/TotalPages=2）                                                                                           | P2-1 四维筛选 + 手写分页          |
| 存草稿：含 1 件不合格视觉件 → 200 + Status=Draft；库内 ItemResult=Pending、PassFail=Fail 保留、不判定                                                                              | P2-2 draft 端点             |
| 报告：提交 Reject 单 → Post/Get 均返回 Disposition=Reject、ItemCount=1、FailItemCount=1、Items[0].FailCount=1；Get(99999)→404                                             | P2-3 报告端点                 |
| 草稿续录详情：Draft 单（视觉 Fail + 尺寸 2 件超差）→ GetById 还原 MaterialCode/SampleMode/2 项，dim.Pieces=2 且 PieceNo=2 的 MeasureValue=51.00、视觉 PassFail=Fail；GetById(99999)→404 | P3-① 详情回填                 |
| 草稿删除：Draft → Delete 200 → GetById 404；重提同 DTO 后 Delete 返回 409（已提交不可删）                                                                                        | P3-① 删除草稿                 |
| 报告推送：提交 Reject 单 → Send 返回 SentAt 非空、Channel=Screen、Report.Disposition=Reject；Send(99999)→404                                                                | P3-② 报告推送（FR-08）          |

### 端到端冒烟（真实宿主 + SQLite，7 项全通）

| #  | 请求                                                            | 期望           | 实测                                             |
| -- | ------------------------------------------------------------- | ------------ | ---------------------------------------------- |
| 1  | `GET /api/inspect-plan`（缺参）                                   | 400          | ✅ `{"code":400,...}`                           |
| 2  | `GET /api/inspect-plan?material=NOTEXIST`                     | 404          | ✅ `{"code":404,...}`                           |
| 3  | `POST /api/inspection-order`                                  | 200 + Reject | ✅ `disposition:"Reject"`、`hasKeyItemFail:true` |
| 4  | `POST /api/receipt`（物料无方案）                                    | 400 业务提示     | ✅ 业务文案，无堆栈                                     |
| 5  | `POST /api/inspection-order`（重复 RC 行）                         | 409          | ✅ 含已存在单号提示                                     |
| 6  | `POST /api/receipt`（首次）                                       | 200 + 单号     | ✅ `IQC-20260808-003`                           |
| 7  | `POST /api/receipt`（重放）                                       | 200 + 幂等     | ✅ `isDuplicate:true`                           |
| 8  | `POST /api/inspection-order/{id}/disposition`（让步接收未填批准人）      | 400          | ✅ 必填校验                                         |
| 9  | `POST /api/inspection-order/{id}/disposition`（让步+批准人）         | 200 + 锁定     | ✅ `IsLocked:true`、`Disposition:Concession`     |
| 10 | `POST /api/inspection-order/{id}/disposition`（已锁定再处置 / 拒收改接收） | 409          | ✅ 不可覆盖                                         |

落库核验：单号规则 `IQC-yyyyMMdd-NNN` 正确、逐件网格件数与 `ValueType` 正确、`None` 哨兵按预期写入、超差项 `ItemResult=Fail` 且整批 `Reject`。

---


## 9. 下一步

1. ~~**查询类接口**：`GET /api/inspection-order`（列表 + 详情），供检验记录查询页与录入页回填。~~ ✅ **已实施（P2-1）**：列表查询 + 四维筛选 + 分页，前端 `InspectionHistory.vue` 已接入。
2. ~~**Cube 后台基础数据**：`EntityController<T>` 驱动物料/供应商/检验项字典/方案维护 + `ConfigController<T>` 系统参数（未录默认判定、抽样上限），替代当前手工播种。~~ ✅ **已实施（P3-③）**：新增 `Controllers/Basics/` 下 6 个 `EntityController<T>` 子类（`Material`/`Supplier`/`InspectItemDict`/`InspectPlan`/`InspectPlanItem`/`SysParam`），经 `UseCube()` 自动挂后台菜单，中文 `[DisplayName]` 标注，提供 CRUD 维护页。
3. ~~**报告接口**：`POST /api/report`、`POST /api/report/send`（FR-08）。~~ ✅ **已实施（P2-3 + P3-②）**：`POST /api/report` + `GET /api/report/{orderId}` 生成/获取结构化报告（不持久化），前端 `ReportView.vue` 已接入；`POST /api/report/send`（FR-08）推送动作已新增（返回渠道/接收人回执，不持久化），`ReportView.vue` 已加「发送报告」按钮。
4. ~~**草稿续录/提交链路**：当前 `draft` 仅落库，`InspectionEntry.vue` 尚未提供「载入草稿继续录入」回填入口（待 P3 或录入页增强）。~~ ✅ **已实施（P3-①）**：新增 `GET /api/inspection-order/{id}`（反向重建 SubmitDto）+ `DELETE /api/inspection-order/{id}`（仅草稿可删，已提交/处置 409）；前端 `InspectionHistory.vue` 加「续录」按钮、`InspectionEntry.vue` 挂载时按 `route.query.draftId` 回填网格、`submit()` 先删旧草稿再落新单。
5. ~~**认证与权限**：当前 API 未鉴权。~~ ✅ **已实施（2026-11-16）**：Cube 内置 Membership + 自定义角色策略，详见 §11。
6. ~~**提交锁定与审核流**：FR-06/FR-07 特采/让步流程编排。~~ ✅ **已实施（P1-3）**：`POST /api/inspection-order/{id}/disposition` 独立审核端点，处置三态 + 批准人 + 锁定，前端三态流程已接入。

---


## 10. Cube 后台基础数据维护（P3-③）

`Program.cs` 已 `builder.Services.AddCube()` + `app.UseCube(env)`，NewLife.Cube 会为**每个 `[BindTable]` 实体自动生成约定路由的 CRUD 页**。本步在此基础上新增 6 个显式 `EntityController<T>` 子类（`NewLife.IQC.Web/Controllers/Basics/`），以获得**可中文标注、可覆写、可加权限**的维护页，而非依赖纯约定。

| 控制器                         | 实体                | 后台菜单名（[DisplayName]） |
| --------------------------- | ----------------- | -------------------- |
| `MaterialController`        | `Material`        | 物料主数据                |
| `SupplierController`        | `Supplier`        | 供应商主数据               |
| `InspectItemDictController` | `InspectItemDict` | 检验项目字典               |
| `InspectPlanController`     | `InspectPlan`     | 检验方案                 |
| `InspectPlanItemController` | `InspectPlanItem` | 检验方案明细               |
| `SysParamController`        | `SysParam`        | 系统参数                 |

- 基类 `NewLife.Cube.EntityController<TEntity>`（`NewLife.Cube` 6.16.2026.1030），`[DisplayName]` 驱动菜单 label。
- `AddCube()` 已自动把这些控制器挂入后台菜单（无需手写 `Area`）。
- 未写种子/Init 代码：基础数据由上述维护页人工录入，替代原「手工播种」设想。
- 后续增强：在基控制器上加权限过滤（对应《01》权限矩阵）、系统参数（未录默认判定、抽样上限）从 `SysParam` 读取。


---

## 11. 认证与权限（2026-11-16 · Cube 内置 Membership）

用户已确认两项决策：**认证走 Cube 内置 Membership**；**供应商数据隔离本期一起做**。
供应商账号与 SupplierCode 的绑定采用 **Cube 用户部门名（User.DepartmentName = SupplierCode）**，不新增映射表。

### 11.1 认证链路（均来自 Cube 6.16 XML 注释 + 官方源码查证）

| 环节 | 实际契约 | 落地位置 |
|---|---|---|
| 登录 | `POST /Auth/Login`，响应 `{code:0,data:{access_token,refresh_token}}`（**snake_case**） | Cube `AuthController`，前端 `api/auth.ts` |
| 当前用户 | `GET /Auth/Info`，响应 `data.roleNames`（**逗号分隔字符串**）、`data.roleName`、`data.displayName` | 前端 `fetchAuthInfo()` 兼容数组/字符串两种形态 |
| 令牌传递 | `Authorization: Bearer <access_token>`；`ManagerProviderHelper.TryLogin` 优先 Header，Cookie 为回退（`CubeSetting.TokenCookie=true` 才写） | 前端 `api/http.ts` 请求拦截器 |
| 登录认证 | 6 个 API 控制器类标 `[EntityAuthorize]`（无参 = 只需登录，不查菜单）+ `[Menu(0,false)]` 隐藏自动创建的菜单 | `Controllers/Api/*.cs` |
| 业务权限 | action 标 `[IqcPermission(IqcPermission.X)]`，`IAuthorizationFilter` 复用 `ManagerProviderHelper.TryLogin` 取用户，再按角色名映射 | `Filters/IqcPermissionAttribute.cs`、`Security/IqcAccessPolicy.cs` |

> **为何不直接用 `EntityAuthorize(PermissionFlags)`**：Cube 6.16 的 `PermissionFlags` 仅 `None/Detail/Insert/Update/Delete/All` 五个粗粒度位，无法区分「提交」与「审核」、「查看报告」与「发送报告」。带权限位的 `EntityAuthorize` 还要求菜单存在，否则拒绝（源码 `AuthorizeCore`）。因此采用「Cube 负责认证 + 自定义策略负责业务权限」的混合方案。

### 11.2 角色权限矩阵

| 权限点 | 管理员 | 主管 | QE | 检验员 | 供应商 |
|---|---|---|---|---|---|
| `CreateOrder` 建单 | ✅ | ✅ | — | ✅ | — |
| `EnterResult` 录入/草稿 | ✅ | ✅ | — | ✅ | — |
| `SubmitOrder` 提交 | ✅ | ✅ | — | ✅ | — |
| `ReviewDisposition` 审核处置 | ✅ | ✅ | ✅ | — | — |
| `ConfigurePlan` 方案配置 | ✅ | ✅ | ✅ | — | — |
| `SystemAdmin` 系统管理 | ✅ | — | — | — | — |
| `ViewReport` 内部报告 | ✅ | ✅ | ✅ | ✅ | — |
| `ViewSupplierReport` 供应商报告 | ✅ | ✅ | ✅ | — | ✅ |
| `SendReport` 发送报告 | ✅ | ✅ | ✅ | — | — |

角色名兼容中英文（如 `管理员`/`Admin`、`检验员`/`Inspector`、`供应商`/`Supplier`）；管理员恒有全权限。角色由 Cube 后台维护，`IqcAccessPolicy` 只做映射，不自建角色表。

### 11.3 供应商数据隔离

- 端点：`GET /api/report/supplier`（供应商角色无参调用；内部角色须带 `?supplierCode=xxx` 代查）。
- 供应商账号从 `User.DepartmentName` 取 SupplierCode；未绑定部门返回 403。
- 查询复用生成实体的 `FindAllBySupplierCode`（精确匹配，非 `Search` 的 `Contains`，避免 `SUP01` 看到 `SUP011`）。
- 响应 DTO 仅含 PO 号 / 行号 / 物料 / 报告份数 / 最近结论 / 报告编号+结论+提交时间；**不含 SequenceNo、检验项、逐件记录、FailCount、关键项与内部判定字段**（单测用反射断言字段不存在）。
- 供应商角色对内部报告、建单、录入、审核等端点无权限（403），前端路由守卫同步限制页面访问。

### 11.4 前端接入

| 文件 | 变更 |
|---|---|
| `src/api/auth.ts` | `/Auth/*` 独立实例；兼容 `access_token`/`accessToken`、`roleNames`/`roles`；Bearer 拦截器 |
| `src/stores/auth.ts` | Pinia：`token/user/roles/isAdmin/isSupplier`，登录/信息/登出 |
| `src/api/http.ts` | 请求注入 Bearer；401 清凭证并跳 `#/login` |
| `src/router/index.ts` | 新增 `/login`、`/supplier-report` 与角色守卫 |
| `src/views/LoginView.vue` | 登录表单 |
| `src/views/SupplierReportView.vue` | 供应商 PO Line 报告只读页 |
| `src/App.vue` | 按角色显示菜单 + 当前用户/退出 |
| `vite.config.ts` | 新增 `/Auth` 代理到后端宿主 |

### 11.5 验证结果

- `dotnet build` 0 警告 0 错误；`dotnet test` **61/61**（含角色映射、供应商隔离与 MSSQL 配置契约）。
- 前端 `vue-tsc --noEmit` 0 error；`vite build` 成功。
- 真实宿主冒烟：未登录 `GET /api/materials` → **401** `{"code":401,...}`；`POST /Auth/Login` → 200 + `access_token`；Bearer 携带后 `/api/materials` → **200**；`/api/report/supplier?supplierCode=NONE` → 200 空列表；`GET /Auth/Info` → 200 且 `roleNames="管理员"`。

---


*文档 08 v1.7 结束。API 层已落地，61 项单测 + 端到端冒烟全绿；判定仍以 `InspectionJudger` 为单一事实源，Controller 保持薄层。P0-1/P0-2 已修复，P1-1（GET /api/materials）、P1-2（缺陷照片上传/取图）、P1-3（处置/审核端点 FR-06/FR-07）、P2-1（检验单查询）、P2-2（存草稿）、P2-3（检验报告）、P3-①（草稿续录详情/删除）、P3-②（报告推送 send，FR-08）、P3-③（Cube 基础数据 6 个 EntityController）、认证与权限/供应商报告隔离均已新增并前端接入，详见《09》。*
