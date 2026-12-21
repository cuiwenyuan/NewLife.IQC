import { beforeEach, describe, expect, it, vi } from 'vitest';
import { createPinia, setActivePinia } from 'pinia';

// Element Plus 在这里只当「提示出口」用：断言调没调、调了什么文案，不关心它怎么渲染。
const el = vi.hoisted(() => ({
  success: vi.fn(),
  error: vi.fn(),
  warning: vi.fn(),
  info: vi.fn(),
}));
vi.mock('element-plus', () => ({ ElMessage: el }));

// 只替换真正会发请求的两个 api 模块，其余保持真实（本次用例不触发它们）。
const api = vi.hoisted(() => ({
  getDefects: vi.fn(),
  reviewDisposition: vi.fn(),
  getGaugeOptions: vi.fn(),
}));
vi.mock('../api/defect', () => ({ getDefects: api.getDefects }));
// applyReceiptLine 会顺带取该物料的检验方案，这里给个「未配置」分支即可，不影响批号断言
vi.mock('../api/inspectPlan', () => ({ getInspectPlan: vi.fn().mockResolvedValue(null) }));
vi.mock('../api/disposition', () => ({ reviewDisposition: api.reviewDisposition }));
vi.mock('../api/gauge', () => ({ getGaugeOptions: api.getGaugeOptions }));
// 续录回填会顺带拉缺规格预检；桩掉避免 jsdom 发真实 XHR 打噪声（失败本身被 store 静默降级，不影响断言）
vi.mock('../api/dimensionSpec', async (importOriginal) => {
  const actual: any = await importOriginal();
  return { ...actual, getMissingSpecs: vi.fn().mockResolvedValue({ missing: [] }) };
});

// 录入页开关（尺寸实测值默认填标准值）与详情回填：只替换这两个导出，其余保持真实实现
const orderApi = vi.hoisted(() => ({
  getEntryOptions: vi.fn(),
  getInspectionOrder: vi.fn(),
}));
vi.mock('../api/inspectionOrder', async (importOriginal) => {
  const actual: any = await importOriginal();
  return {
    ...actual,
    getEntryOptions: orderApi.getEntryOptions,
    getInspectionOrder: orderApi.getInspectionOrder,
  };
});

import { useInspectionStore } from '../stores/inspection';
import type { DefectItemDto, OrderSubmitResultDto, ReceiptLookupDto, ReceiptLookupLineDto } from '../types/api';

/** 造一个「已提交、待审核」的结果，review() 只认 orderId。 */
function submitResult(): OrderSubmitResultDto {
  return { orderId: 42, orderNo: 'IQC-2026-0042', disposition: 'Review' } as OrderSubmitResultDto;
}

describe('检验录入 store：包装与标识模板', () => {
  beforeEach(() => {
    setActivePinia(createPinia());
    vi.clearAllMocks();
  });

  it('首次带入 5 个固定检查项，全部为自由项（不挂检验项目编码）', () => {
    const store = useInspectionStore();

    const added = store.addPackagingTemplate();

    expect(added).toBe(5);
    expect(store.items).toHaveLength(5);
    expect(store.items.every((i) => i.inspectItemCode === null)).toBe(true);
    expect(store.items.every((i) => i.category === 'Visual')).toBe(true);
  });

  it('重复点击不重复带入（按项目名去重，第二次新增 0 项）', () => {
    const store = useInspectionStore();

    store.addPackagingTemplate();
    const second = store.addPackagingTemplate();

    expect(second).toBe(0);
    expect(store.items).toHaveLength(5);
    // 模板项名称互不重复，否则会一部分被去重吃掉
    const names = store.items.map((i) => i.itemName.trim());
    expect(new Set(names).size).toBe(names.length);
  });

  it('已有同名检查项时跳过，只在原单上补缺的那几项', () => {
    const store = useInspectionStore();
    store.addPackagingTemplate();
    // 手工再删掉一项，模拟检验员认为该项不适用
    store.items.splice(0, 1);

    const added = store.addPackagingTemplate();

    expect(added).toBe(1);
    expect(store.items).toHaveLength(5);
  });
});

