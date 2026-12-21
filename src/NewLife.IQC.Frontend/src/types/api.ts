// 与后端 DTO（NewLife.IQC.Web/Dtos/*）严格对齐的 TypeScript 契约。
// 字段命名采用 camelCase（axios + 默认 JSON 序列化与 .NET 契约一致）。

export type Category = 'Visual' | 'Dimension' | 'Function';
export type SampleMode = 'Category' | 'Unified';
export type ItemSource = 'FromPlan' | 'Custom';

/** 统一错误体：ApiExceptionFilter 返回 { code, message }。 */
export interface ApiError {
  code: number;
  message: string;
}

/* ===================== GET /api/inspect-plan ===================== */

export interface InspectPlanLineDto {
  inspectItemCode: string | null;
  itemName: string;
  category: Category;
  equipment: string | null;
  stdValue: number | null;
  upperLimit: number | null;
  lowerLimit: number | null;
  unit: string | null;
  decimalPlaces: number;
  includeUpper: boolean;
  includeLower: boolean;
  ac: number;
  isKeyItem: boolean;
  forbidConcession: boolean;
  defaultSampleCount: number;
  referenceValue: string | null;
  /** 关键项依据（图纸号 / 规范条款 / 客诉单；方案里维护）。 */
  basis?: string | null;
}

export interface InspectPlanDto {
  itemCode: string;
  planCode: string | null;
  version: number;
  items: InspectPlanLineDto[];
  /** 缺规格的测量项清单（空 = 全部就绪；非空时尺寸区显示「规格待补」并就地补录，Doc/18 P2）。 */
  missingSpecs: MissingSpecDto[];
  /** 料号当前产品分类 Id（0=未分类；补录面板「补产品分类」预选值）。 */
  categoryId: number;
}

/** 缺规格的单个测量项（就地补录面板的待补行）。 */
export interface MissingSpecDto {
  inspectItemCode: string;
  itemName: string;
  /** 字典默认检具（可空，补录面板预填）。 */
  equipment: string | null;
}

/** 产品分类摘要（补录面板「补产品分类」下拉）。 */
export interface CategoryOptionDto {
  id: number;
  name: string;
  /** 默认测量模板（形如 PLAN-DIM v2；null = 未配置）。 */
  dimensionPlanTitle: string | null;
}

/** 就地补录的单条规格行（POST /api/Basics/DimensionSpecImport/Quick）。 */
export interface DimensionSpecQuickRowDto {
  inspectItemCode: string;
  stdValue: number;
  upperDeviation?: number | null;
  lowerDeviation?: number | null;
  upperLimit?: number | null;
  lowerLimit?: number | null;
  unit?: string | null;
  decimalPlaces?: number | null;
  equipment?: string | null;
  referenceValue?: string | null;
}

/** 就地补录请求体。 */
export interface DimensionSpecQuickDto {
  itemCode: string;
  /** 归入产品分类 Id（>0 且料号未分类时写入；0=不改）。 */
  categoryId: number;
  /** 审计原因（缺省「检验录入页就地补录」；料号页维护抽屉传自己的原因）。 */
  reason?: string | null;
  rows: DimensionSpecQuickRowDto[];
}

/** 料号页「尺寸规格」抽屉的一行（GET /api/Basics/DimensionSpecImport/Maintenance，Doc/14 §7）。 */
export interface DimensionSpecMaintenanceRowDto {
  inspectItemCode: string;
  itemName: string;
  /** 是否属于当前生效尺寸模板（false = 模板外历史行，不参与建单）。 */
  inTemplate: boolean;
  /** 是否已配规格（false = 待录入）。 */
  configured: boolean;
  enable: boolean;
  stdValue: number | null;
  upperDeviation: number | null;
  lowerDeviation: number | null;
  upperLimit: number | null;
  lowerLimit: number | null;
  unit: string | null;
  decimalPlaces: number | null;
  /** 检具（未配时为模板侧字典默认，作预填提示）。 */
  equipment: string | null;
  referenceValue: string | null;
}

/** 料号页尺寸规格维护清单。 */
export interface DimensionSpecMaintenanceDto {
  itemCode: string;
  itemName: string | null;
  /** 料号当前产品分类 Id（0=未分类）。 */
  categoryId: number;
  /** 实际生效的测量模板（形如 PLAN-DIM v2；null = 未配置）。 */
  dimensionPlanTitle: string | null;
  /** 未配尺寸模板（true 时列表只剩模板外历史行，抽屉只读）。 */
  noTemplate: boolean;
  rows: DimensionSpecMaintenanceRowDto[];
}

/** 就地补录结果。 */
export interface DimensionSpecQuickResultDto {
  success: boolean;
  message: string;
  inserted: number;
  updated: number;
  categoryBound: boolean;
  errors: string[];
}

/* ===================== GET /api/gauge（量具台账，Doc/19 C-6） ===================== */

/** 量具下拉选项（检验录入页检具列数据源；只含启用且在用的量具）。 */
export interface GaugeOptionDto {
  /** 量具编号（企业资产编号；提交时据此做校准有效期校验）。 */
  gaugeCode: string;
  /** 量具名称。 */
  name: string;
  /** 量程（可空）。 */
  range: string | null;
  /** 下次校准到期日（null = 未登记校准）。 */
  nextCalibrationDate: string | null;
  /** 校准状态：valid 正常 / expiring 30 天内到期（标黄）/ expired 已过期（标红）/ none 未登记。 */
  calState: 'valid' | 'expiring' | 'expired' | 'none';
}

