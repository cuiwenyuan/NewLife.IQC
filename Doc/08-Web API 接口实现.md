# 08 · Web API 接口实现（Controller Layer）

> 版本：v2.1 ｜ 状态：已落地（代码 + 单测 **138** 项全绿 + 端到端冒烟通过）｜ 日期：2026-11-17（续：P0-1/P0-2 已修复；P1-1 物料、P1-2 缺陷照片、P1-3 处置/审核端点、P2 查询/草稿/报告已实施并前端接入；P3 草稿续录详情/删除 + 报告推送 send + Cube 基础数据维护已实施；认证与权限、供应商 PO Line 报告隔离已实施；**A1～A5 外部接口批次已闭环**；**B1 接口日志与手工重放已落地**；**B2 报告 Excel/PDF 导出已落地**；**B3 报告发送 + SendLog 已落地**）  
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
| `/api/report/send`                       | POST     | `ReportController`          | 发送检验报告（FR-08，B3：两段式预检→确认，落 `SendLog`，渠道可插拔）                     |
| `/api/receipt`                           | POST     | `ReceiptController`         | 推送收货单，自动生成检验单与逐件网格                                            |
| `/api/report/supplier`                   | GET      | `ReportController`          | 供应商只读报告（按 SupplierCode 精确隔离，PO Line 层级，不含 Sequence/逐件/内部判定）             |
| `/api/integrations/suppliers`            | POST     | `IntegrationController`     | 外部接口：供应商主数据批量 Upsert（FR-09 API-02，A2）                              |
| `/api/integrations/materials`            | POST     | `IntegrationController`     | 外部接口：物料主数据批量 Upsert（FR-09 API-03，A3）                               |
| `/api/integrations/results`              | GET      | `IntegrationController`     | 外部接口：检验结果查询（FR-09 API-04，A4；至少一个过滤条件 + 分页上限 200）                |
| `/api/integrations/receipts/cancel`      | POST     | `IntegrationController`     | 外部接口：收货单取消（FR-09 API-05，A5；整单作废 + 幂等）                             |
| `/api/inspection-order/{id}/recheck`     | POST     | `InspectionOrderController` | 复检单生成（§4.3，A5；`InspectCount+1`、`OriginalOrderNo` 指回原单）             |
| `/api/integration-log`                   | GET      | `IntegrationLogController`  | 接口日志分页查询（FR-09-02，B1；时间窗口默认 7 天、上限 90 天）                      |
| `/api/integration-log/{id}`              | GET      | `IntegrationLogController`  | 日志详情 + 重放链（B1）                                              |
| `/api/integration-log/{id}/replay`       | POST     | `IntegrationLogController`  | 手工重放（B1；允许重放已成功调用，写新日志并挂 `SourceLogId`）                     |
| `/api/report/{orderId}/export`           | GET      | `ReportController`          | 导出单份报告文件（B2；`format=xlsx\|pdf`、`lang=zh-CN\|en-US`）              |
| `/api/report/export`                     | POST     | `ReportController`          | 批量导出为 zip（B2；单次上限 50 份，脏单号跳过不整体失败）                          |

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
5. 返回 `RecheckResultDto`（`OrderID` / `OrderNo` / `InspectCount` / `OriginalOrderNo`）。

> `OriginalOrderNo` 是 A5 新增字段（`Model.xml` → `xcode Model.xml` 重新生成）。XCode 重新生成会保留 `.Biz.cs` 手写方法，勿手改生成文件。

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
- **允许重放已成功的调用**（2026-11-16 决策）：每次重放新增一条 `IsReplay=1` + `SourceLogId=源ID` 的日志，形成重放链；重复重放同一源单会留下多条记录。
- 每次重放都会调用 `log.Insert()`；若原请求是 GET，则复用 `RequestPath` 上的查询串重新解析。
- 返回 409 的两种情形：该路径不支持重放（400）；非查询类端点缺少完整 `ReplayPayload`（409「无法重放」）。
- 取消类重放若目标收货单已消失 → `success=false` + `statusCode=404`（HTTP 仍 200，因为重放动作本身执行成功）。