describe('检验录入 store：让步边界随单走', () => {
  beforeEach(() => {
    setActivePinia(createPinia());
    vi.clearAllMocks();
  });

  it('reset 清空四个让步边界字段，避免上一单的范围跟着下一单提交', () => {
    const store = useInspectionStore();
    store.concessionScope = 'PO-1001 / 200 件';
    store.isolationRequired = true;
    store.extraVerification = '全检尺寸';
    store.supplierActionRequired = true;
    store.rcNumber = 'RC-OLD-001';

    store.reset();

    expect(store.concessionScope).toBe('');
    expect(store.isolationRequired).toBe(false);
    expect(store.extraVerification).toBe('');
    expect(store.supplierActionRequired).toBe(false);
    expect(store.rcNumber).toBe('');
  });

  it('让步接收缺批准人时前端先拦，不发请求', async () => {
    const store = useInspectionStore();
    store.result = submitResult();
    store.disposition = 'deviation';
    store.concessionScope = 'PO-1001 / 200 件';

    await store.review();

    expect(el.warning).toHaveBeenCalledWith('让步接收必须填写批准人');
    expect(api.reviewDisposition).not.toHaveBeenCalled();
  });

  it('让步接收缺让步范围时前端先拦，不发请求', async () => {
    const store = useInspectionStore();
    store.result = submitResult();
    store.disposition = 'deviation';
    store.approver = '张主管';

    await store.review();

    expect(el.warning).toHaveBeenCalledWith('让步接收必须填写让步范围（订单号 / 数量）');
    expect(api.reviewDisposition).not.toHaveBeenCalled();
  });

  it('让步接收齐全时四个边界字段随请求提交', async () => {
    const store = useInspectionStore();
    api.reviewDisposition.mockResolvedValue({ orderId: 42, disposition: 'Concession' });
    store.result = submitResult();
    store.disposition = 'deviation';
    store.approver = '张主管';
    store.concessionScope = '  PO-1001 / 200 件  ';
    store.isolationRequired = true;
    store.extraVerification = '全检尺寸';
    store.supplierActionRequired = true;

    await store.review();

    expect(api.reviewDisposition).toHaveBeenCalledTimes(1);
    const payload = api.reviewDisposition.mock.calls[0][1];
    expect(payload).toMatchObject({
      disposition: 'Concession',
      approver: '张主管',
      concessionScope: 'PO-1001 / 200 件', // 已去空格
      isolationRequired: true,
      extraVerification: '全检尺寸',
      supplierActionRequired: true,
    });
  });

  it('改为接受处置时四个边界字段一律置空（后端再清一次，双保险）', async () => {
    const store = useInspectionStore();
    api.reviewDisposition.mockResolvedValue({ orderId: 42, disposition: 'Accept' });
    store.result = submitResult();
    store.disposition = 'accept';
    // 故意留着上一次让步填的值：不改掉就会把特采边界带到接收单上
    store.concessionScope = 'PO-1001 / 200 件';
    store.isolationRequired = true;
    store.extraVerification = '全检尺寸';
    store.supplierActionRequired = true;

    await store.review();

    const payload = api.reviewDisposition.mock.calls[0][1];
    expect(payload).toMatchObject({
      disposition: 'Accept',
      concessionScope: null,
      isolationRequired: false,
      extraVerification: null,
      supplierActionRequired: false,
    });
  });
});

describe('检验录入 store：缺陷类型字典', () => {
  beforeEach(() => {
    setActivePinia(createPinia());
    vi.clearAllMocks();
  });

  it('只请求一次，重复进入页面不重复拉字典', async () => {
    const dict: DefectItemDto[] = [{ defectCode: 'SCR', defectName: '划伤', category: 'Visual' }];
    api.getDefects.mockResolvedValue(dict);
    const store = useInspectionStore();

    await store.loadDefects();
    await store.loadDefects();

    expect(api.getDefects).toHaveBeenCalledTimes(1);
    expect(store.defects).toHaveLength(1);
    expect(store.defectsLoaded).toBe(true);
  });

  it('拉取失败时给空字典且不抛异常，下次进入仍可重试', async () => {
    api.getDefects.mockRejectedValue(new Error('network'));
    const warn = vi.spyOn(console, 'warn').mockImplementation(() => {});
    const store = useInspectionStore();

    await expect(store.loadDefects()).resolves.toBeUndefined();

    expect(store.defects).toHaveLength(0);
    expect(store.defectsLoaded).toBe(false); // 没置已加载，才能重试

    api.getDefects.mockResolvedValue([{ defectCode: 'SCR', defectName: '划伤', category: 'Visual' }]);
    await store.loadDefects();

    expect(api.getDefects).toHaveBeenCalledTimes(2);
    expect(store.defectsLoaded).toBe(true);
    warn.mockRestore();
  });
});