/** 量具台账统计（落在规格导入自建页统计条）。 */
export interface GaugeStatsDto {
  inUse: number;
  expiring30: number;
  expired: number;
}

/* ===================== POST /api/inspection-order ===================== */

/** 逐件实测值（D-01：数值型以 measureValue 是否有值判录入；passFail 仅作已录入标记）。 */
export interface PieceValueDto {
  pieceNo: number;
  /** 值类型词表（注意：后端 InspectionJudger 当前用中文常量）。现状：目视 / 数值 / 性能。
   *  建议后端统一为英文（Visual/Numeric/Function）与 Category 对齐，见 Doc/09。 */
  valueType: string;
  measureValue: number | null;
  /** 目视/性能型传 Pass/Fail/NA；数值型留 None（未录）或 Pass（已录入标记）。 */
  passFail: string | null;
  isNa: boolean;
  /** 测值来源：Default=按标准值预填未改动 / Manual=人工录入 / 空=未录或历史未标记。 */
  valueSource?: 'Default' | 'Manual' | null;
  /** 该件不合格描述（仅不合格处理区填写；空值不落库）。 */
  description?: string | null;
  /** 该件缺陷类型编码（不合格处理区下拉选择，关联缺陷类型字典；可空，仅用于归类统计）。 */
  defectCode?: string | null;
}

/** 缺陷类型字典项（GET /api/defect）。 */
export interface DefectItemDto {
  /** 缺陷编码（自然键，落 DefectRecord.DefectCode）。 */
  defectCode: string;
  /** 缺陷名称（下拉显示文案）。 */
  defectName: string;
  /** 归属类别：Visual/Dimension/Function/Material（下拉分组依据）。 */
  category: string;
}

export interface OrderItemSubmitDto {
  inspectItemCode: string | null;
  itemName: string;
  category: Category;
  source: ItemSource;
  equipment: string | null;
  /** 量具编号（Doc/19）：从台账下拉选中时由提交装配按检具文本反查；手输不在台账的为 null。 */
  gaugeCode?: string | null;
  stdValue: number | null;
  upperLimit: number | null;
  lowerLimit: number | null;
  unit: string | null;
  decimalPlaces: number;
  includeUpper: boolean;
  includeLower: boolean;
  ac: number;
  isKeyItem: boolean;
  forbidConcession: boolean;
  defaultSampleCount: number;
  referenceValue: string | null;
  /** 关键项依据（图纸号 / 规范条款 / 客诉单；随单据快照落库，方案改版不影响追溯）。 */
  basis?: string | null;
  /** 该项实际抽检件数。 */
  sampleCount: number;
  pieces: PieceValueDto[];
}

export interface InspectionOrderSubmitDto {
  /**
   * 续录中的原草稿 Id（仅 `POST /draft` 使用）。
   * 大于 0 → 就地更新该草稿；不传 → 新建草稿。
   * `GET /{id}` 回填草稿时会带回该值。
   */
  draftId?: number | null;
  /**
   * 继续检验的原单 Id（仅 `POST /` 使用）。
   * 大于 0 → 就地提交该 Pending/InProgress 单；不传 → 新建检验单。
   * `GET /{id}` 回填非草稿单时会带回该值。
   */
  updateOrderId?: number | null;
  itemCode: string;
  supplierCode: string | null;
  /** 收货单号，必填（空值会撞数据库唯一索引 RCNumber+RCLineNo+InspectCount）。 */
  rcNumber: string;
  rcLineNo: number;
  /** 生产批号（可选，≤50 字符）：收货行带入或手工填，用于跨 RC 追溯同一生产批。 */
  productionBatchNo?: string | null;
  sampleMode: SampleMode;
  sampleCountVisual: number;
  sampleCountDimension: number;
  sampleCountFunction: number;
  items: OrderItemSubmitDto[];
}

export interface ItemResultDto {
  inspectItemCode: string | null;
  itemName: string;
  /** Pass / Fail / NA / Pending。 */
  itemResult: string;
}

export interface OrderSubmitResultDto {
  /**
   * 检验单 Id。
   *
   * ★ 必须是 `orderId` 而不是 `orderId`。后端 DTO 字段是 XCode 风格的 `OrderId`，
   * ASP.NET Core 的 `JsonNamingPolicy.CamelCase` 规则是「小写开头连续的大写串，
   * 遇到下一个后面跟小写字母的大写字符就停」，因此：
   *   `Id`       → `id`        （两字母，整串小写）
   *   `RCNumber` → `rcNumber`  （开头的 `RC` 小写，`N` 后面跟小写故停止）
   *   `OrderId`  → `orderId`   （`O` 之后的 `r` 是小写，立即停止，`Id` 原样保留）
   * 写成 `orderId` 会读不到值（undefined），进而拼出
   * `/inspection-order/undefined/disposition` → 400。
   */
  orderId: number;
  orderNo: string;
  /** Accept / Reject。 */
  disposition: string;
  forbidConcession: boolean;
  hasKeyItemFail: boolean;
  items: ItemResultDto[];
  /** 非阻断性提示（Doc/19）：如所选量具未登记校准到期日；有值时提交已成功，前端弹一次提示。 */
  warnings?: string[];
}