### 2.4 报告导出（B2，2026-11-17）

#### 端点

| 端点 | 说明 |
|---|---|
| `GET /api/report/{orderId}/export?format=xlsx\|pdf&lang=zh-CN\|en-US` | 单份导出，`Content-Disposition` 带 `{OrderNo}.{ext}` |
| `POST /api/report/export` body `{ orderIDs, format, language }` | 批量导出为 zip，文件名 `IQC-Reports-yyyyMMddHHmmss.zip` |

权限统一 `[IqcPermission(ViewReport)]`，与结构化报告同源同权限；数据来源同为 `BuildReport`，避免"屏幕看到的"与"导出的"出现两套口径。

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

#### 多语言

`ReportText` 用静态字典（`zh-CN` / `en-US`）而非 `.resx`：同一进程内要按请求切换语言，字典最直接；未知键返回键名本身，便于发现漏配。冒号也随语言切换（中文全角「：」/ 英文半角「: 」）。

#### 校验状态

- Excel：`PK` 魔数 + 用 ClosedXML 反向打开断言单元格文本（含单号、项目名、结论）。
- PDF：`%PDF` 魔数 + 尾部 `%%EOF`；另用 PyMuPDF 提取文本与渲染图片做人工比对（中英文各一版），确认无溢出/断词。
- 批量：zip 条目数正确、重名自动加 `(2)` 序号、不存在的单号跳过。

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

## 4.5 POST /api/report/send（发送检验报告，FR-08，P3-② → B3 重构）

**两段式发送**：第一次不带 `Confirmed`（或 false）调用只做**预检**——解析收件人、算出主题、回预览，**不投递、不写日志**；
前端把预览摊给用户看（收件人 + 渠道 + 主题），用户确认后再带 `confirmed:true` 调一次，此时才投递并落 `SendLog`。

这样「点一下就发给供应商」这种不可撤回的动作被彻底挡住，且预检是零副作用的（取消即完全无事发生）。

### 请求体 `ReportSendRequestDto`

```json
{ "orderID": 5, "channel": "Screen", "confirmed": false, "language": "zh-CN" }
```

| 字段 | 说明 |
|---|---|
| `orderID` | 必填，`<=0` → 400 |
| `receiver` | 显式收件人（可选）。留空自动取供应商主联系人；多个以 `;` `,` `；` `，` 分隔，含 `@` 视为邮箱，否则按姓名匹配 `SupplierContact` |
| `channel` | 渠道，空 = `Screen`。大小写不敏感，未知渠道 400 并列出可用渠道 |
| `confirmed` | **是否已二次确认**。false/缺省 = 只预检 |
| `language` | 主题与正文语言：`zh-CN`（默认）/ `en-US` |

### 处理（`ReportSendService.Send`）

1. 归一化渠道 → 取 `IReportChannel` 实现；未注册渠道抛 `IqcBusinessException` → 400。
2. **解析收件人**：
   - 显式 `receiver` 优先；
   - 否则取该供应商 `IsPrimary=true` 且邮箱非空的联系人（可多条）；
   - 无主联系人 → 按 ID 升序取第一条有邮箱的（**不群发整个通讯录**）；
   - 全部无邮箱 → 仍返回一个联系人，好让提示是「某某未填写邮箱」而不是含糊的「无联系人」。
   - 读联系人前 `SupplierContact.Meta.Cache.Clear(null, true)`：收件人是「马上就要发出去」的数据，缓存分钟级延迟会让人以为系统坏了。
3. `confirmed=false` → 直接返回 `needsConfirm=true` 的预览，**不投递、不写库**。
4. `confirmed=true` → 渠道投递：异常一律吞掉转 `Fail`（不允许把发送请求打成 500），随后写一条 `SendLog`。
5. 附件**延迟渲染**：只有 `IReportChannel.RequiresAttachment` 为 true 的渠道才会调 `AttachmentFactory` 生成 PDF，`Screen` 渠道零渲染开销。

