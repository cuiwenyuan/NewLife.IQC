# 11 · 外部系统对接手册（ERP/OA → IQC 数据同步）

> 版本：v1.5 ｜ 日期：2026-12-08 ｜ 读者：ERP/OA 集成开发、NewLife.Agent 取数服务开发者
> 本版：**API-00 幂等键改为 `rcNumber`（主）+ `externalReceiptId`（辅）**；行号重复与唯一键冲突归一为 400，不再出现「撞唯一索引 → 500 → 整批同步中断」
> 要点：取数代理支持**三种数据独立时间范围**——`SyncAgent.config` 的 6 个按类型覆盖项（`Supplier/ItemMaster/Receipt` × `InitialBackfillDays/OverlapMinutes`），0 = 沿用全局，旧配置文件零变化（明细见 SyncAgent README）；API-03 物料含 `itemGroup`（仅落库展示）
> 关联：《01》FR-09 ·《04》接口契约 ·《06》§2.5（两种对接形态）· 契约评审文档（已归档）
> 代码基线：`POST /api/integrations/receipts`、`/suppliers`、`/item-masters`、`/receipts/cancel`、`GET /results`
> 取数代理实现：`src/NewLife.IQC.SyncAgent`（附录 A 的设计已落地，见该目录 README）

---

## 1. 本手册管什么

只讲一个方向：**外部系统主动调用 IQC**（推送模式）。

```
ERP / OA  ──HTTP POST──▶  IQC（落库、生成检验单）
                             │
ERP / OA  ◀──HTTP GET──────  IQC（查检验结果，只读）
```

- 反方向（IQC 去上游取数，拉取模式）不在本手册：见《06》§2.5，端点是 `/api/integrations/{receipts,suppliers,item-masters}/pull`。
- IQC **不会**把检验结果推回 ERP。要结果就调 API-04 主动查。
- 两条链路共用同一套落库逻辑，口径一致：推来的、拉来的、人工补的，行为不会有差异。

---

## 2. 五分钟跑通

以下命令在 Git Bash 下可直接执行，按「供应商 → 物料 → 收货单 → 查结果」顺序。

```bash
BASE=http://iqc-host:5000
APPId=erp
TOKEN=CHANGE_ME_EXTERNAL_API_TOKEN

# ① 供应商
curl -s -X POST "$BASE/api/integrations/suppliers" \
  -H "Content-Type: application/json" \
  -H "X-IQC-AppId: $APPId" -H "X-IQC-Token: $TOKEN" \
  -d '[{"supplierCode":"S001","name":"示例供应商","isActive":true}]'

# ② 物料
curl -s -X POST "$BASE/api/integrations/item-masters" \
  -H "Content-Type: application/json" \
  -H "X-IQC-AppId: $APPId" -H "X-IQC-Token: $TOKEN" \
  -d '[{"itemCode":"M001","itemName":"示例物料","specification":"φ10","unit":"pcs","isActive":true}]'

# ③ 收货单（会生成检验单；料号必须已在物料主数据里，否则 400。
#    没有可用检验方案不再报错——建空单，响应 noPlanWarnings 提示 QE 到录入页补方案）
curl -s -X POST "$BASE/api/integrations/receipts" \
  -H "Content-Type: application/json" \
  -H "X-IQC-AppId: $APPId" -H "X-IQC-Token: $TOKEN" \
  -d '{
        "rcNumber": "RC20261119001",
        "poNumber": "PO-2026-001",
        "supplierCode": "S001",
        "receivedQty": 100,
        "receiptDate": "2026-11-19T09:30:00",
        "externalReceiptId": "ERP-RCV-90001",
        "lines": [
          { "rcLineNo": 1, "poNumber": "PO-2026-001", "poLineNo": "10",
            "sequenceNo": 1, "itemCode": "M001", "orderQty": 100, "receivedQty": 100 }
        ]
      }'

# ④ 查结果（至少给一个条件）
curl -s "$BASE/api/integrations/results?rcNumber=RC20261119001" \
  -H "X-IQC-AppId: $APPId" -H "X-IQC-Token: $TOKEN"
```

第 ③ 步正常返回：

```json
{ "isDuplicate": false, "orderNos": ["IQC20261119001"] }
```

---

## 3. 认证与安全

### 3.1 凭证

| 项 | 位置 | 说明 |
| --- | --- | --- |
| `X-IQC-AppId` | 请求头 | 接口账号。由 IQC 侧在配置里登记 |
| `X-IQC-Token` | 请求头 | 与 appId 配对的共享密钥（明文比对，恒定时间比较） |

两个头都必须带，缺一直接 401。**不使用 Cookie / 会话**，也不走 Cube 登录态 —— 这条接口面与内部业务 API 完全隔离。

### 3.2 IP 白名单

```json
"Iqc": {
  "ExternalApi": {
    "Enabled": true,
    "RequireIpWhitelist": true,
    "AllowedIps": [ "192.0.2.15", "192.0.2.0/24" ],
    "Accounts": {
      "erp": "换成足够长的随机串",
      "oa":  "另一个随机串"
    }
  }
}
```

- `AllowedIps` 支持三种写法：精确 IPv4（`10.20.30.15`）、CIDR（`10.20.31.0/24`，**仅 IPv4**）、`*`（不限）。
- 数组为空表示不限制；`RequireIpWhitelist=false` 时跳过校验（仅限开发环境）。
- IQC 部署在反向代理/Nginx 之后时，必须在宿主启用 `ForwardedHeaders`，否则拿到的是代理 IP，白名单会误杀。