/* ===================== POST /api/receipt ===================== */

export interface ReceiptLineDto {
  rcLineNo: number;
  poNumber: string | null;
  poLineNo: string | null;
  sequenceNo: number;
  itemCode: string;
  orderQty: number;
  receivedQty: number;
}

export interface ReceiptSubmitDto {
  rcNumber: string;
  poNumber: string | null;
  supplierCode: string | null;
  receivedQty: number;
  /** ISO 日期字符串，如 2026-08-08。 */
  receiptDate: string;
  externalReceiptId: string | null;
  source: string | null;
  lines: ReceiptLineDto[];
}

export interface ReceiptGenResultDto {
  isDuplicate: boolean;
  orderNos: string[];
}

/* ===================== GET /api/receipt/lookup（RC 快速带入） ===================== */

/** 收货单行查询结果：带「已有检验单」与「方案已冻结」标记，供录入页禁用/提示。 */
export interface ReceiptLookupLineDto {
  rcLineNo: number;
  poNumber: string | null;
  poLineNo: string | null;
  sequenceNo: number;
  itemCode: string;
  itemName: string | null;
  /** 生产批号（带入检验单抬头；为空时录入页可手填）。 */
  productionBatchNo: string | null;
  orderQty: number;
  receivedQty: number;
  inspectCount: number;
  hasInspectionOrder: boolean;
  existingOrderNo: string | null;
  hasFrozenPlan: boolean;
}

/** 收货单抬头 + 行列表。 */
export interface ReceiptLookupDto {
  rcNumber: string;
  poNumber: string | null;
  supplierCode: string | null;
  supplierName: string | null;
  receivedQty: number;
  receiptDate: string;
  /** Pending / Voided；Voided 的行不允许带入建单。 */
  status: string;
  lines: ReceiptLookupLineDto[];
}

/* ===================== GET /api/receipt/query（收货单查询页，全员只读） ===================== */

/** 收货单查询页的关联检验单项（链接直达目标的最小信息集）。 */
export interface ReceiptQueryOrderDto {
  id: number;
  orderNo: string;
  /** Draft/Pending/InProgress/Locked/Completed/Voided。 */
  status: string;
  /** 处置结论（审核后才有）。 */
  disposition: string | null;
  /** 检验次序（首检 1，复检递增）。 */
  inspectCount: number;
  isLocked: boolean;
}

/** 收货单查询页的行明细项，附带该行全部关联检验单（首检 + 历次复检）。 */
export interface ReceiptQueryLineDto {
  rcLineNo: number;
  poNumber: string | null;
  poLineNo: string | null;
  sequenceNo: number;
  itemCode: string;
  itemName: string | null;
  productionBatchNo: string | null;
  orderQty: number;
  receivedQty: number;
  inspectionOrders: ReceiptQueryOrderDto[];
}

/** 收货单查询页返回项（抬头 + 行明细）。 */
export interface ReceiptQueryDto {
  rcNumber: string;
  poNumber: string | null;
  supplierCode: string | null;
  supplierName: string | null;
  receivedQty: number;
  receiptDate: string;
  status: string;
  source: string | null;
  lines: ReceiptQueryLineDto[];
}

/* ===================== GET /api/item-masters ===================== */

/** 物料主数据摘要，与后端 ItemMasterDto 对齐（GET /api/item-masters，Doc/09 P1-1）。 */
export interface ItemMasterSummaryDto {
  itemCode: string;
  itemName: string;
  specification: string | null;
  unit: string | null;
  defaultSupplierCode: string | null;
  defaultSupplierName: string | null;
  /** 是否启用（停用后不再出现在新建单下拉；Doc/03 §1.2） */
  enable: boolean;
}

/* ===================== 缺陷照片 POST /api/defect-photo（P1-2） ===================== */

/** 缺陷照片元数据，与后端 DefectPhotoDto 对齐。 */
export interface DefectPhotoDto {
  id: number;
  orderNo: string;
  itemName: string | null;
  pieceNo: number;
  seqInPiece: number;
  /** 照片类型：Defect 缺陷 / Package 包装 / Label 标签 / Batch 整批（上传时指定，默认 Defect）。 */
  photoType?: string | null;
  fileName: string;
  filePath: string;
  /** 取图 URL：GET /api/defect-photo/{id}/file。 */
  url: string;
  createUserName: string | null;
  createTime: string;
}

/* ===================== 处置/审核 POST /api/inspection-order/{id}/disposition（P1-3） ===================== */

export type DispositionKind = 'Accept' | 'Reject' | 'Concession';

export interface DispositionReviewDto {
  disposition: DispositionKind;
  approver?: string | null;
  remark?: string | null;
  /** 让步范围（订单号 / 数量）；让步接收时后端必填。 */
  concessionScope?: string | null;
  /** 让步件是否需隔离标识。 */
  isolationRequired?: boolean;
  /** 让步额外验证要求。 */
  extraVerification?: string | null;
  /** 是否要求供应商整改。 */
  supplierActionRequired?: boolean;
}