### 响应（200，`ReportSendResultDto`）

```json
{ "orderID": 5, "orderNo": "IQC-20260808-005", "sentAt": "2026-11-17T07:41:55",
  "receiver": "张经理", "channel": "Screen",
  "subject": "[IQC] 进货检验报告 IQC-20260808-005 SMOKE-M-01",
  "message": "已发送（渠道 Screen）至 1 位联系人：张经理",
  "needsConfirm": false, "canSend": true, "success": true,
  "recipients": [{ "name": "张经理", "email": "zhang@smoke.com", "isPrimary": true }],
  "logID": 1, "status": "Success",
  "report": { "orderID": 5, "disposition": "Reject", "itemCount": 1 } }
```

### 状态码

| 码 | 场景 |
|---|---|
| 200 | 预检结果（`needsConfirm=true`）或发送回执 |
| 400 | `OrderID<=0` / 渠道不支持 / **已确认但收件人解析不出来** |
| 404 | 检验单不存在 |

### 渠道扩展（Q10 已答复：Screen 先行 + 可插拔）

`IReportChannel` 只有三样东西：`Name`、`RequiresAttachment`、`Dispatch(context)`。接 SMTP / 企微 / 钉钉时：

```csharp
public class SmtpReportChannel : IReportChannel
{
    public String Name => "Email";
    public Boolean RequiresAttachment => true;   // 需要 PDF，服务层会自动调 AttachmentFactory
    public ReportDeliveryResult Dispatch(ReportDeliveryContext ctx) { /* 发信，失败返回 Success=false */ }
}
// 注册：new ReportSendService(new IReportChannel[] { new ScreenReportChannel(), new SmtpReportChannel() })
```

业务编排（收件人解析、二次确认、日志留痕）完全不用动。

### 发送日志 `SendLog`（B3 重建为 11 列）

| 列 | 说明 |
|---|---|
| `OrderID` / `OrderNo` | 关联检验单 |
| `Channel` | Screen / Email / Print |
| `Receiver` | 联系人姓名（多个以 `;` 分隔） |
| `RecipientEmail` | 邮箱（多个以 `;` 分隔） |
| `Subject` | 主题 |
| `Sender` | 操作人（取 Cube 登录态；取不到则 null，不阻断发送） |
| `SendTime` | 发送时间 |
| `Status` | Success / Fail（**失败也落**，便于排查重发） |
| `Message` | 结果说明 / 失败原因（截断到 500 字符，防列溢出打断日志写入） |

> **每次发送一条日志**：同一单发两次会有两条（各自留痕），与 B1 的重放链同理，不做「更新同一条」。
> **历史列残留**：`SendLog` 原 `ReportID` 列已从 `Model.xml` 移除，MSSQL 中该列仍在（无数据），可择机 `ALTER TABLE SendLog DROP COLUMN ReportID`；XCode 不会自动删列。

> 前端用途：`ReportView.vue`「发送给供应商」→ `previewReportSend()` 拿收件人 → `ElMessageBox` 二次确认（用 VNode 渲染，避免拼 HTML 的注入风险）→ `sendReport({ confirmed:true })` → 成功后在卡片顶部显示发送横幅（渠道 / 收件人 / 日志号 / 时间）。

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