### 3.3 401 对照表

| 响应 message | 原因 |
| --- | --- |
| `外部接口认证未启用` | `Iqc:ExternalApi:Enabled=false` |
| `缺少 X-IQC-AppId 或 X-IQC-Token 请求头` | 头没带或为空 |
| `未登记的外部接口账号：xxx` | `Accounts` 里没有这个 appId |
| `Token 无效` | appId 对但 Token 不匹配 |
| `客户端 IP 不在白名单：x.x.x.x` | 来源 IP 未登记，或代理未透传真实 IP |

### 3.4 留痕

认证通过后，IQC 会把本次写入的审计身份改写成 `api:{appId}`（例如 `api:erp`），IP 按中间件归一化口径记录。所以后台看到的「创建人」会是接口账号，而不是某个人 —— 这是刻意设计，便于区分机器写入与人工录入。

所有外部端点都写接口日志（`ApiLog`）：路径、方法、调用方、请求体、响应状态、耗时，可在 Cube 后台「接口日志」里查，并支持手工重放。

---

## 4. 通用约定

| 项 | 约定 |
| --- | --- |
| BaseUrl | 现场部署地址，如 `http://iqc-host:5000`；生产建议走 HTTPS |
| 方法 | 同步类用 `POST`，查询用 `GET` |
| `Content-Type` | `application/json; charset=utf-8` |
| 编码 | UTF-8 |
| JSON 命名 | 请求**大小写不敏感**（`rcNumber` 与 `RCNumber` 等价）；响应统一 **camelCase** |
| 时间（请求） | 建议 `yyyy-MM-ddTHH:mm:ss`（`2026-11-19T09:30:00`），空格分隔也接受；不带时区按服务器本地时间解释 |
| 时间（响应） | `yyyy-MM-dd HH:mm:ss`（无 `T`、无时区）；**未赋值的日期表现为 `0001-01-01 00:00:00`，不是 `null`** |
| 数字 | 数量为 `int32`；不要传小数 |
| 响应体 | 成功返回业务对象；失败统一 `{"code":400,"message":"..."}` |
| 建议超时 | 30 秒（收货单批量大时 60 秒） |

### 4.1 状态码

| 状态码 | 含义 | 客户端动作 |
| --- | --- | --- |
| 200 | 成功 | 解析业务结果 |
| 400 | 参数/业务校验失败（如缺方案、RC 为空） | **不要重试**，修数据再发 |
| 401 | 认证失败 | 检查 appId/Token/IP，不重试 |
| 404 | 资源不存在（取消不存在的收货单） | 记录后跳过 |
| 408 / 429 | 请求超时 / 限流（临时链路故障） | 可退避后重试，**不要当数据错误丢弃单据** |
| 500 | 服务端异常 | 可重试，建议指数退避，最多 3 次 |

### 4.2 幂等与重试

| 端点 | 幂等键 | 重复调用的结果 |
| --- | --- | --- |
| 收货单推送 | **`rcNumber`（主）** + `externalReceiptId`（辅） | 返回 `isDuplicate=true`、`orderNos` 为空，不重复建单 |
| 供应商同步 | `supplierCode` | 已存在则更新，不新增 |
| 物料同步 | `itemCode` | 已存在则更新，不新增 |
| 收货单取消 | `rcNumber` | 已作废再取消仍是 200（幂等） |
| 结果查询 | — | 只读，无副作用 |

> **收货单的幂等键是 `rcNumber`**（2026-12-08 修正）。此前只认 `externalReceiptId`，一旦 ERP 侧该字段随推送批次变化（例如带上时间戳/批次号），同一张收货单就会被当成新单重建，撞上检验单唯一索引 `IU_IQC_InspectionOrder_RCNumber_RCLineNo_InspectCount` 并返回 **500**；SyncAgent 把 5xx 视为链路故障，于是整轮同步中断、水位不推进，下一轮再推同样的单再失败，表现为「每次同步都报服务器内部错误」。
>
> 现在：`rcNumber` 已存在 → 直接判幂等命中（200）；`externalReceiptId` 仅作为「RC 号被上游改号」时的兜底判重。**所以 `externalReceiptId` 可以不传，但建议传**（便于 ERP 侧对账），已经不再是幂等的唯一依据。

---

## 5. 端点总表

| 编号 | 方法 | 路径 | 用途 | 幂等 |
| --- | --- | --- | --- | --- |
| API-00 | POST | `/api/integrations/receipts` | 推送收货单，生成检验单 | `rcNumber` |
| API-02 | POST | `/api/integrations/suppliers` | 供应商主数据批量 Upsert | `supplierCode` |
| API-03 | POST | `/api/integrations/item-masters` | 物料主数据批量 Upsert | `itemCode` |
| API-04 | GET | `/api/integrations/results` | 查检验结果（只读） | — |
| API-05 | POST | `/api/integrations/receipts/cancel` | 整单取消，关联检验单作废 | `rcNumber` |

> 内部另有 `POST /api/receipt`（同样建单，但走 Cube 登录态 + `IqcPermission`，供 SPA 人工补录）。外部系统请一律用上表路径。

---

## 6. API-00 推送收货单

`POST /api/integrations/receipts`