export interface DispositionResultDto {
  orderId: number;
  orderNo: string;
  disposition: string;
  approver: string | null;
  dispositionDate: string;
  isLocked: boolean;
  /** 让步范围（非让步为 null）。 */
  concessionScope?: string | null;
  isolationRequired?: boolean;
  extraVerification?: string | null;
  supplierActionRequired?: boolean;
}

/* ===================== 前端草稿态（本地状态，未落库） ===================== */

/** 录入阶段一个检验项草稿（含来自方案的标准快照 + 选择/自定义标记）。 */
export interface DraftItem {
  uid: string;
  inspectItemCode: string | null;
  itemName: string;
  category: Category;
  source: ItemSource;
  equipment: string | null;
  stdValue: number | null;
  upperLimit: number | null;
  lowerLimit: number | null;
  unit: string | null;
  decimalPlaces: number;
  includeUpper: boolean;
  includeLower: boolean;
  ac: number;
  isKeyItem: boolean;
  forbidConcession: boolean;
  defaultSampleCount: number;
  referenceValue: string | null;
  /** 关键项依据（图纸号 / 规范条款 / 客诉单）；非关键项通常为空。 */
  basis: string | null;
  /** 外观/性能预设项勾选状态；尺寸项一旦添加即为 true。 */
  selected: boolean;
}

/** 逐件单元格（录入网格的最小单元）。 */
export interface PieceCell {
  pieceNo: number;
  /** 目视/性能型：合格/不合格切换（默认合格）。 */
  passFail: 'Pass' | 'Fail' | 'NA';
  /** 数值型实测值（空白=未录，默认合格）。 */
  measureValue: number | null;
  /** 性能型参考值（可选）。 */
  referenceValue: string;
  /** 逐件级不适用。 */
  isNa: boolean;
  /**
   * 测值来源：`Default` = 按标准值预填且未被改动（灰显），`Manual` = 人工录入/改动，`null` = 未录。
   * 提交时随件落库（InspectRecord.ValueSource），用于区分「默认放行」与「真测」。
   */
  valueSource?: 'Default' | 'Manual' | null;
  /**
   * 用户已显式清空该格：本页内不再被 ensureGrid/prefillCell 按标准值自动回填。
   * 仅前端状态，不提交服务端；人工重新录入或显式「填标准值」会解除。
   */
  prefillSuppressed?: boolean;
}

/** 录入页运行选项（GET /api/inspection-order/entry-options）。 */
export interface EntryOptionsDto {
  /** 尺寸实测值是否默认填标准值（后台「系统参数」可关；关闭=留空手填，与改造前一致）。 */
  prefillMeasureValue: boolean;
}

/** 不合格汇总条目（关联维度 = 检验项 + 第几件）。 */
export interface NgEntry {
  uid: string;
  itemName: string;
  pieceNo: number;
  category: Category;
  description: string;
  photos: string[];
}

/* ===================== GET /api/inspection-order（查询，P2-1） ===================== */

/** 查询条件：四维筛选（物料/供应商/处置）+ 日期范围 + 分页；与后端 InspectionOrderQueryDto 对齐。 */
export interface InspectionOrderQueryDto {
  /** 物料编码模糊匹配。 */
  itemCode?: string | null;
  /** 供应商编码模糊匹配。 */
  supplierCode?: string | null;
  /** 生产批号模糊匹配（跨 RC 追溯同一生产批）。 */
  productionBatchNo?: string | null;
  /** 创建时间起（含），ISO 日期字符串 2026-08-08。 */
  dateFrom?: string | null;
  /** 创建时间止（含当日）。 */
  dateTo?: string | null;
  /** 处置结论精确匹配：Accept / Reject / Concession / Pending。 */
  disposition?: string | null;
  /**
   * 单据状态精确匹配：Pending / InProgress / Draft / Review / Completed / Voided。
   * 传 `Draft` 即列出全部未完成的续录草稿。
   */
  status?: string | null;
  /** 页码（从 1 开始）。 */
  pageIndex?: number;
  /** 每页条数。 */
  pageSize?: number;
}

/** 通用分页结果包装（与后端 PagedResult<T> 对齐）。 */
export interface PagedResult<T> {
  total: number;
  pageIndex: number;
  pageSize: number;
  totalPages: number;
  items: T[];
}

/** 检验单列表项（与后端 InspectionOrderListItemDto 对齐）。 */
export interface InspectionOrderListItemDto {
  id: number;
  orderNo: string;
  itemCode: string;
  supplierCode: string | null;
  /** 生产批号（同批到货拆多个 RC 行时用于聚合追溯）。 */
  productionBatchNo: string | null;
  status: string;
  disposition: string;
  isLocked: boolean;
  /** 检验次数：1=初检，2 起为复检（同 RC 行复检递增）。 */
  inspectCount: number;
  /** 原检验单号（复检单指向原单，初检为 null）。 */
  originalOrderNo: string | null;
  /** 创建人（服务端按登录用户留痕，不接受客户端指定）。 */
  createUserName: string | null;
  createTime: string;
  /** 最后更新人。 */
  updateUserName: string | null;
  /** 最后更新时间。 */
  updateTime: string;
  submitTime: string | null;
}

