using System;
using System.Collections.Generic;

namespace NewLife.IQC.Web.Reporting;

/// <summary>报告输出语言。</summary>
public enum ReportLanguage
{
    /// <summary>简体中文（默认）。</summary>
    ZhCN,

    /// <summary>英文。</summary>
    EnUS
}

/// <summary>
/// 报告导出文案表（多语言模板的最小实现）。
/// </summary>
/// <remarks>
/// 不引入 .resx / 本地化框架：报告文案量小、且需要按请求动态切换语言（同一进程内中英文并存），
/// 用静态字典最直接；键名为稳定的英文标识，新增语言只需补一张字典。
/// </remarks>
public static class ReportText
{
    /// <summary>默认语言参数值。</summary>
    public const String DefaultLanguage = "zh-CN";

    private static readonly Dictionary<String, String> _zh = new()
    {
        ["Title"] = "进货检验报告",
        ["SubTitle"] = "Incoming Inspection Report",
        ["OrderNo"] = "检验单号",
        ["RCNumber"] = "收货单号",
        ["RCLineNo"] = "收货行号",
        ["PONumber"] = "采购订单号",
        ["POLineNo"] = "采购行号",
        ["SequenceNo"] = "到货序次",
        ["InspectCount"] = "检验次数",
        ["OriginalOrderNo"] = "原检验单号",
        ["PlanVersion"] = "方案版本",
        ["Item"] = "物料",
        ["Supplier"] = "供应商",
        ["Inspector"] = "检验员",
        ["Status"] = "单据状态",
        ["Disposition"] = "整批结论",
        ["Approver"] = "处置批准人",
        ["ApproveDate"] = "处置日期",
        ["CreateTime"] = "创建时间",
        ["SubmitTime"] = "提交时间",
        ["ItemNo"] = "序号",
        ["InspectItemCode"] = "项目编码",
        ["ItemName"] = "检验项目",
        ["Category"] = "类别",
        ["Spec"] = "标准值 / 公差",
        ["SampleCount"] = "抽样数",
        ["FailCount"] = "不合格",
        ["Ac"] = "Ac",
        ["Result"] = "结论",
        ["KeyItem"] = "关键",
        ["Equipment"] = "检具",
        ["ItemCount"] = "检验项数",
        ["FailItemCount"] = "不合格项数",
        ["GeneratedAt"] = "生成时间",
        ["Page"] = "第 {0} 页 / 共 {1} 页",
        ["Summary"] = "本单共 {0} 项，其中不合格 {1} 项，整批结论：{2}",
        ["NoItems"] = "（无检验项）",
        ["Yes"] = "是",
        ["No"] = "否",
        ["Pass"] = "合格",
        ["Fail"] = "不合格",
        ["NA"] = "不适用",
        ["Pending"] = "待定",
        ["Accept"] = "接受",
        ["Reject"] = "拒收",
        ["Concession"] = "让步接收",
        ["Voided"] = "已作废",
        ["Draft"] = "草稿",
        ["Review"] = "待审核",
        ["Completed"] = "已完成",
        ["InProgress"] = "检验中",
        ["CategoryVisual"] = "外观",
        ["CategoryDimension"] = "测量",
        ["CategoryFunction"] = "功能",
        ["SampleMode"] = "抽样模式",
        ["SampleCounts"] = "各类抽样数",
        ["SampleModeCategory"] = "分类抽样",
        ["SampleModeUnified"] = "统一抽样",
        ["Piece"] = "件",
        ["Confirm"] = "确认",
        ["PreparedBy"] = "编制",
        ["ApprovedBy"] = "批准",
        ["BasisLine"] = "依据：{0}"
    };