### 6.1 请求体

收货单抬头：

| 字段 | 类型 | 必填 | 说明 |
| --- | --- | --- | --- |
| `rcNumber` | string | ✅ | 收货单号（RC Number），全局唯一 |
| `poNumber` | string | | 采购订单号 |
| `supplierCode` | string | | 供应商编码，需在供应商主数据中存在才能显示名称 |
| `receivedQty` | int | | 实收总数量（抬头汇总值，仅供展示；检验单按行生成） |
| `receiptDate` | datetime | | 收货日期 |
| `externalReceiptId` | string | 建议填 | 辅助幂等键。主判重键是 `rcNumber`；此字段用于「RC 号被上游改号」时兜底识别同一张单 |
| `source` | string | | 来源标记，外部推送可不传（服务端置 `Api`） |
| `lines` | array | ✅ | 收货单行，**一行 = 一张检验单** |

`lines` 元素：

| 字段 | 类型 | 必填 | 说明 |
| --- | --- | --- | --- |
| `rcLineNo` | int | ✅ | 收货单行号（同单内唯一） |
| `poNumber` | string | | 采购订单号（行级，可与抬头不同） |
| `poLineNo` | string | | 采购订单行号 |
| `sequenceNo` | int | | 到货序次；同一 RC 行分批到货时递增 |
| `itemCode` | string | ✅ | 物料编码。**必须先存在于物料主数据**（`/api/integrations/item-masters` 同步过），否则整批 400。无可用检验方案不阻断——降级建空单并在响应 `noPlanWarnings` 里说明 |
| `productionBatchNo` | string | | **生产批号（2026-11-23 新增，可空，≤50 字符）**。见下方说明 |
| `orderQty` | int | | 订单行数量 |
| `receivedQty` | int | | 本行实收数量 |

> **关于 `productionBatchNo`（C-9）**
>
> - 用途：供应商的生产批次号。同一生产批可能拆成多个 RC 行到货，IQC 侧靠它把检验记录**跨 RC 聚合**（检验单查询页按批号模糊筛、台账按批号列排序）。
> - 可选：**不传不影响建单**，ERP 侧未升级也能照常对接；不传时检验单该字段为空，检验员可在录入页手填（该输入框不受「收货行锁定」限制，正是为了这个情况）。
> - 长度：超过 50 字符 → 该行视为无效，整批 400（不要指望服务端截断）。
> - 落点：`ReceiptLine.ProductionBatchNo`（收货行）+ `InspectionOrder.ProductionBatchNo`（检验单抬头快照）。

### 6.2 请求示例

```json
{
  "rcNumber": "RC20261119001",
  "poNumber": "PO-2026-001",
  "supplierCode": "S001",
  "receivedQty": 200,
  "receiptDate": "2026-11-19T09:30:00",
  "externalReceiptId": "ERP-RCV-90001",
  "lines": [
    { "rcLineNo": 1, "poNumber": "PO-2026-001", "poLineNo": "10",
      "sequenceNo": 1, "itemCode": "M001", "orderQty": 100, "receivedQty": 100 },
    { "rcLineNo": 2, "poNumber": "PO-2026-001", "poLineNo": "20",
      "sequenceNo": 1, "itemCode": "M002", "orderQty": 100, "receivedQty": 100 }
  ]
}
```

### 6.3 响应

```json
{ "isDuplicate": false, "orderNos": ["IQC20261119001", "IQC20261119002"] }
```

| 字段 | 说明 |
| --- | --- |
| `isDuplicate` | `true` 表示幂等命中，本次未建单 |
| `orderNos` | 本次生成的检验单号；幂等命中时为空数组 |

### 6.4 服务端规则

1. **整批一个事务**：任意一行失败，整张收货单都不落库（收货单、行、检验单、逐件网格一起回滚）。
2. **料号必须在物料主数据里**：任一行料号查不到 → 整批 400，message 指出是哪个料号（先推 API-03）。
   **方案不再是硬前置**（2026-12-04 起）：找不到有效方案（无方案 / 未发布 / 停用）时降级建**空单**（`PlanId=0`、无快照行），响应里用 `noPlanWarnings` 逐行说明，等 QE 在录入页手动配置。理由：ERP 先到货、方案后配是常态，强行 400 会让收货卡在接口上。
3. **方案版本冻结**：建单时把方案版本快照进检验单，后续改方案不影响已建单。
4. **抽样**：默认 5/3/1（外观/尺寸/性能），上限 10 件，由 IQC 系统参数控制。
5. **一行一张单**：`rcLineNo` + `sequenceNo` 决定检验单归属；复检由 IQC 侧触发（`inspectCount` 递增），不通过本接口。
6. `source` 不传时置为 `Api`，便于与拉取模式（`Sync`）、人工录入（`Manual`）区分。
7. `productionBatchNo` 原样快照到检验单抬头（去首尾空格）；同一 RC 行多次复检的每张单都带同一个批号。

### 6.5 错误