describe('检验录入 store：生产批号（C-9）', () => {
  beforeEach(() => {
    setActivePinia(createPinia());
    vi.clearAllMocks();
  });

  /** 造一行可带入的收货单（未建单、未作废）。 */
  function receiptLine(productionBatchNo: string | null) {
    const receipt: ReceiptLookupDto = {
      rcNumber: 'RC-2026-0001',
      poNumber: 'PO-1',
      supplierCode: 'S001',
      supplierName: '测试供应商',
      receivedQty: 10,
      receiptDate: '2026-11-22T09:00:00',
      status: 'Pending',
      lines: [],
    };
    const line: ReceiptLookupLineDto = {
      rcLineNo: 1,
      poNumber: 'PO-1',
      poLineNo: '10',
      sequenceNo: 1,
      itemCode: 'M001',
      itemName: '测试物料',
      productionBatchNo,
      orderQty: 10,
      receivedQty: 10,
      inspectCount: 0,
      hasInspectionOrder: false,
      existingOrderNo: null,
      hasFrozenPlan: false,
    };
    return { receipt, line };
  }

  it('收货行带批号时随行带入，并随提交 DTO 上送', async () => {
    const store = useInspectionStore();
    const { receipt, line } = receiptLine('L20261122A');

    const ok = await store.applyReceiptLine(line, receipt);

    expect(ok).toBe(true);
    expect(store.productionBatchNo).toBe('L20261122A');
    expect(store.buildSubmitDto().productionBatchNo).toBe('L20261122A');
  });

  it('收货行没带批号时留空（不写 undefined），检验员可手填后再提交', async () => {
    const store = useInspectionStore();
    const { receipt, line } = receiptLine(null);

    await store.applyReceiptLine(line, receipt);

    expect(store.productionBatchNo).toBe('');
    expect(store.buildSubmitDto().productionBatchNo).toBeNull();

    store.productionBatchNo = '  L-MANUAL  ';
    expect(store.buildSubmitDto().productionBatchNo).toBe('L-MANUAL'); // 提交前 trim
  });

  it('解除带入锁定与 reset 都会清空批号，避免挂到下一张单上', async () => {
    const store = useInspectionStore();
    const { receipt, line } = receiptLine('L20261122A');
    await store.applyReceiptLine(line, receipt);

    store.clearReceiptSelection();
    expect(store.productionBatchNo).toBe('');

    store.productionBatchNo = 'L-STALE';
    store.reset();
    expect(store.productionBatchNo).toBe('');
  });
});