/** 草稿保存结果（与后端 DraftResultDto 对齐）。 */
export interface DraftResultDto {
  orderId: number;
  orderNo: string;
  status: string;
}

/** 复检单生成结果（与后端 RecheckResultDto 对齐）。 */
export interface RecheckResultDto {
  /** 新生成的复检单 Id。 */
  orderId: number;
  /** 复检单号。 */
  orderNo: string;
  /** 检验次数（原单 +1，下限 2）。 */
  inspectCount: number;
  /** 指向的原检验单号，形成复检链。 */
  originalOrderNo: string;
}

/* ===================== POST /api/report（报告，P2-3） ===================== */

/** 报告生成请求（后端 ReportRequestDto）。 */
export interface ReportRequestDto {
  orderId: number;
}

/** 报告单项汇总（与后端 ReportItemDto 对齐）。 */
export interface ReportItemDto {
  inspectItemCode: string | null;
  itemName: string;
  category: string;
  itemResult: string;
  isKeyItem: boolean;
  forbidConcession: boolean;
  sampleCount: number;
  /** 逐件 PassFail=Fail 的件数。 */
  failCount: number;
  /** 标准值（快照，0 表示未配置）。 */
  stdValue: number;
  lowerLimit: number;
  upperLimit: number;
  unit: string | null;
  decimalPlaces: number;
  includeLower: boolean;
  includeUpper: boolean;
  referenceValue: string | null;
  equipment: string | null;
  ac: number;
}

/** 检验报告（与后端 InspectionReportDto 对齐，生成即返回、不持久化）。 */
export interface InspectionReportDto {
  orderId: number;
  orderNo: string;
  rcNumber: string | null;
  rcLineNo: number;
  poNumber: string | null;
  poLineNo: string | null;
  sequenceNo: number;
  inspectCount: number;
  originalOrderNo: string | null;
  planVersion: number;
  itemCode: string;
  itemName: string | null;
  supplierCode: string | null;
  supplierName: string | null;
  sampleMode: string | null;
  sampleCountVisual: number;
  sampleCountDimension: number;
  sampleCountFunction: number;
  /** 检验员（检验单创建人）。 */
  createUserName: string | null;
  status: string;
  disposition: string;
  dispositionApprover: string | null;
  dispositionDate: string | null;
  createTime: string;
  submitTime: string | null;
  itemCount: number;
  failItemCount: number;
  items: ReportItemDto[];
  generatedAt: string;
}

/* ===================== POST /api/report/send（报告发送，FR-08） ===================== */

/** 报告发送请求（后端 ReportSendRequestDto）。 */
export interface ReportSendRequestDto {
  orderId: number;
  /** 显式收件人，留空自动取供应商主联系人；多个以分号分隔，含 @ 视为邮箱。 */
  receiver?: string | null;
  /** 渠道：Screen（默认）/ Email / Print。 */
  channel?: string | null;
  /** 是否已通过发送前二次确认；false（默认）只返回预览，不投递。 */
  confirmed?: boolean;
  /** 主题与正文语言。 */
  language?: string | null;
}

/** 报告收件人（后端 ReportRecipientDto）。 */
export interface ReportRecipientDto {
  name: string;
  email: string | null;
  isPrimary: boolean;
}

/** 报告发送回执（后端 ReportSendResultDto；确认发送后已落 SendLog）。 */
export interface ReportSendResultDto {
  orderId: number;
  orderNo: string;
  sentAt: string;
  receiver: string | null;
  channel: string;
  /** 主题（预览时展示）。 */
  subject: string | null;
  message: string;
  /** 是否需要二次确认（true 表示本次只预检）。 */
  needsConfirm: boolean;
  /** 是否具备发送条件（收件人可解析）。 */
  canSend: boolean;
  /** 是否发送成功。 */
  success: boolean;
  recipients: ReportRecipientDto[];
  /** 发送日志编号，未投递为 0。 */
  logId: number;
  /** Success / Fail（未投递为 null）。 */
  status: string | null;
  report: InspectionReportDto;
}

/* ===================== GET /api/workbench/summary（工作台，C1） ===================== */

/**
 * 工作台汇总（后端 WorkbenchSummaryDto）。
 * 判定口径由后端 WorkbenchService 统一：待检/检验中/草稿/待审核按 Status 计数，
 * 本周不合格按 Disposition=Reject 且创建时间在周一之后，待发送报告为已完成但无成功发送记录。
 */
export interface WorkbenchSummaryDto {
  /** 待检（已建单、未开始录入）。 */
  pending: number;
  /** 检验中。 */
  inProgress: number;
  /** 草稿（可续录）。 */
  draft: number;
  /** 待审核（系统已判定、等人工处置结论）。 */
  review: number;
  /** 本周不合格批次（拒收口径，周一为起点）。 */
  weekReject: number;
  /** 待发送报告（已完成且从未发送成功）。 */
  unsentReport: number;
  /** 服务端时间 yyyy-MM-dd HH:mm:ss（页面显示「数据截至」，避免前端时钟偏差）。 */
  serverTime: string;
}

/* ===================== GET /api/stats/overview（统计分析，B4） ===================== */