| 状态 | message 示例 | 处理 |
| --- | --- | --- |
| 400 | `收货单号(RCNumber)不能为空` | 补字段 |
| 400 | `收货单行不能为空` | 补 `lines` |
| 400 | `料号 M001 不存在，请先同步物料主数据后再建单` | 先推物料主数据（API-03），再重推收货单 |
| 400 | `收货单 RC001 行号重复（1），请核对上游数据后重推` | 同一张单内 `rcLineNo` 必须唯一，改数据后重推 |
| 400 | `收货单 RC001 与库中已有数据冲突（唯一键重复），本次已回滚…` | 兜底文案（上游数据仍违反唯一约束）。核对是否重复推送/行号重复 |
| 200 | 无上述 400，但响应 `noPlanWarnings` 非空 | 已建单（可能为空单）。QE 在检验录入页补检验项；方案配好后新单自动带方案，不需要重推 |
| 500 | 服务端故障（连接断开、未知异常） | 可重试，指数退避 |

> **不再有「撞唯一索引 → 500」这条路**（2026-12-08）：重复推送按 `rcNumber` 判幂等返回 200；行号重复与残余的唯一键冲突都归一为 400。这样单张单据的数据问题只影响它自己——调用方记录失败后继续推下一张，不会让整批中断。

---

## 7. API-02 供应商主数据

`POST /api/integrations/suppliers` ｜ Body：**数组**，单次建议 ≤ 500 条。

| 字段 | 类型 | 必填 | 说明 |
| --- | --- | --- | --- |
| `supplierCode` | string | ✅ | 供应商编码，自然键 |
| `name` | string | | 供应商名称 |
| `englishName` | string | | 英文名 |
| `shortName` | string | | 简称 |
| `isActive` | bool? | | ERP 侧启停。为空时：新建默认 `true`，更新保持原值 |

```json
[
  { "supplierCode": "S001", "name": "示例供应商", "shortName": "示例", "isActive": true },
  { "supplierCode": "S002", "name": "另一家供应商", "englishName": "ACME Ltd.", "isActive": false }
]
```

响应：

```json
{
  "inserted": 1,
  "updated": 1,
  "skipped": 0,
  "items": [
    { "code": "S001", "action": "Insert", "message": null },
    { "code": "S002", "action": "Update", "message": "已更新" }
  ]
}
```

- `action`：`Insert` / `Update` / `Skip`（Skip 原因写在 `message`，如编码为空）。
- **不覆盖本地维护的联系人**（`SupplierContact`）：ERP 只管抬头，联系人由 IQC 侧维护。
- `isActive` 映射到本地 `Enable`；本地还有独立的 `Enabled` 兼容位，两者不联动。

---

## 8. API-03 物料主数据

`POST /api/integrations/item-masters` ｜ Body：**数组**，单次建议 ≤ 500 条。

| 字段 | 类型 | 必填 | 说明 |
| --- | --- | --- | --- |
| `itemCode` | string | ✅ | 料号，自然键（唯一索引） |
| `itemName` | string | | 物料名称 |
| `specification` | string | | 规格 |
| `unit` | string | | 单位 |
| `itemGroup` | string | | 物料组编码（可选）。LN 侧取物料主数据 `tcibd001.t_citg`（物料组），取数 SQL 里 `AS ItemGroup` 别名。IQC 侧仅落库展示；产品分类由检验员在「产品分类」页维护。不传不影响同步 |
| `isActive` | bool? | | ERP 侧启停，语义同上 |

```json
[ { "itemCode": "M001", "itemName": "示例物料", "specification": "φ10×20", "unit": "pcs", "itemGroup": "G01", "isActive": true } ]
```

响应结构与供应商完全一致（`inserted` / `updated` / `skipped` / `items`）。

- **不覆盖本地质量字段**：`DefaultSupplierCode`（默认供应商）等本地维护字段保持不动。
- 物料必须先于收货单同步，否则收货单里只有编码、没有名称（不影响建单，只影响展示）。
- **物料组与产品分类**（Doc/13）：`itemGroup` 只落库展示。产品分类由检验员在自建皮肤「产品分类」页维护，再在「料号维护」页逐项指派。

---

## 9. API-05 取消收货单

`POST /api/integrations/receipts/cancel`

```json
{ "rcNumber": "RC20261119001" }
```

响应：

```json
{
  "rcNumber": "RC20261119001",
  "affectedOrders": 2,
  "message": "收货单 RC20261119001 已取消，2 张检验单置为已作废"
}
```

| 状态 | 场景 |
| --- | --- |
| 200 | 取消成功（重复取消仍 200） |
| 400 | `rcNumber` 为空 |
| 404 | 收货单不存在 |

- 语义是**整单取消**：关联的所有检验单置 `Voided`。
- 已完成的检验单也会被置作废 —— 调用前请确认业务口径。
- 取消原因当前不落库，只在接口日志中保留调用上下文。

---

## 10. API-04 查询检验结果

`GET /api/integrations/results`

| 参数 | 类型 | 说明 |
| --- | --- | --- |
| `orderNo` | string | 检验单号 |
| `rcNumber` | string | 收货单号 |
| `poNumber` | string | 采购订单号 |
| `poLineNo` | string | 采购订单行号 |
| `supplierCode` | string | 供应商编码 |
| `dateFrom` | datetime | 创建时间起（含） |
| `dateTo` | datetime | 创建时间止（含当日） |
| `pageIndex` | int | 页码，默认 1 |
| `pageSize` | int | 每页条数，默认 20，**上限 200** |

**至少给一个过滤条件**，否则 400（防止全表扫描）。

响应：

