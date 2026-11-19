// 物料下拉的本地占位数据（骨架期）。
// 待办：后端应提供 GET /api/item-masters（主数据列表）以替换此处 Mock（见 Doc/09 契约调整）。
// 选择器允许自由输入，便于直接试后端已存在方案（如冒烟库中的 M002）。

export interface ItemMasterOption {
  code: string;
  label: string;
  supplier: string;
  poLine: string;
}

export const ITEM_MASTER_OPTIONS: ItemMasterOption[] = [
  { code: 'M002', label: 'M002（示例物料，已发布默认方案）', supplier: '鸿运精密', poLine: 'PO-8801 / Line 2 / Seq 1' },
  { code: 'M001', label: 'M001（示例物料，无默认方案）', supplier: '佳美塑业', poLine: 'PO-8801 / Line 5 / Seq 1' },
];

export function findItemMaster(code: string): ItemMasterOption | undefined {
  return ITEM_MASTER_OPTIONS.find((m) => m.code === code);
}