describe('检验录入 store：抽检件数（性能默认 0）', () => {
  beforeEach(() => {
    setActivePinia(createPinia());
    vi.clearAllMocks();
  });

  it('性能默认件数为 0，外观/尺寸保持 5/3', () => {
    const store = useInspectionStore();
    expect(store.counts).toEqual({ Visual: 5, Dimension: 3, Function: 0 });
  });

  it('setCount 允许设为 0（该类不检），负数钳制为 0', () => {
    const store = useInspectionStore();

    store.setCount('Function', 0);
    expect(store.counts.Function).toBe(0);

    store.setCount('Function', -3);
    expect(store.counts.Function).toBe(0);
  });

  it('进入阶段三时，件数为 0 的类别其选中项自动取消勾选（不落 0 件检验项）', () => {
    const store = useInspectionStore();
    store.stage = 2;

    // 模拟要检性能的用户路径：先把件数调到 >0 再加项（默认 0 时加项不会选中）
    store.setCount('Function', 2);
    store.addCustomItem('Function', '扭力测试', null);
    const fnItem = store.items.find((i) => i.category === 'Function')!;
    expect(fnItem.selected).toBe(true);

    store.setCount('Function', 0);
    store.beginEntry();

    expect(store.stage).toBe(3);
    expect(fnItem.selected).toBe(false);
    expect(store.values[fnItem.uid]).toBeUndefined();
    // 外观/尺寸件数 > 0 不受影响
    const visualItem = store.items.find((i) => i.category === 'Visual')!;
    expect(visualItem?.selected ?? true).toBe(true);
  });

  it('件数改为 0 时立即取消该类已勾选项（不必等到进入阶段三）', () => {
    const store = useInspectionStore();
    store.stage = 2;

    store.setCount('Function', 2);
    store.addCustomItem('Function', '高压测试', null);
    const fnItem = store.items.find((i) => i.category === 'Function')!;
    expect(fnItem.selected).toBe(true);

    store.setCount('Function', 0);
    expect(fnItem.selected).toBe(false);
    expect(store.values[fnItem.uid]).toBeUndefined();
  });

  it('件数为 0 时新增该类自定义项不会处于勾选状态', () => {
    const store = useInspectionStore();
    store.stage = 2;
    store.setCount('Function', 0);

    store.addCustomItem('Function', '扭力测试', null);
    const fnItem = store.items.find((i) => i.itemName === '扭力测试')!;
    expect(fnItem.selected).toBe(false);
  });
});

describe('检验录入 store：缺规格就地补录并入（Doc/18 P2）', () => {
  beforeEach(() => {
    setActivePinia(createPinia());
    vi.clearAllMocks();
  });

  const quickRows = [
    {
      inspectItemCode: 'IT-DIM-30',
      itemName: '长度 / 宽度',
      equipment: '卡尺',
      stdValue: 50,
      upperLimit: 50.1,
      lowerLimit: 49.9,
      unit: 'mm',
    },
    {
      inspectItemCode: 'IT-DIM-32',
      itemName: '外径',
      equipment: '外径千分尺',
      stdValue: 10,
      upperLimit: 10.05,
      lowerLimit: 9.95,
      unit: 'mm',
    },
  ];

  it('补录成功后并入检验项：带完整规格快照、FromPlan 来源、默认勾选，并清空待补清单', () => {
    const store = useInspectionStore();
    store.stage = 2;
    store.setCount('Dimension', 3);
    // 模拟「方案宽松解析后留下待补清单」
    (store as any).missingSpecs.push(
      { inspectItemCode: 'IT-DIM-30', itemName: '长度 / 宽度', equipment: '卡尺' },
      { inspectItemCode: 'IT-DIM-32', itemName: '外径', equipment: '外径千分尺' },
    );

    store.applyQuickAddedItems(quickRows);

    expect(store.missingSpecs).toHaveLength(0);
    expect(store.items).toHaveLength(2);
    const len = store.items.find((i) => i.inspectItemCode === 'IT-DIM-30')!;
    expect(len.category).toBe('Dimension');
    expect(len.source).toBe('FromPlan');
    expect(len.selected).toBe(true);
    expect(len.stdValue).toBe(50);
    expect(len.upperLimit).toBe(50.1);
    expect(len.lowerLimit).toBe(49.9);
    expect(len.equipment).toBe('卡尺');
    // stage=2 且件数 3 → 并入即重建网格
    expect(store.values[len.uid]).toHaveLength(3);
  });

  it('重复并入同一项目码会被跳过（防重复点击堆叠）', () => {
    const store = useInspectionStore();
    store.stage = 2;
    store.setCount('Dimension', 3);

    store.applyQuickAddedItems(quickRows);
    const countAfterFirst = store.items.length;
    store.applyQuickAddedItems(quickRows);

    expect(store.items).toHaveLength(countAfterFirst);
  });

  it('件数为 0（该类不检）时并入项自动取消勾选，不出现「已选 0 件却勾着项」的矛盾状态', () => {
    const store = useInspectionStore();
    store.stage = 2;
    store.setCount('Dimension', 0);

    store.applyQuickAddedItems(quickRows);

    expect(store.items).toHaveLength(2);
    expect(store.items.every((i) => !i.selected)).toBe(true);
    expect(Object.keys(store.values)).toHaveLength(0);
  });
});

