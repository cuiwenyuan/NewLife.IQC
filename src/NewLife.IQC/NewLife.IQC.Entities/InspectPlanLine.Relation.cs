using System;

namespace NewLife.IQC.Entities;

/// <summary>检验方案明细的展示用扩展属性（不落库）。</summary>
/// <remarks>
/// 列表页把 <c>PlanId</c> / <c>InspectItemCode</c> 直译成用户可读文案：
/// 方案用「编码 v版本」，检验项目用「编码 · 项目名称」。通过 <c>DataField.ValueField</c>
/// 指向这里的展示属性，避免依赖前端 LOV 值集翻译——值集翻不到时列表就不会再显示裸 Id/编码。
/// </remarks>
public partial class InspectPlanLine
{
    /// <summary>方案展示标题，形如 <c>PV-01 v1</c>。</summary>
    /// <remarks>方案缺失或指针为 0 时返回空串；指针脏数据退化为 <c>方案#12</c>，便于排错。</remarks>
    public String PlanName
    {
        get
        {
            if (PlanId <= 0) return String.Empty;
            var plan = InspectPlan.FindById(PlanId);
            return plan?.Title ?? $"方案#{PlanId}";
        }
    }

    /// <summary>检验项目展示文案，形如 <c>IT-VIS-19 · 组装面外观</c>。</summary>
    /// <remarks>项目字典缺失时退化为编码本身，保证列表仍能定位到原始编码。</remarks>
    public String InspectItemName
    {
        get
        {
            if (InspectItemCode.IsNullOrEmpty()) return String.Empty;
            var item = InspectItem.FindByInspectItemCode(InspectItemCode);
            return item == null || item.ItemName.IsNullOrEmpty()
                ? InspectItemCode
                : $"{item.InspectItemCode} · {item.ItemName}";
        }
    }
}