/** 统计查询条件（后端 GET /api/stats/overview 的 query 参数）。 */
export interface StatsQueryDto {
  /** 起始日期 yyyy-MM-dd（含）；省略取截止日前 30 天。 */
  dateFrom?: string | null;
  /** 截止日期 yyyy-MM-dd（含）；省略取今天。 */
  dateTo?: string | null;
  /** 时间维度 day / week / month，默认 day。 */
  dimension?: string | null;
  /** 排行榜条数 1~50，默认 10。 */
  top?: number;
}

/** 统计概览（后端 StatsOverviewDto）。 */
export interface StatsOverviewDto {
  dateFrom: string;
  dateTo: string;
  dimension: string;
  summary: StatsSummaryDto;
  /** 时间趋势（区间内空档已补 0，折线不断）。 */
  trend: TrendPointDto[];
  /** 供应商排行（按批次数倒序）。 */
  bySupplier: RankItemDto[];
  /** 物料排行（按批次数倒序）。 */
  byItem: RankItemDto[];
}

/** 总体指标；合格率分母只含已出结论批次。 */
export interface StatsSummaryDto {
  /** 区间内检验单总数（含未出结论，仅看总量）。 */
  total: number;
  /** 已出结论批次数（合格率分母）。 */
  judged: number;
  accept: number;
  reject: number;
  /** 让步接收（计入不合格，单列）。 */
  concession: number;
  /** 批次合格率 0~1。 */
  acceptRate: number;
  /** 不合格率 0~1（拒收 + 特采）。 */
  rejectRate: number;
  /** 复检批次（InspectCount > 1）。 */
  recheck: number;
}

/** 趋势点。 */
export interface TrendPointDto {
  /** 桶键：yyyy-MM-dd（日/周起点）或 yyyy-MM（月）。 */
  period: string;
  total: number;
  accept: number;
  reject: number;
  concession: number;
  /** 该期合格率 0~1。 */
  acceptRate: number;
}

/** 排行项（供应商 / 物料共用）；主数据缺失时 name 为 null。 */
export interface RankItemDto {
  code: string;
  name: string | null;
  total: number;
  accept: number;
  reject: number;
  concession: number;
  acceptRate: number;
}

/* ===================== GET /api/stats/defect-pareto（缺陷分析，C-11） ===================== */

/**
 * 缺陷分析结果（后端 DefectAnalysisDto）。
 *
 * 口径：只统计**已出结论**批次（接受/拒收/让步）的缺陷记录，按检验单创建时间归期；
 * 计数单位是「不合格件记录」（同一批 3 件划伤记 3 条），不是批次数。
 * Pareto 的占比分母是 codedDefects（已选类型的记录数），未选类型的单列成 uncodedRate，
 * 因为现场常常只写文字不点下拉，若把未分类塞进分母，累计曲线永远到不了 100%。
 */
export interface DefectAnalysisDto {
  dateFrom: string;
  dateTo: string;
  /** 纳入统计的已出结论批次数。 */
  judgedOrders: number;
  /** 不合格件记录总数（含未分类）。 */
  totalDefects: number;
  /** 已选缺陷类型的记录数（Pareto 分母）。 */
  codedDefects: number;
  /** 未选缺陷类型的记录数。 */
  uncodedDefects: number;
  /** 未分类占比 0~1（数据质量信号）。 */
  uncodedRate: number;
  /** 出现过的缺陷类型个数（截断前）。 */
  defectKinds: number;
  /** Pareto（按件数降序，已按 top 截断）。 */
  byDefect: DefectParetoItemDto[];
  /** 按归属类别分布（含 Unknown）。 */
  byCategory: DefectCategoryStatDto[];
  /** 关键项不合格 Top N（按涉及批次数降序）。 */
  keyItemFails: KeyItemFailStatDto[];
}

/** Pareto 项。 */
export interface DefectParetoItemDto {
  defectCode: string;
  /** 字典缺失时回落为编码。 */
  defectName: string;
  /** 归属类别（Visual / Dimension / Function / Material）。 */
  category: string | null;
  /** 不合格件记录数。 */
  count: number;
  /** 占已分类总数的比例 0~1。 */
  share: number;
  /** 累计占比 0~1（帕累托折线）。 */
  cumulativeShare: number;
}

/** 缺陷归属类别分布项；Unknown 表示字典里查不到。 */
export interface DefectCategoryStatDto {
  category: string;
  count: number;
}

/** 关键项不合格统计项。 */
export interface KeyItemFailStatDto {
  inspectItemCode: string | null;
  itemName: string | null;
  /** 涉及批次数（去重）。 */
  failOrders: number;
  /** 不合格项次数。 */
  failItems: number;
  /** 关键项依据（最近一条非空）。 */
  basis: string | null;
}

/* ===================== /api/integration-log（接口日志 + 手工重放，B1 / P2-5） ===================== */