    private static readonly Dictionary<String, String> _en = new()
    {
        ["Title"] = "Incoming Inspection Report",
        ["SubTitle"] = "",
        ["OrderNo"] = "Order No.",
        ["RCNumber"] = "Receipt No.",
        ["RCLineNo"] = "Receipt Line",
        ["PONumber"] = "PO No.",
        ["POLineNo"] = "PO Line",
        ["SequenceNo"] = "Sequence",
        ["InspectCount"] = "Inspection Count",
        ["OriginalOrderNo"] = "Original Order No.",
        ["PlanVersion"] = "Plan Version",
        ["Item"] = "Item",
        ["Supplier"] = "Supplier",
        ["Inspector"] = "Inspector",
        ["Status"] = "Status",
        ["Disposition"] = "Batch Disposition",
        ["Approver"] = "Approved By",
        ["ApproveDate"] = "Approval Date",
        ["CreateTime"] = "Created",
        ["SubmitTime"] = "Submitted",
        ["ItemNo"] = "No.",
        ["InspectItemCode"] = "Item Code",
        ["ItemName"] = "Description",
        ["Category"] = "Category",
        ["Spec"] = "Specification",
        ["SampleCount"] = "Sampled",
        ["FailCount"] = "Failed",
        ["Ac"] = "Ac",
        ["Result"] = "Result",
        ["KeyItem"] = "Key",
        ["Equipment"] = "Gauge",
        ["ItemCount"] = "Items",
        ["FailItemCount"] = "Failed Items",
        ["GeneratedAt"] = "Generated",
        ["Page"] = "Page {0} of {1}",
        ["Summary"] = "{0} item(s), {1} failed. Batch disposition: {2}",
        ["NoItems"] = "(no inspection item)",
        ["Yes"] = "Y",
        ["No"] = "N",
        ["Pass"] = "Pass",
        ["Fail"] = "Fail",
        ["NA"] = "N/A",
        ["Pending"] = "Pending",
        ["Accept"] = "Accept",
        ["Reject"] = "Reject",
        ["Concession"] = "Concession",
        ["Voided"] = "Voided",
        ["Draft"] = "Draft",
        ["Review"] = "Review",
        ["Completed"] = "Completed",
        ["InProgress"] = "In Progress",
        ["CategoryVisual"] = "Visual",
        ["CategoryDimension"] = "Measurement",
        ["CategoryFunction"] = "Function",
        ["SampleMode"] = "Sampling Mode",
        ["SampleCounts"] = "Sample Counts",
        ["SampleModeCategory"] = "By Category",
        ["SampleModeUnified"] = "Unified",
        ["Piece"] = "pcs",
        ["Confirm"] = "Confirm",
        ["PreparedBy"] = "Prepared by",
        ["ApprovedBy"] = "Approved by",
        ["BasisLine"] = "Ref: {0}"
    };

    /// <summary>解析语言参数（大小写不敏感，接受 zh / zh-CN / en / en-US）。</summary>
    /// <param name="language">语言标识。</param>
    /// <returns>识别结果；无法识别时回退简体中文。</returns>
    public static ReportLanguage Parse(String language)
    {
        if (String.IsNullOrWhiteSpace(language)) return ReportLanguage.ZhCN;

        return language.Trim().ToLowerInvariant() switch
        {
            "en" or "en-us" or "en_us" => ReportLanguage.EnUS,
            _ => ReportLanguage.ZhCN
        };
    }

    /// <summary>取文案。</summary>
    /// <param name="language">语言。</param>
    /// <param name="key">键名。</param>
    /// <returns>文案；未知键返回键名本身，便于发现漏配。</returns>
    public static String Get(ReportLanguage language, String key)
    {
        var dic = language == ReportLanguage.EnUS ? _en : _zh;
        return dic.TryGetValue(key, out var text) ? text : key;
    }

    /// <summary>取文案并替换占位符（{0} {1} …）。</summary>
    /// <param name="language">语言。</param>
    /// <param name="key">键名。</param>
    /// <param name="args">占位参数。</param>
    /// <returns>格式化后的文案。</returns>
    public static String Format(ReportLanguage language, String key, params Object[] args) => String.Format(Get(language, key), args);
}