describe('检验录入 store：量具台账联动（Doc/19）', () => {
  beforeEach(() => {
    setActivePinia(createPinia());
    vi.clearAllMocks();
  });

  const gaugeOption = {
    gaugeCode: 'G-001',
    name: '卡尺',
    range: '0-150mm',
    nextCalibrationDate: '2026-12-30T00:00:00',
    calState: 'valid' as const,
  };

  it('提交装配：检具文本命中台账量具时反查 gaugeCode 随快照提交', async () => {
    const store = useInspectionStore();
    api.getGaugeOptions.mockResolvedValue([gaugeOption]);
    await store.loadGaugeOptions();
    store.rcNumber = 'RC-G1';
    store.rcLineNo = 1;
    store.itemCode = 'M001';

    store.addDimensionItem({ name: '孔径', stdValue: 10, upperDev: 0.1, lowerDev: 0.1, unit: 'mm', equipment: '卡尺' });
    const dto = store.buildSubmitDto();

    expect(dto.items[0].equipment).toBe('卡尺');
    expect(dto.items[0].gaugeCode).toBe('G-001');
  });

  it('提交装配：手输检具不在台账时 gaugeCode 为 null（不做校准校验，与改造前等价）', async () => {
    const store = useInspectionStore();
    api.getGaugeOptions.mockResolvedValue([gaugeOption]);
    await store.loadGaugeOptions();
    store.rcNumber = 'RC-G2';
    store.rcLineNo = 1;
    store.itemCode = 'M001';

    store.addDimensionItem({ name: '孔径', stdValue: 10, upperDev: 0.1, lowerDev: 0.1, unit: 'mm', equipment: '某把旧卡尺' });
    const dto = store.buildSubmitDto();

    expect(dto.items[0].gaugeCode).toBeNull();
  });

  it('量具下拉拉取失败静默降级：不抛错、下拉为空，提交不带 gaugeCode', async () => {
    const store = useInspectionStore();
    api.getGaugeOptions.mockRejectedValue(new Error('network'));
    await store.loadGaugeOptions();

    store.rcNumber = 'RC-G3';
    store.rcLineNo = 1;
    store.itemCode = 'M001';
    store.addDimensionItem({ name: '孔径', stdValue: 10, upperDev: 0.1, lowerDev: 0.1, unit: 'mm', equipment: '卡尺' });
    const dto = store.buildSubmitDto();

    expect(store.gaugeOptions).toHaveLength(0);
    expect(dto.items[0].gaugeCode).toBeNull();
  });
});

/**
 * 尺寸实测值默认填标准值（2026-12-11）：
 * 开关来自后端系统参数，开启后尺寸格预填标准值并标 Default，
 * 人工改动转 Manual，未录（None）回填必须还原成空——否则续录会显示 0 且被判超差。
 */