/** 接口日志查询条件（后端 IntegrationLogQueryDto；时间窗口默认近 7 天、上限 90 天）。 */
export interface IntegrationLogQueryDto {
  /** 接口名（精确，如 Integration.Suppliers）。 */
  apiName?: string | null;
  /** 调用方账号（精确）。 */
  appId?: string | null;
  /** 请求路径（模糊）。 */
  path?: string | null;
  /** 结果：Success / Fail。 */
  result?: string | null;
  /** 调用时间起（含），yyyy-MM-dd。 */
  dateFrom?: string | null;
  /** 调用时间止（不含），yyyy-MM-dd。 */
  dateTo?: string | null;
  /** 是否只看重放调用；null 不限。 */
  isReplay?: boolean | null;
  pageIndex?: number;
  pageSize?: number;
}

/** 接口日志列表项（后端 IntegrationLogItemDto）。 */
export interface IntegrationLogItemDto {
  id: number;
  apiName: string;
  /** 请求路径（含查询串）。 */
  requestPath: string;
  httpMethod: string;
  appId: string | null;
  callerIp: string | null;
  callTime: string;
  elapsedMs: number;
  /** Success / Fail。 */
  result: string;
  statusCode: number;
  isReplay: boolean;
  /** 重放源日志编号（0＝原始调用）。 */
  sourceLogId: number;
  operator: string | null;
  /** 入参（脱敏截断，仅展示）。 */
  requestBody: string | null;
  /** 出参摘要 / 异常信息。 */
  responseBody: string | null;
  /** 是否保存了完整入参、可重放。 */
  canReplay: boolean;
}

/** 接口日志详情（后端 IntegrationLogDetailDto；含重放链）。 */
export interface IntegrationLogDetailDto {
  log: IntegrationLogItemDto;
  replays: IntegrationLogItemDto[];
}

/** 重放结果（后端 IntegrationLogReplayResultDto）。 */
export interface IntegrationLogReplayResultDto {
  sourceLogId: number;
  newLogId: number;
  success: boolean;
  statusCode: number;
  message: string;
}

/* ===================== /api/supplier-contact（供应商联系人，C2） ===================== */

/** 联系人看板（后端 SupplierContactBoardDto）。 */
export interface SupplierContactBoardDto {
  serverTime: string;
  /** 供应商命中总数（分页前）。 */
  totalCount: number;
  /** 当前页码，从 1 开始。 */
  pageIndex: number;
  /** 当前页大小。 */
  pageSize: number;
  /** 供应商列表（当前页，含联系人统计）。 */
  suppliers: SupplierContactSupplierDto[];
  /** 当前选中供应商的联系人；未选中时为空。 */
  contacts: SupplierContactItemDto[];
}

/** 供应商 + 联系人统计。 */
export interface SupplierContactSupplierDto {
  supplierCode: string;
  name: string | null;
  contactCount: number;
  enabledCount: number;
  primaryName: string;
  primaryEmail: string;
  /** 是否有可用主联系人（启用且有邮箱）；false 时报告发送解析不到收件人。 */
  hasUsablePrimary: boolean;
}

/** 联系人行。 */
export interface SupplierContactItemDto {
  id: number;
  supplierCode: string;
  contactName: string;
  email: string | null;
  phone: string | null;
  isPrimary: boolean;
  enable: boolean;
  createUserName: string | null;
  createTime: string;
  updateUserName: string | null;
  updateTime: string;
}

/** 联系人保存请求（id=0 新增）。 */
export interface SupplierContactSaveDto {
  id: number;
  supplierCode: string;
  contactName: string;
  email?: string | null;
  phone?: string | null;
  isPrimary?: boolean;
  enable?: boolean;
}

/** 联系人保存结果。 */
export interface SupplierContactSaveResultDto {
  contact: SupplierContactItemDto;
  /** 附带说明：自动设主联系人、原主已取消、主联系人已移交等。 */
  message: string | null;
}

/** 联系人删除结果。 */
export interface SupplierContactDeleteResultDto {
  message: string;
}

/* ===================== /api/change-log（变更日志，C3 / FR-11） ===================== */

/** 变更日志查询条件（后端 ChangeLogQueryDto；时间窗口默认近 7 天）。 */
export interface ChangeLogQueryDto {
  /** 对象类型（精确，如 InspectionOrder）。 */
  objectType?: string | null;
  /** 对象 Id（精确；检验单为数字 Id，料号用 ItemCode）。 */
  objectId?: string | null;
  /** 字段名（精确；`*` 表示整对象事件）。 */
  fieldName?: string | null;
  /** 操作人（模糊）。 */
  operator?: string | null;
  /** 操作时间起（含），yyyy-MM-dd。 */
  dateFrom?: string | null;
  /** 操作时间止（不含），yyyy-MM-dd。 */
  dateTo?: string | null;
  pageIndex?: number;
  pageSize?: number;
}

/** 变更日志行。 */
export interface ChangeLogItemDto {
  id: number;
  objectType: string;
  objectId: string;
  /** 字段名；`*` 表示整对象事件（如删除）。 */
  fieldName: string;
  oldValue: string | null;
  newValue: string | null;
  operator: string | null;
  operateTime: string;
  ip: string | null;
}

/** 筛选项：对象类型与各类型的留痕字段（后端给，避免前端硬编码）。 */
export interface ChangeLogOptionsDto {
  objectTypes: string[];
  fields: Record<string, string[]>;
}

/* ===================== /api/rectification（轻量整改，C-10） ===================== */

/** 整改状态。 */
export type RectificationStatus = 'Open' | 'Closed';