### 单元/集成测试（xUnit，**138/138** 通过）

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
| 外部接口认证 9 项：合法凭证 / 错误 Token / 未登记 appId / IP 不命中 / CIDR 命中 / 关闭 IP 校验 / 通配符 / 配置禁用 / 缺请求头                                               | A1 `ExternalApiAuthenticator` |
| 主数据同步 6 项：供应商与物料 Upsert 幂等、联系人与本地质量字段不被覆盖、事务提交可见、缺自然键跳过                                                                    | A2/A3 `MasterDataSyncService` |
| 对外结果查询 3 项：按 PO 行精确命中、单号精确不误命中、分页总数正确                                                                                              | A4 `SearchForIntegration`     |
| 收货单取消 2 项：关联检验单全部置 `Voided`、重复调用幂等（第二次 affected=0）                                                                                     | A5 `VoidByRCNumber`           |
| 复检 3 项：生成 `InspectCount+1` 且逐件网格重置、未完成单拒绝复检、已作废单拒绝复检                                                                                 | A5 `RecheckService`           |
| 接口日志写入 5 项：成功落库（路径/账号/状态码/完整入参）、400 记 Fail、异常记 500、非外部路径不写、GET 不存入参                                        | B1 `ApiLogFilter`             |
| 接口日志查询 3 项：结果与路径过滤 + 分页、区间超 90 天拒绝、分页返回 `CanReplay`                                                                     | B1 `ApiLog.SearchPaged`       |
| 重放 8 项：供应商同步重放写链、重复重放两条链、缺入参 409、未知路径 400、收货单不存在 404、结果查询复用查询串、日志不存在 404、路径/查询串解析                  | B1 `IntegrationReplayService` |
| 报告导出 23 项：Excel 合法性/中英表头、PDF 合法性/60 项跨页、字体解析、ZIP 重名、格式与语言解析、公差文本 4 例、单份与批量端点 7 例                          | B2 `Reporting/*`              |
| 报告发送 29 项：收件人解析 7（主联系人优先/无主取最早/无联系人/显式邮箱/显式姓名命中与未命中/多收件人去重）、二次确认与日志 4、渠道 7（默认/大小写/未知/投递失败/抛异常/附件按需与跳过）、通知内容 3、端点 6 | B3 `ReportSendService`        |

> 测试总数演进：47（含 P3 三项）→ 56（A1 认证 9 项）→ 62（A2/A3 同步 6 项）→ 70（A4/A5 共 8 项）→ 86（B1 接口日志与重放 16 项）→ 109（B2 报告导出 23 项）→ **138**（B3 报告发送 29 项）。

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
| 2 | `POST /api/integrations/materials` | 200 | ✅ `{"inserted":1,...}`，日志 `ReplayPayload` 106 字节 |
| 3 | `GET /api/integrations/results`（无条件） | 400 | ✅ 日志 `Result=Fail`、`StatusCode=400`、无入参 |
| 4 | `POST /api/integrations/receipts/cancel`（不存在 RC） | 404 | ✅ 日志 `Result=Fail`、`StatusCode=404` |
| 5 | `GET /api/integration-log`（未登录） | 401 | ✅ `HTTP 401` |
| 6 | `GET /api/integration-log?pageSize=5`（admin） | 200 + 5 条 | ✅ `total:5`，字段齐备（`callerIp=127.0.0.1`、`canReplay=true`） |
| 7 | `GET /api/integration-log/1` | 200 + 空重放链 | ✅ `replays:[]` |
| 8 | `POST /api/integration-log/1/replay`（首次） | 200 + 新日志 | ✅ `newLogId:6`、`供应商同步完成：新增 0，更新 1，跳过 0` |
| 9 | 同一日志再重放一次 | 200 + 第二条链 | ✅ `newLogId:7`，详情 `replays` 变 2 条、`operator=admin` |
| 10 | `POST /api/integration-log/5/replay`（取消不存在 RC） | 200 + `success:false` | ✅ `statusCode:404`、新日志 `Result=Fail` |
| 11 | `POST /api/integration-log/999999/replay` | 404 | ✅ `HTTP 404` |

落库核验（SQL 直查 `ApiLog`）：原始调用 `IsReplay=0 / SourceLogId=0 / Operator=null`；重放行 `IsReplay=1 / SourceLogId=源ID / Operator=admin`，`Insert` 语句中 `ReplayPayload` 原文完整。

### B2 报告导出冒烟（真实宿主 + SQL Server，2026-11-17）