describe('检验录入 store：尺寸默认填标准值（系统开关）', () => {
  beforeEach(() => {
    setActivePinia(createPinia());
    vi.clearAllMocks();
    orderApi.getEntryOptions.mockResolvedValue({ prefillMeasureValue: true });
  });

  /** 造一个尺寸项并进入阶段三（网格由 beginEntry 构造）。 */
  function dimensionStore(stdValue = 10) {
    const store = useInspectionStore();
    store.rcNumber = 'RC-P1';
    store.setCount('Dimension', 3);
    store.addDimensionItem({
      name: '孔径',
      stdValue,
      upperDev: 0.1,
      lowerDev: 0.1,
      unit: 'mm',
      equipment: '卡尺',
    });
    const item = store.items.find((i) => i.category === 'Dimension')!;
    return { store, item };
  }

  it('开关开启：进入录入后尺寸格按标准值预填并标记 Default', async () => {
    const { store, item } = dimensionStore(10);
    await store.loadEntryOptions();
    store.beginEntry();

    const cells = store.values[item.uid];
    expect(cells).toHaveLength(3);
    expect(cells.every((c) => c.measureValue === 10)).toBe(true);
    expect(cells.every((c) => c.valueSource === 'Default')).toBe(true);
  });

  it('开关关闭：留空手填（与改造前行为一致）', async () => {
    orderApi.getEntryOptions.mockResolvedValue({ prefillMeasureValue: false });
    const { store, item } = dimensionStore(10);
    await store.loadEntryOptions();
    store.beginEntry();

    const cells = store.values[item.uid];
    expect(cells.every((c) => c.measureValue == null)).toBe(true);
    expect(cells.every((c) => c.valueSource === null)).toBe(true);
  });

  it('开关接口失败：降级为不预填（拿不到开关绝不放行）', async () => {
    orderApi.getEntryOptions.mockRejectedValue(new Error('network'));
    const { store, item } = dimensionStore(10);
    await store.loadEntryOptions();
    store.beginEntry();

    expect(store.prefillMeasureValue).toBe(false);
    expect(store.values[item.uid].every((c) => c.measureValue == null)).toBe(true);
  });

  it('人工改值转 Manual；清空回到未录（不再标来源）', async () => {
    const { store, item } = dimensionStore(10);
    await store.loadEntryOptions();
    store.beginEntry();

    store.setPieceValue(item.uid, 1, '10.02');
    const cell = store.values[item.uid][0];
    expect(cell.measureValue).toBe(10.02);
    expect(cell.valueSource).toBe('Manual');

    store.setPieceValue(item.uid, 1, '');
    expect(cell.measureValue).toBeNull();
    expect(cell.valueSource).toBeNull();
  });

  it('已勾 N/A 的件不预填（N/A 就是没测，不该有值）', async () => {
    orderApi.getEntryOptions.mockResolvedValue({ prefillMeasureValue: false });
    const { store, item } = dimensionStore(10);
    await store.loadEntryOptions();
    store.beginEntry();
    store.setPieceNa(item.uid, 1, true);

    // 开关改为打开并重建网格（模拟件数变化/重进页面）
    store.prefillMeasureValue = true;
    store.ensureGrid();

    expect(store.values[item.uid][0].measureValue).toBeNull();
    expect(store.values[item.uid][0].valueSource).toBeNull();
    expect(store.values[item.uid][1].measureValue).toBe(10);
  });

  it('一键填标准值与清空：作用于所有已选尺寸项，跳过 N/A', async () => {
    orderApi.getEntryOptions.mockResolvedValue({ prefillMeasureValue: false });
    const { store, item } = dimensionStore(10);
    await store.loadEntryOptions();
    store.beginEntry();
    store.setPieceNa(item.uid, 2, true);

    expect(store.fillStandardValues()).toBe(2); // 3 件里第 2 件是 N/A
    expect(store.values[item.uid][0].valueSource).toBe('Default');
    expect(store.values[item.uid][1].measureValue).toBeNull();

    store.setPieceValue(item.uid, 1, '9.95'); // 人工改一件
    expect(store.clearMeasureValues()).toBe(2); // 第 1 件人工 + 第 3 件默认
    expect(store.values[item.uid].every((c) => c.measureValue == null)).toBe(true);
  });

  it('清空后重新对齐网格不回填标准值；重新录入或一键填标准值可恢复', async () => {
    const { store, item } = dimensionStore(10);
    await store.loadEntryOptions();
    store.beginEntry();

    store.clearMeasureValues();
    store.ensureGrid(); // 模拟返回上一步再进入
    let cells = store.values[item.uid];
    expect(cells).toHaveLength(3);
    expect(cells.every((c) => c.measureValue == null && c.valueSource == null)).toBe(true);

    // 改件数保留的旧格同样不回填（缩小再恢复，新增格按新格预填）
    store.setCount('Dimension', 2);
    cells = store.values[item.uid];
    expect(cells.every((c) => c.measureValue == null && c.valueSource == null)).toBe(true);
    store.setCount('Dimension', 3);
    cells = store.values[item.uid];
    expect(cells.slice(0, 2).every((c) => c.measureValue == null && c.valueSource == null)).toBe(true);

    // 手动逐格清空同样不应被后续 ensureGrid 回填
    store.fillStandardValues();
    store.setPieceValue(item.uid, 1, '');
    store.ensureGrid();
    cells = store.values[item.uid];
    expect(cells[0].measureValue).toBeNull();
    expect(cells[1].measureValue).toBe(10);

    // 显式「填标准值」解除抑制
    expect(store.fillStandardValues()).toBe(3);
    expect(cells.every((c) => c.measureValue === 10 && c.valueSource === 'Default')).toBe(true);
  });

  it('提交装配带 valueSource：默认值=Default，人工值=Manual，未录不标', async () => {
    const { store, item } = dimensionStore(10);
    await store.loadEntryOptions();
    store.beginEntry();
    store.setPieceValue(item.uid, 2, '10.05');

    const pieces = store.buildSubmitDto().items[0].pieces;
    expect(pieces[0].valueSource).toBe('Default');
    expect(pieces[1].valueSource).toBe('Manual');
    expect(pieces[0].passFail).toBe('Pass');
    expect(pieces[0].measureValue).toBe(10);
  });

  it('回填把未录(None)还原成空格：预建单不再显示 0、不被误判超差', async () => {
    const store = useInspectionStore();
    orderApi.getEntryOptions.mockResolvedValue({ prefillMeasureValue: false });
    orderApi.getInspectionOrder.mockResolvedValue({
      itemCode: 'M001',
      rcNumber: 'RC-P2',
      rcLineNo: 1,
      sampleMode: 'Category',
      sampleCountVisual: 0,
      sampleCountDimension: 2,
      sampleCountFunction: 0,
      items: [
        {
          inspectItemCode: 'D1',
          itemName: '孔径',
          category: 'Dimension',
          source: 'FromPlan',
          equipment: '卡尺',
          stdValue: 10,
          upperLimit: 10.1,
          lowerLimit: 9.9,
          unit: 'mm',
          decimalPlaces: 2,
          includeUpper: true,
          includeLower: true,
          ac: 0,
          isKeyItem: false,
          forbidConcession: false,
          defaultSampleCount: 2,
          referenceValue: null,
          basis: null,
          sampleCount: 2,
          pieces: [
            // 未录：库里 MeasureValue=0 + PassFail=None
            { pieceNo: 1, valueType: 'Numeric', measureValue: 0, passFail: 'None', isNa: false },
            // 人工录过
            { pieceNo: 2, valueType: 'Numeric', measureValue: 10.05, passFail: 'Pass', isNa: false, valueSource: 'Manual' },
          ],
        },
      ],
    });

    await store.loadDraftById(7);

    const uid = store.items[0].uid;
    const first = store.values[uid][0];
    expect(first.measureValue).toBeNull();
    expect(first.valueSource).toBeNull();
    // 首格未录：本地判定不许标红（超差判定只在有值时生效）
    expect(store.itemIsFail(store.items[0])).toBe(false);
    // 人工值原样保留，来源一并回填
    expect(store.values[uid][1].measureValue).toBe(10.05);
    expect(store.values[uid][1].valueSource).toBe('Manual');
  });

  it('回填时 0 件类别的项自动取消勾选，不落空网格项', async () => {
    const store = useInspectionStore();
    orderApi.getEntryOptions.mockResolvedValue({ prefillMeasureValue: false });
    orderApi.getInspectionOrder.mockResolvedValue({
      itemCode: 'M001',
      rcNumber: 'RC-P3',
      rcLineNo: 1,
      sampleMode: 'Category',
      sampleCountVisual: 0,
      sampleCountDimension: 0,
      sampleCountFunction: 0,
      items: [
        {
          itemName: '性能遗留项',
          category: 'Function',
          source: 'Custom',
          sampleCount: 0,
          pieces: [],
        },
      ],
    });

    await store.loadDraftById(8);

    expect(store.items).toHaveLength(1);
    expect(store.items[0].selected).toBe(false);
    expect(store.values[store.items[0].uid]).toBeUndefined();
  });
});