```json
{
  "total": 2, "pageIndex": 1, "pageSize": 20, "totalPages": 1,
  "items": [
    {
      "orderNo": "IQC20261119001",
      "rcNumber": "RC20261119001", "rcLineNo": 1,
      "poNumber": "PO-2026-001", "poLineNo": "10", "sequenceNo": 1,
      "inspectCount": 1,
      "itemCode": "M001", "supplierCode": "S001",
      "status": "Review", "disposition": "Pending",
      "dispositionApprover": "张工", "dispositionDate": "2026-11-19 10:30:00",
      "submitTime": "2026-11-19 10:12:00", "createTime": "2026-11-19 09:30:05"
    }
  ]
}
```

枚举取值：

| 字段 | 取值 |
| --- | --- |
| `status` | `Draft` / `Pending` / `InProgress` / `Review` / `Completed` / `Voided` |
| `disposition` | `Pending` / `Accept` / `Reject` / `Concession` / `Voided` |

> 只返回**整批结论层**的结果，不含逐件实测值与内部判定明细 —— 那些属于 IQC 内部质量数据，不对外。需要逐件数据请走报告导出（另行约定）。

---

## 11. 字段映射建议（ERP → IQC）

| IQC 契约字段 | 典型 ERP 来源 | 注意事项 |
| --- | --- | --- |
| `rcNumber` | 收货单号 / 入库单号 | 保证唯一；不要带前后空格 |
| `externalReceiptId` | 收货单主键或 GUID | 幂等键，建议直接用主键 |
| `poNumber` / `poLineNo` | 采购订单号 / 行号 | 行级以 ERP 行表为准 |
| `sequenceNo` | 到货序次 / 分批序号 | 无分批时固定 1 |
| `itemCode` | 物料编码 | 必须与 IQC 物料主数据、检验方案里的料号一致 |
| `receivedQty` | 实收数量 | 整数；有小数单位时请先换算 |
| `receiptDate` | 收货日期 | 不要传 UTC 的 `Z` 后缀除非确认时区 |
| `isActive` | 停用标志 | ERP 的「有效」与 IQC 的「启用」方向可能相反，注意取反 |

---

## 12. C# 接入示例

### 12.1 契约 DTO

与服务端契约一致的强类型（`System.Text.Json`，camelCase 输出）。

> **★ 2026-12-01 起：本仓库内的取数代理不再抄一份 DTO。**
> 全部报文契约已收敛到零依赖工程 `src/NewLife.IQC/NewLife.IQC.Contracts`（命名空间 `NewLife.IQC.Contracts`），
> 服务端（Web / Services）与取数代理（SyncAgent）引用同一份类型，字段漂移会在编译期直接失败。
> 由 `ContractSingleSourceTests` 守卫「不得再长出第二份定义」，契约归属理由见《05》§2 末尾。
> 下面这段代码是**给外部厂商抄的**（他们不引本项目工程），仓库内部不要照抄。

```csharp
using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Iqc.Integration;

public class ReceiptSyncItem
{
    public String RCNumber { get; set; }
    public String PONumber { get; set; }
    public String SupplierCode { get; set; }
    public Int32 ReceivedQty { get; set; }
    public DateTime ReceiptDate { get; set; }
    public String ExternalReceiptId { get; set; }
    public String Source { get; set; }
    public IList<ReceiptSyncLine> Lines { get; set; } = new List<ReceiptSyncLine>();
}

public class ReceiptSyncLine
{
    public Int32 RCLineNo { get; set; }
    public String PONumber { get; set; }
    public String POLineNo { get; set; }
    public Int32 SequenceNo { get; set; }
    public String ItemCode { get; set; }
    /// <summary>生产批号（可选，≤50 字符，2026-11-23 新增）。见下方说明。</summary>
    public String ProductionBatchNo { get; set; }
    public Int32 OrderQty { get; set; }
    public Int32 ReceivedQty { get; set; }
}

public class SupplierSyncItem
{
    public String SupplierCode { get; set; }
    public String Name { get; set; }
    public String EnglishName { get; set; }
    public String ShortName { get; set; }
    public Boolean? IsActive { get; set; }
}

public class ItemMasterSyncItem
{
    public String ItemCode { get; set; }
    public String ItemName { get; set; }
    public String Specification { get; set; }
    public String Unit { get; set; }
    /// <summary>物料组编码（可选）。IQC 侧仅落库展示。</summary>
    public String ItemGroup { get; set; }
    public Boolean? IsActive { get; set; }
}

public class ReceiptGenResult
{
    public Boolean IsDuplicate { get; set; }
    public List<String> OrderNos { get; set; } = new();
}

public class SyncItemResult
{
    public String Code { get; set; }
    public String Action { get; set; }
    public String Message { get; set; }
}

public class MasterDataSyncResult
{
    public Int32 Inserted { get; set; }
    public Int32 Updated { get; set; }
    public Int32 Skipped { get; set; }
    public List<SyncItemResult> Items { get; set; } = new();
}

public class ReceiptCancelResult
{
    public String RCNumber { get; set; }
    public Int32 AffectedOrders { get; set; }
    public String Message { get; set; }
}

public class PagedResult<T>
{
    public Int32 Total { get; set; }
    public Int32 PageIndex { get; set; }
    public Int32 PageSize { get; set; }
    public Int32 TotalPages { get; set; }
    public List<T> Items { get; set; } = new();
}

public class ExternalInspectionResult
{
    public String OrderNo { get; set; }
    public String RCNumber { get; set; }
    public Int32 RCLineNo { get; set; }
    public String PONumber { get; set; }
    public String POLineNo { get; set; }
    public Int32 SequenceNo { get; set; }
    public Int32 InspectCount { get; set; }
    public String ItemCode { get; set; }
    public String SupplierCode { get; set; }
    public String Status { get; set; }
    public String Disposition { get; set; }
    public String DispositionApprover { get; set; }

    // 服务端未赋值时返回 0001-01-01 00:00:00（不是 null），判断「有值」请用 Year > 1900
    public DateTime DispositionDate { get; set; }
    public DateTime SubmitTime { get; set; }
    public DateTime CreateTime { get; set; }
}
```