| # | 请求 | 期望 | 实测 |
|---|---|---|---|
| 1 | `GET /api/report/1/export?format=xlsx` | 200 + xlsx | ✅ 7,956 B，`PK` 魔数，`filename=IQC-SMOKE-B2-1.xlsx` |
| 2 | `GET /api/report/1/export?format=pdf` | 200 + PDF | ✅ 61 KB（含字体子集），`%PDF-` |
| 3 | 同上 `lang=en-US` | 200 + 英文版 | ✅ 50 KB，抬头 `Order No.:`、表头 `Description / Specification / Sampled` |
| 4 | `format=docx` | 400 | ✅ `{"code":400,"message":"format 仅支持 xlsx 或 pdf"}` |
| 5 | 不存在的单号 | 404 | ✅ `HTTP 404` |
| 6 | `POST /api/report/export` body `{orderIDs:[1,999999],format:"pdf"}` | 200 + zip（1 条） | ✅ `IQC-Reports-20261117072328.zip`，含 `IQC-SMOKE-B2-1.pdf`，脏 ID 被跳过 |
| 7 | PDF 渲染比对（PyMuPDF 出图） | 无溢出 | ✅ 中英文各一版人工核对，表头/抬头/页码/签核区均正常 |

> 冒烟期间修掉三处排版缺陷：英文抬头标签压值、`Sampled` 与 `Inspection Item` 断词、表头单行溢出。均为实测发现，非推测。

### B3 报告发送冒烟（真实宿主 + SQL Server，2026-11-17）

| # | 请求 | 期望 | 实测 |
|---|---|---|---|
| 1 | `POST /api/report/send` `{orderID:1}`（无联系人） | 200 预检 + 拦截提示 | ✅ `needsConfirm:true, canSend:false`，文案「供应商 SMOKE-B1-01 未维护联系人…」，`SendLog` 仍 0 条 |
| 2 | SQL 直插联系人（`张经理 / zhang@smoke.com / IsPrimary=1`） | — | ✅ 插入成功；**首次预检仍读不到**（命中实体缓存）→ 已改为发送前清缓存 |
| 3 | 再次预检 | 200 + 收件人 | ✅ `canSend:true`、`recipients:[{name:张经理, email:zhang@smoke.com, isPrimary:true}]`，`logID:0` |
| 4 | `{orderID:1, confirmed:true}` | 200 + 落日志 | ✅ `success:true, status:Success, logID:1, receiver:张经理`，`subject:"[IQC] 进货检验报告 IQC-SMOKE-B2-1 SMOKE-M-01"` |
| 5 | 同单再确认一次 | 200 + 第二条日志 | ✅ `logID:2` |
| 6 | `{channel:"Email"}` | 400 | ✅ `不支持的发送渠道「Email」，当前可用：Screen` |
| 7 | `{orderID:999999, confirmed:true}` | 404 | ✅ `HTTP 404` |
| 8 | 后台路由注册校验 | 与既有基础数据一致 | ✅ `/api/Basics/SupplierContact` → 403（已注册），`/api/Basics/NoSuchThing` → 404（对照） |
| 9 | SQL 核验 `SendLog` | 字段完整 | ✅ 2 行；`OrderID/OrderNo/Channel/Receiver/RecipientEmail/Sender=admin/Status=Success/Message` 均正确，`SendTime` 为发送时刻 |

> 列结构核验（`INFORMATION_SCHEMA.COLUMNS`）：新增 `OrderNo(50)/Channel(20)/Receiver(200)/RecipientEmail(300→原 100)/Message(500)` 全部到位，宿主首启自动 `ALTER TABLE`。
> **`ReportID` 为历史列残留**（`Model.xml` 已移除、库中无数据），可由 DBA 择机 `ALTER TABLE SendLog DROP COLUMN ReportID`；XCode 只增列不删列。
> 冒烟暴露的真实缺陷：**实体缓存让「刚维护的联系人发不出去」**（第 2 步）。修复为发送前 `Meta.Cache.Clear(null, true)`，并在第 3 步复验通过。

---


## 9. 下一步