/** 整改验证结论：Pending 尚未验证。 */
export type RectificationVerifyResult = 'Pending' | 'Pass' | 'Fail';

/** 整改记录行。 */
export interface RectificationDto {
  id: number;
  orderId: number;
  /** 检验单号（快照）。 */
  orderNo: string;
  rcNumber: string;
  rcLineNo: number;
  supplierCode: string;
  itemCode: string;
  /** 原因分析（必填）。 */
  cause: string;
  /** 临时措施。 */
  interimAction: string | null;
  /** 长期措施。 */
  longTermAction: string | null;
  owner: string | null;
  /** 要求完成日期，yyyy-MM-ddTHH:mm:ss。 */
  dueDate: string | null;
  status: RectificationStatus;
  /** 验证批号：哪一批货验证的整改效果。 */
  verifyBatchNo: string | null;
  verifyResult: RectificationVerifyResult;
  verifyDate: string | null;
  verifyRemark: string | null;
  createUserName: string | null;
  createTime: string;
  updateUserName: string | null;
  updateTime: string;
}

/** 整改登记请求（id=0 或省略为新增）。 */
export interface RectificationSaveDto {
  id?: number;
  orderId: number;
  cause: string;
  interimAction?: string | null;
  longTermAction?: string | null;
  owner?: string | null;
  /** yyyy-MM-dd。 */
  dueDate?: string | null;
}

/** 整改验证请求（「下批验证」这一步）。 */
export interface RectificationVerifyDto {
  /** 验证批号（必填，≤50）。 */
  verifyBatchNo: string;
  /** Pass 闭环 / Fail 继续跟踪。 */
  result: Exclude<RectificationVerifyResult, 'Pending'>;
  remark?: string | null;
}

/** 某张单 / 某个 RC 行的整改列表（顺带回检验单摘要）。 */
export interface RectificationListDto {
  orderId: number;
  orderNo: string;
  /** 仅 pending 端点回填。 */
  rcNumber: string | null;
  rcLineNo: number;
  /** 整批结论：只有 Reject / Concession 才允许新增整改。 */
  disposition: string | null;
  /** 单据是否已锁定（已审核）；只作提示，不阻止登记整改。 */
  isLocked: boolean;
  items: RectificationDto[];
}

/* ===================== /api/Basics/ItemMaster（料号分类与模板，2026-12-08） ===================== */
/*
 * 走的是「自建运维页」端点族：统一返回 { code, message, data }，code=0 才是成功，
 * 业务错误（如「外观检验模板必选」）也用 200 + code=400 表达，所以调用方必须判 code。
 */

/** 运维端点统一返回体。 */
export interface OpsResponse<T> {
  code: number;
  message: string | null;
  data?: T;
  traceId?: string;
}

/** 产品分类下拉项（只下发启用的分类）。 */
export interface ItemCategoryOptionDto {
  id: number;
  name: string;
}

/** 可绑定的模板版本（只下发「已发布 + 启用」）。 */
export interface PlanChoiceDto {
  id: number;
  planCode: string;
  category: Category;
  version: number;
  title: string;
}

/** 料号行（物料主数据 + 三张模板指针 + 产品分类）。 */
export interface ItemMasterAdminRowDto {
  id: number;
  itemCode: string;
  itemName: string | null;
  specification: string | null;
  unit: string | null;
  defaultSupplierCode: string | null;
  /** LN 物料组编码：ERP/OA 同步下发、页面只读展示（不可手工修改）。 */
  itemGroup?: string | null;
  categoryId: number;
  categoryName: string | null;
  defaultVisualPlanId: number;
  defaultDimensionPlanId: number;
  defaultFunctionPlanId: number;
  /** 已解析的模板标题（料号例外 → 分类默认；冻结版本照样有标题，指向已删方案时为「方案#id」）。 */
  visualPlanTitle?: string | null;
  dimensionPlanTitle?: string | null;
  functionPlanTitle?: string | null;
  enable: boolean;
}

/** 料号分类与模板页整屏数据。 */
export interface ItemMasterAdminBoardDto {
  /** 料号：只含当前页（服务端分页，2026-12-09 起）。 */
  items: ItemMasterAdminRowDto[];
  categories: ItemCategoryOptionDto[];
  plans: PlanChoiceDto[];
  /** 是否可编辑模板槽位（由后端按权限算，前端只做显隐）。 */
  canBindPlans: boolean;
  /** 符合条件的料号总数（分页器用）。 */
  totalCount: number;
  pageIndex: number;
  pageSize: number;
  /** 未分类料号数（全量口径，不是当页）。 */
  uncategorizedCount: number;
  /** 缺外观模板的料号数（全量口径，不是当页）。 */
  missingVisualCount: number;
}

/** 料号基础字段与分类保存体（与后端 ItemMasterFormDto 对齐）。 */
export interface ItemMasterSaveDto {
  id?: number;
  itemCode: string;
  itemName?: string | null;
  specification?: string | null;
  unit?: string | null;
  defaultSupplierCode?: string | null;
  categoryId: number;
  enable: boolean;
}

/** 单条模板槽位绑定变更。 */
export interface PlanBindingChangeDto {
  itemCode: string;
  category: Category;
  planId: number;
}