### 12.2 客户端封装

要点：一眼看清「认证头 + 错误翻译 + 重试边界」。

```csharp
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;

namespace Iqc.Integration;

/// <summary>IQC 接口调用异常（携带服务端 code 与 message）。</summary>
public class IqcApiException : Exception
{
    public Int32 Code { get; }
    public HttpStatusCode StatusCode { get; }

    public IqcApiException(HttpStatusCode status, Int32 code, String message) : base(message)
    {
        StatusCode = status;
        Code = code;
    }
}

/// <summary>IQC 外部接口客户端。</summary>
public class IqcClient
{
    private readonly HttpClient _http;
    private readonly ILogger<IqcClient> _log;

    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull,
    };

    public IqcClient(HttpClient http, ILogger<IqcClient> log)
    {
        _http = http;
        _log = log;
    }

    /// <summary>推送收货单（API-00）。</summary>
    public Task<ReceiptGenResult> PushReceiptAsync(ReceiptSyncItem item, CancellationToken ct = default)
        => PostAsync<ReceiptGenResult>("api/integrations/receipts", item, ct);

    /// <summary>批量同步供应商（API-02）。</summary>
    public Task<MasterDataSyncResult> SyncSuppliersAsync(IList<SupplierSyncItem> items, CancellationToken ct = default)
        => PostAsync<MasterDataSyncResult>("api/integrations/suppliers", items, ct);

    /// <summary>批量同步物料（API-03）。</summary>
    public Task<MasterDataSyncResult> SyncItemMastersAsync(IList<ItemMasterSyncItem> items, CancellationToken ct = default)
        => PostAsync<MasterDataSyncResult>("api/integrations/item-masters", items, ct);

    /// <summary>取消收货单（API-05）。</summary>
    public Task<ReceiptCancelResult> CancelReceiptAsync(String rcNumber, CancellationToken ct = default)
        => PostAsync<ReceiptCancelResult>("api/integrations/receipts/cancel", new { rcNumber }, ct);

    /// <summary>查询检验结果（API-04）。</summary>
    public async Task<PagedResult<ExternalInspectionResult>> QueryResultsAsync(
        IDictionary<String, String> query, CancellationToken ct = default)
    {
        var qs = String.Join("&", query.Select(kv => $"{Uri.EscapeDataString(kv.Key)}={Uri.EscapeDataString(kv.Value ?? "")}"));
        using var resp = await _http.GetAsync($"api/integrations/results?{qs}", ct).ConfigureAwait(false);
        return await ReadAsync<PagedResult<ExternalInspectionResult>>(resp, ct).ConfigureAwait(false);
    }

    private async Task<T> PostAsync<T>(String path, Object body, CancellationToken ct)
    {
        using var resp = await _http.PostAsJsonAsync(path, body, Json, ct).ConfigureAwait(false);
        return await ReadAsync<T>(resp, ct).ConfigureAwait(false);
    }

    private async Task<T> ReadAsync<T>(HttpResponseMessage resp, CancellationToken ct)
    {
        var text = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);

        if (!resp.IsSuccessStatusCode)
        {
            // 服务端统一返回 {"code":400,"message":"..."}；解析失败时退回原文，避免吞掉信息
            Int32 code = (Int32)resp.StatusCode;
            var message = text;
            try
            {
                using var doc = JsonDocument.Parse(text);
                if (doc.RootElement.TryGetProperty("code", out var c)) code = c.GetInt32();
                if (doc.RootElement.TryGetProperty("message", out var m)) message = m.GetString();
            }
            catch (JsonException) { /* 非 JSON 响应，保留原文 */ }

            _log.LogWarning("IQC 调用失败 {Status} {Code}: {Message}", (Int32)resp.StatusCode, code, message);
            throw new IqcApiException(resp.StatusCode, code, message);
        }

        return JsonSerializer.Deserialize<T>(text, Json);
    }
}
```

### 12.3 调用示例

```csharp
// ① 收货单：外部单据号即幂等键
var receipt = new ReceiptSyncItem
{
    RCNumber = "RC20261119001",
    PONumber = "PO-2026-001",
    SupplierCode = "S001",
    ReceivedQty = 100,
    ReceiptDate = new DateTime(2026, 11, 19, 9, 30, 0),
    ExternalReceiptId = "ERP-RCV-90001",
    Lines =
    {
        new ReceiptSyncLine
        {
            RCLineNo = 1, PONumber = "PO-2026-001", POLineNo = "10",
            SequenceNo = 1, ItemCode = "M001", OrderQty = 100, ReceivedQty = 100,
        }
    }
};

try
{
    var r = await client.PushReceiptAsync(receipt, ct);
    if (r.IsDuplicate) log.LogInformation("已推送过：{Rc}", receipt.RCNumber);
    else log.LogInformation("建单成功：{Orders}", String.Join(",", r.OrderNos));
}
catch (IqcApiException ex) when (ex.StatusCode == HttpStatusCode.BadRequest)
{
    // 400 属数据问题（最常见：物料没有已发布方案），重试无用
    log.LogError("推送被拒：{Message}", ex.Message);
}

// ② 主数据：分批投递
foreach (var batch in suppliers.Chunk(200))
{
    var r = await client.SyncSuppliersAsync(batch, ct);
    log.LogInformation("供应商 新增 {I} 更新 {U} 跳过 {S}", r.Inserted, r.Updated, r.Skipped);
}
```