1. ~~**查询类接口**：`GET /api/inspection-order`（列表 + 详情），供检验记录查询页与录入页回填。~~ ✅ **已实施（P2-1）**：列表查询 + 四维筛选 + 分页，前端 `InspectionHistory.vue` 已接入。
2. ~~**Cube 后台基础数据**：`EntityController<T>` 驱动物料/供应商/检验项字典/方案维护 + `ConfigController<T>` 系统参数（未录默认判定、抽样上限），替代当前手工播种。~~ ✅ **已实施（P3-③，2026-11-17 修正）**：`Areas/Basics/Controllers/` 下 7 个 `EntityController<T>` 子类（`Material`/`Supplier`/`SupplierContact`/`InspectItemDict`/`InspectPlan`/`InspectPlanItem`/`SysParam`），打 `[BasicsArea]` 后由 Cube 自动建菜单（根 `Basics` + 7 子项），中文 `[DisplayName]` 标注，提供 CRUD 维护页；命名空间与特性约束见 §10.2。
3. ~~**报告接口**：`POST /api/report`、`POST /api/report/send`（FR-08）。~~ ✅ **已实施（P2-3 + P3-②）**：`POST /api/report` + `GET /api/report/{orderId}` 生成/获取结构化报告（不持久化），前端 `ReportView.vue` 已接入；`POST /api/report/send`（FR-08）已按 B3 重构为两段式（预检 → 二次确认）+ `SendLog` 留痕 + 渠道可插拔，`ReportView.vue` 已加「发送给供应商」按钮与确认弹窗。
4. ~~**草稿续录/提交链路**：当前 `draft` 仅落库，`InspectionEntry.vue` 尚未提供「载入草稿继续录入」回填入口（待 P3 或录入页增强）。~~ ✅ **已实施（P3-①）**：新增 `GET /api/inspection-order/{id}`（反向重建 SubmitDto）+ `DELETE /api/inspection-order/{id}`（仅草稿可删，已提交/处置 409）；前端 `InspectionHistory.vue` 加「续录」按钮、`InspectionEntry.vue` 挂载时按 `route.query.draftId` 回填网格、`submit()` 先删旧草稿再落新单。
5. ~~**认证与权限**：当前 API 未鉴权。~~ ✅ **已实施（2026-11-16）**：Cube 内置 Membership + 自定义角色策略，详见 §11。
6. ~~**提交锁定与审核流**：FR-06/FR-07 特采/让步流程编排。~~ ✅ **已实施（P1-3）**：`POST /api/inspection-order/{id}/disposition` 独立审核端点，处置三态 + 批准人 + 锁定，前端三态流程已接入。

---


## 10. Cube 后台基础数据维护（P3-③）

`Program.cs` 已 `builder.Services.AddCube()` + `app.UseCube(env)`，NewLife.Cube 会为**每个 `[BindTable]` 实体自动生成约定路由的 CRUD 页**。本步在此基础上新增 7 个显式 `EntityController<T>` 子类（`NewLife.IQC.Web/Areas/Basics/Controllers/`），以获得**可中文标注、可覆写、可加权限**的维护页，而非依赖纯约定。

| 控制器                         | 实体                | 后台菜单名（[DisplayName]） |
| --------------------------- | ----------------- | -------------------- |
| `MaterialController`        | `Material`        | 物料主数据                |
| `SupplierController`        | `Supplier`        | 供应商主数据               |
| `InspectItemDictController` | `InspectItemDict` | 检验项目字典               |
| `InspectPlanController`     | `InspectPlan`     | 检验方案                 |
| `InspectPlanItemController` | `InspectPlanItem` | 检验方案明细               |
| `SysParamController`        | `SysParam`        | 系统参数                 |
| `SupplierContactController` | `SupplierContact` | 供应商联系人（B3 新增，报告发送收件人来源） |

- 基类 `NewLife.Cube.EntityController<TEntity>`（`NewLife.Cube` 6.16.2026.1030），`[DisplayName]` 驱动菜单 label。
- 未写种子/Init 代码：基础数据由上述维护页人工录入，替代原「手工播种」设想。
- 后续增强：在基控制器上加权限过滤（对应《01》权限矩阵）、系统参数（未录默认判定、抽样上限）从 `SysParam` 读取。