### 12.4 依赖注入与重试

```csharp
builder.Services.AddHttpClient<IqcClient>(c =>
{
    c.BaseAddress = new Uri(builder.Configuration["Iqc:BaseUrl"]);   // 如 http://iqc-host:5000/
    c.Timeout = TimeSpan.FromSeconds(30);
    c.DefaultRequestHeaders.Add("X-IQC-AppId", builder.Configuration["Iqc:AppId"]);
    c.DefaultRequestHeaders.Add("X-IQC-Token", builder.Configuration["Iqc:Token"]);
})
.AddStandardResilienceHandler(o =>          // Microsoft.Extensions.Http.Resilience
{
    o.Retry.MaxRetryAttempts = 3;
    o.Retry.ShouldHandle = args => ValueTask.FromResult(
        args.Outcome.Result is { StatusCode: HttpStatusCode.RequestTimeout or >= HttpStatusCode.InternalServerError });
    o.CircuitBreaker.SamplingDuration = TimeSpan.FromSeconds(30);
});
```

### 12.5 几个坑

1. **`BaseAddress` 必须以 `/` 结尾**，请求路径不能以 `/` 开头，否则会丢掉路径段。
2. **不要复用 `new HttpClient()`**：用 `IHttpClientFactory`，否则短生命周期对象会耗尽 socket。
3. **`DateTime` 不要传 `DateTime.UtcNow`**：IQC 按服务器本地时间解释，传 UTC 会整体偏 8 小时。统一用业务时间。
4. **400 不要重试**：缺方案、RC 为空这类问题重试一百次也一样，只会刷日志。
5. **批量别贪大**：主数据建议 200–500 条/次；收货单按单据逐张推（一单一次），失败定位更清晰。
6. **别在客户端生成 `orderNo`**：检验单号由 IQC 生成，客户端只认返回的 `orderNos`。

---

## 13. 附录 A：NewLife.Agent 取数服务设计建议

> **已落地**：本附录的设计已实现为 `src/NewLife.IQC.SyncAgent`（Console + `NewLife.Agent 10.18.2026.1024`），
> 部署与配置见 `src/NewLife.IQC.SyncAgent/README.md`。落地时与本附录的差异只有一处：
> 字段映射没有写在 C# 里，而是改成**三条可配置 SQL**（列名即契约字段名），换 ERP 只改配置。

下一步要建的独立服务：定时从 ERP/OA 的 MSSQL 读表 → 映射成契约 → 调 IQC 接口。

### 13.1 拓扑

```
┌──────────────┐   只读 SELECT     ┌────────────────┐   HTTP POST/GET   ┌──────────┐
│ ERP/OA MSSQL │ ───────────────▶ │ NewLife.Agent  │ ────────────────▶ │   IQC    │
│ (收货/主数据) │  按水位增量        │ 定时 + 映射 + 重试│                   │  Web API │
└──────────────┘                  └────────────────┘                   └──────────┘
                                         │
                                         └── 水位 / 运行日志 / 死信（本地库或文件）
```

Agent **只做搬运与映射**，不承载业务判定：抽样、判定、方案冻结全在 IQC 侧，避免两套逻辑漂移。

### 13.2 取数策略

| 项 | 建议 |
| --- | --- |
| 增量依据 | 优先用业务表的 `ModifyTime` / `LastUpdated`（`rowversion` 跨库不通用，不作为主依据） |
| 水位 | Agent 本地表记录 `任务名 + 上次成功时间`，**回退 5–10 分钟重叠**，靠 IQC 幂等吸收重复 |
| 分页 | `ORDER BY ModifyTime, 主键 OFFSET/FETCH`，每页 200–500 条 |
| 事务 | 不要在 ERP 侧开长事务；只读快照即可（`WITH (NOLOCK)` 只在能接受脏读时使用） |
| 主数据先行 | 每轮先供应商、再物料、最后收货单（收货单依赖料号与供应商名称） |

### 13.3 投递与失败处理

1. 每批调用一次接口，**批内失败不阻塞后续批次**。
2. 400 属数据问题：记录「单据号 + 服务端 message」到死信表，人工修数据后重放，**不自动重试**。
3. 401：立即停止本轮并告警（凭证或白名单问题，重试无意义）。
4. 408/429：临时链路故障（请求超时/限流），按可重试处理，**不按单据级失败推进水位**（否则单据永久丢失）。
5. 5xx/超时：指数退避重试 3 次（1s/4s/16s），仍失败入死信。
6. 水位推进条件：**本批全部成功（含幂等命中）**才推进；有死信也推进（避免一条坏数据卡死整条链路），但死信必须可查。
7. 每次运行记录：`batchId`、取数条数、成功/跳过/失败数、耗时、首个失败原因。