### 10.1 后台界面必须引 `NewLife.Cube.Vue`（2026-11-17）

Cube 6.16 起**核心包只提供 API**：`EntityController<T>` 的动作走特性路由 `api/[area]/[controller]`，**恒返回 JSON**（`{"page":{...},"code":0,"data":[...]}`），带 `Accept: text/html` 也一样。HTML 管理界面拆到独立皮肤包 `NewLife.Cube.Vue`（`1.0.2026.1030`），前端编译产物**编译时嵌入 DLL**（约 45MB），引用即生效，`UseCube()` 自动发现，**不需要改 `Program.cs`、不需要物理 wwwroot、不需要 npm 构建**。

```xml
<!-- 魔方后台的 Vue 前端皮肤：Cube 6.16 起核心包只提供 API，HTML 管理界面拆到独立皮肤包。
     前端编译产物以嵌入资源打在 DLL 内，引用即生效；不引用则 /、/Admin、/Login 一律 404。 -->
<PackageReference Include="NewLife.Cube.Vue" Version="1.0.2026.1030" />
```

启用后日志出现 `Enabled SPA skin: Vue3 + Element Plus (Vue)`，`GET /` 返回 200 `text/html`（title「魔方」）。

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
Insert Into Menu(...) Values('Material','物料主数据',...,47,'/Basics/Material',...)
...（7 个子菜单，ParentID=47）
```

菜单落库形态（`Menu` 表）：根节点 `Basics` / `/Basics` / `ParentID=0` / `Sort=55`（取 `[Menu(55, true, Icon="fa-database")]`），7 个控制器菜单 `ParentID=47`、`Url=/Basics/{Controller}`（`WebHelper.TrimApiPrefix` 去掉 `/api` 前缀）。首次扫描会提示「没有任何角色拥有菜单[Basics]的权限」，超级管理员不受影响；普通角色需在后台「系统管理 → 角色」里勾选该菜单。

**验证**（`admin/admin` 登录后带 Bearer）：`/api/Basics/SupplierContact`、`/api/Basics/Material`、`/api/Basics/SysParam` 均 200，`/api/Admin/Menu` 列表首项即 `/Basics`，SPA 路由 `/basics/material` 返回 200 `text/html`。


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

- `dotnet build` 0 警告 0 错误；`dotnet test` **138/138**（含角色映射、供应商隔离、MSSQL 配置契约、外部接口认证、主数据同步、对外结果查询与复检、接口日志写入与重放、报告导出、报告发送）。
- 前端 `vue-tsc --noEmit` 0 error；`vite build` 成功。
- 真实宿主冒烟：未登录 `GET /api/materials` → **401** `{"code":401,...}`；`POST /Auth/Login` → 200 + `access_token`；Bearer 携带后 `/api/materials` → **200**；`/api/report/supplier?supplierCode=NONE` → 200 空列表；`GET /Auth/Info` → 200 且 `roleNames="管理员"`。

---


*文档 08 v2.1 结束。API 层已落地，**138** 项单测 + 端到端冒烟全绿；判定仍以 `InspectionJudger` 为单一事实源，Controller 保持薄层。P0-1/P0-2 已修复，P1-1（GET /api/materials）、P1-2（缺陷照片上传/取图）、P1-3（处置/审核端点 FR-06/FR-07）、P2-1（检验单查询）、P2-2（存草稿）、P2-3（检验报告）、P3-①（草稿续录详情/删除）、P3-②（报告推送 send，FR-08）、P3-③（Cube 基础数据 7 个 EntityController）、认证与权限/供应商报告隔离、**A1～A5（外部接口认证 / 主数据同步 / 对外结果查询 / 收货单取消 / 复检单）**、**B1（接口日志写入 + 查询 + 手工重放）**、**B2（报告 Excel/PDF 导出 + 批量 ZIP + 双语模板）**、**B3（报告发送 SendLog + 二次确认 + 渠道可插拔）**均已新增并前端接入，详见《09》《12》。*