### 13.4 调度

- 独立 `BackgroundService`（与 IQC 里的 `ErpReceiptPullWorker` 同款写法：首轮延迟、固定间隔、异常不退出宿主）。
- 或复用 NewLife 的 `ServerAgent` / 定时任务框架。
- 建议间隔：主数据 60 分钟、收货单 5–15 分钟；都支持配置热更新。
- **只跑一个实例**：多实例会重复推送（虽然有幂等兜底，但会放大日志与死信）。需要多实例时加分布式锁。

### 13.5 配置样例

```json
{
  "Iqc": {
    "BaseUrl": "http://iqc-host:5000/",
    "AppId": "erp",
    "Token": "CHANGE_ME_EXTERNAL_API_TOKEN"
  },
  "Erp": {
    "ConnectionString": "Data Source=erp-db;Initial Catalog=ERPDB;User Id=reader;Password=***;TrustServerCertificate=True",
    "ReceiptSql": "SELECT ... FROM RCV_HEADER WHERE ModifyTime > @since",
    "SupplierSql": "SELECT ... FROM V_SUPPLIER WHERE ModifyTime > @since",
    "ItemSql": "SELECT ... FROM V_ITEM WHERE ModifyTime > @since"
  },
  "Sync": {
    "ReceiptIntervalMinutes": 10,
    "MasterDataIntervalMinutes": 60,
    "PageSize": 300,
    "OverlapMinutes": 5
  }
}
```

> **生产批号（C-9）**：`ReceiptSql` 里把 ERP 的批号列起别名为 `ProductionBatchNo` 即可自动上送，
> 例如 `SELECT ..., LOT_NO AS ProductionBatchNo FROM RCV_LINE ...`。
> 取数映射是按列名反射匹配的——**SQL 不返回该列不会报错**，只是批号为空；
> 列名拼错同样会被静默忽略，所以改完 SQL 先跑 `-sync` 一次性模式看一眼实际报文。

### 13.6 上线前检查

- [ ] IQC 侧已登记 Agent 的 appId/Token，并把 Agent 出口 IP 加入白名单
- [ ] IQC 侧所有要检验的料号都已配置「已发布 + 默认」检验方案
- [ ] Agent 的 ERP 账号只有只读权限
- [ ] Token 不落明文日志；配置文件的 ACL 收紧
- [ ] 死信表有人看（配告警，别只写日志）

---

## 14. 附录 B：联调与排错

### 14.1 常见问题

| 现象 | 可能原因 | 排查 |
| --- | --- | --- |
| 401 `缺少 X-IQC-AppId 或 X-IQC-Token 请求头` | header 名拼错、被代理剥离 | 抓包看原始请求头 |
| 401 `客户端 IP 不在白名单` | 走代理后 IP 变成代理地址 | IQC 侧启用 ForwardedHeaders；或临时把代理 IP 加白 |
| 400 `料号 xxx 未指定可用的默认检验方案` | 料号未在上面「物料主数据」指定默认方案；或所指方案是 `Draft`（草稿）；或方案被停用。**指向 `Freezed`（已冻结历史版本）不算错**，仍可正常建单 | 在 IQC 后台「物料主数据」把该料号的默认方案指向一个**已发布**版本的方案（方案是模板库，一份方案可服务多个料号；版本由料号锁定，升级须切换指针） |
| 检验单建了但检验项为空（`noPlanWarnings` 有值） | 料号缺**外观模板**（外观为硬必选，Doc/13 §3.1）或没有任何可用模板 | 在「产品分类」或「料号维护」补绑已发布的外观模板；空单由 QE 在录入页手动补项，不影响同步链路 |
| 500 唯一索引冲突 | 重复推送且未带 `externalReceiptId` | 补幂等键 |
| 收货单建了但查询查不到 | `dateFrom/dateTo` 用了 UTC | 换成业务本地时间 |
| `results` 返回 400 | 一个过滤条件都没给 | 至少给 `rcNumber` 或 `orderNo` |
| 中文变问号 | 未按 UTF-8 发送 | 请求体按 UTF-8 编码，`Content-Type` 带 charset |
| 日期字段是 `0001-01-01 00:00:00` | 该字段尚未赋值（如未审核就没有处置日期） | 判断「是否有值」请比较年份 < 1900，不要判 `null` |

### 14.2 手工验证（PowerShell）

```powershell
$h = @{ "X-IQC-AppId" = "erp"; "X-IQC-Token" = "CHANGE_ME_EXTERNAL_API_TOKEN" }
$body = '[{"supplierCode":"S001","name":"示例供应商","isActive":true}]'
Invoke-RestMethod -Method Post -Uri "http://iqc-host:5000/api/integrations/suppliers" `
  -Headers $h -ContentType "application/json; charset=utf-8" -Body ([Text.Encoding]::UTF8.GetBytes($body))
```

### 14.3 可追溯性

每次调用都会在 IQC 生成一条接口日志，Cube 后台「系统管理 → 接口日志」可查：

- 请求路径、方法、调用方（`api:erp`）、请求体、响应码、耗时
- 支持对 `POST` 端点**手工重放**（入参原文可用的前提下）
- 重放同样走业务逻辑，因此仍然受幂等保护

---

*文档 11 v1.0 结束。接口以代码为准：任何字段或路径变更，请同步更新本文与《06》。*
