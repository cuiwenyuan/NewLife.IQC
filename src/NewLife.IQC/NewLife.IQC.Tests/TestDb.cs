using System;
using System.IO;
using System.Threading;
using NewLife.IQC.Entities;
using XCode;
using XCode.DataAccessLayer;

namespace NewLife.IQC.Tests;

/// <summary>
/// 测试用 SQLite 库夹具：每个测试使用唯一连接名，规避 XCode 跨测试缓存 "Default" DAL 导致新库无表。
/// 同时把 Model.xml 中全部 24 个实体的全局 + 线程级连接名双写到该唯一连接名（Doc/05 §XCode 12 关键事实）。
/// </summary>
public static class TestDb
{
    /// <summary>
    /// 创建并注册一个全新的临时 SQLite 库，返回库文件路径（测试结束自行删除）。
    /// 副作用：将全部 IQC 实体的连接名指向该库。
    /// </summary>
    public static String NewDb()
    {
        var connName = $"IQC_{Guid.NewGuid():N}";
        var dbPath = Path.Combine(Path.GetTempPath(), $"{connName}.db");
        // 文件型 SQLite；Pooling=false 释放句柄便于清理
        DAL.AddConnStr(connName, $"Data Source={dbPath};Pooling=false;", null, null);

        // Model.xml 中 24 个实体全部双写：Table.ConnName 决定建表连接，Meta.ConnName 决定查询连接。
        // 漏写任一实体，会在跨测试切换连接名后命中旧库的空表（偶发且极难定位）。
        // 新增实体（Model.xml 变更后重新生成）必须同步在此补一行——漏了会被
        // EntityFieldsTests.TestDbCoversAllEntities 的源码扫描当场抓住。
        // 注：曾尝试用反射枚举 IEntity 自动完成，但 XCode 12.4 的 Meta 成员形态（泛型类内静态成员）
        // 在反射下取不到，全量测试由 0 失败变成 277 失败，故保留显式清单 + 守卫测试。
        Supplier.Meta.Table.ConnName = connName; Supplier.Meta.ConnName = connName;
        SupplierContact.Meta.Table.ConnName = connName; SupplierContact.Meta.ConnName = connName;
        ItemCategory.Meta.Table.ConnName = connName; ItemCategory.Meta.ConnName = connName;
        Gauge.Meta.Table.ConnName = connName; Gauge.Meta.ConnName = connName;
        ItemMaster.Meta.Table.ConnName = connName; ItemMaster.Meta.ConnName = connName;
        InspectItem.Meta.Table.ConnName = connName; InspectItem.Meta.ConnName = connName;
        InspectPlan.Meta.Table.ConnName = connName; InspectPlan.Meta.ConnName = connName;
        InspectPlanLine.Meta.Table.ConnName = connName; InspectPlanLine.Meta.ConnName = connName;
        ItemDimensionSpec.Meta.Table.ConnName = connName; ItemDimensionSpec.Meta.ConnName = connName;
        Receipt.Meta.Table.ConnName = connName; Receipt.Meta.ConnName = connName;
        ReceiptLine.Meta.Table.ConnName = connName; ReceiptLine.Meta.ConnName = connName;
        InspectionOrder.Meta.Table.ConnName = connName; InspectionOrder.Meta.ConnName = connName;
        InspectOrderItem.Meta.Table.ConnName = connName; InspectOrderItem.Meta.ConnName = connName;
        InspectRecord.Meta.Table.ConnName = connName; InspectRecord.Meta.ConnName = connName;
        DefectRecord.Meta.Table.ConnName = connName; DefectRecord.Meta.ConnName = connName;
        DefectPhoto.Meta.Table.ConnName = connName; DefectPhoto.Meta.ConnName = connName;
        InspectReport.Meta.Table.ConnName = connName; InspectReport.Meta.ConnName = connName;
        SendLog.Meta.Table.ConnName = connName; SendLog.Meta.ConnName = connName;
        SysParam.Meta.Table.ConnName = connName; SysParam.Meta.ConnName = connName;
        ChangeLog.Meta.Table.ConnName = connName; ChangeLog.Meta.ConnName = connName;
        ApiLog.Meta.Table.ConnName = connName; ApiLog.Meta.ConnName = connName;
        DisposalRecord.Meta.Table.ConnName = connName; DisposalRecord.Meta.ConnName = connName;
        Defect.Meta.Table.ConnName = connName; Defect.Meta.ConnName = connName;
        Rectification.Meta.Table.ConnName = connName; Rectification.Meta.ConnName = connName;
        return dbPath;
    }

    /// <summary>删除测试库文件；被瞬时占用时退避重试，避免测试在清理阶段失败。</summary>
    /// <remarks>
    /// 为什么需要（2026-12-01 复审 S5）：Windows 上杀毒/索引扫描会短暂持有新生成的 <c>.db</c> 文件，
    /// 直接 <c>File.Delete</c> 偶发 <c>IOException: being used by another process</c>——失败点是 <c>finally</c>
    /// 里的清理，而不是断言本身。实测全量 7 次里 4 次命中，属于纯噪声，会把真实回归也一起遮掉。
    /// <para>策略：重试 5 次 × 40ms（总上限 200ms）；全部失败则放弃删除、不抛异常。
    /// 每个用例的库名都是唯一 GUID，残留文件不会影响后续用例；与其让测试假红，不如留给系统回收。</para>
    /// </remarks>
    /// <param name="dbPath"><see cref="NewDb"/> 返回的库文件路径。</param>
    public static void Cleanup(String dbPath)
    {
        if (String.IsNullOrEmpty(dbPath)) return;

        for (var i = 0; i < 5; i++)
        {
            try
            {
                if (!File.Exists(dbPath)) return;
                File.Delete(dbPath);
                return;
            }
            catch (IOException) { Thread.Sleep(40); }
            catch (UnauthorizedAccessException) { Thread.Sleep(40); }
        }
    }

    /// <summary>
    /// 写入物料 + 检验项目字典 + 已发布默认方案（含外观/尺寸两项），供方案查询与收货建单测试。
    /// </summary>
    /// <remarks>方案已分类模板化（Doc/13 v2.0）：绑定关系落在料号三个模板槽位或产品分类默认上。</remarks>
    public static void SeedPlanWithItems()
    {
        var item = new ItemMaster { ItemCode = "M001", ItemName = "测试物料", Enable = true };
        item.Insert();

        new InspectItem { InspectItemCode = "V001", ItemName = "外观检查", Category = "Visual", Enable = true }.Insert();
        new InspectItem { InspectItemCode = "D001", ItemName = "长度", Category = "Dimension", Enable = true }.Insert();

        var plan = new InspectPlan { ItemCode = "M001", PlanCode = "P-M001", Version = 1, Status = "Published", IsDefault = true };
        plan.Insert();

        item.DefaultVisualPlanId = plan.Id;
        item.Update();

        new InspectPlanLine { PlanId = plan.Id, InspectItemCode = "V001", Category = "Visual", IsApplicable = true, Ac = 0 }.Insert();
        new InspectPlanLine
        {
            PlanId = plan.Id,
            InspectItemCode = "D001",
            Category = "Dimension",
            StdValue = 50m,
            UpperLimit = 50.10m,
            LowerLimit = 49.90m,
            Unit = "mm",
            DecimalPlaces = 2,
            IncludeUpper = true,
            IncludeLower = true,
            IsApplicable = true,
            Ac = 0
        }.Insert();

        // 测量项标准值来自料号规格表（Doc/14）；补种子让建单测试继续验证原有行为
        SeedDimensionSpec("M001", "D001", 50m, 50.10m, 49.90m);
    }

    /// <summary>给料号补一张可用外观模板并填到外观槽位（外观硬必选，只验尺寸类逻辑的用例也必须先过这一关）。</summary>
    /// <param name="item">已落库的料号；为 null 时只建方案不动料号。</param>
    /// <param name="inspectItemCode">外观检验项编码，同库内重复调用复用字典行。</param>
    /// <returns>新建的已发布外观方案版本。</returns>
    /// <remarks>2026-12-08 定调：外观是硬必选，解析层会拦「只配了尺寸/功能模板」的料号，故测试夹具统一从这里补外观。</remarks>
    public static InspectPlan SeedVisualPlan(ItemMaster item, String inspectItemCode = "V-GEN")
    {
        var plan = new InspectPlan
        {
            PlanCode = "PV-" + Guid.NewGuid().ToString("N").Substring(0, 6),
            Category = InspectPlan.CategoryVisual,
            Version = 1,
            Status = InspectPlan.StatusPublished,
            Enable = true
        };
        plan.Insert();

        if (InspectItem.FindByInspectItemCode(inspectItemCode) == null)
            new InspectItem { InspectItemCode = inspectItemCode, ItemName = "外观-" + inspectItemCode, Category = InspectPlan.CategoryVisual, Enable = true }.Insert();

        new InspectPlanLine
        {
            PlanId = plan.Id,
            InspectItemCode = inspectItemCode,
            Category = InspectPlan.CategoryVisual,
            IsApplicable = true,
            Ac = 0
        }.Insert();

        if (item != null && item.DefaultVisualPlanId <= 0)
        {
            item.DefaultVisualPlanId = plan.Id;
            item.Update();
        }

        return plan;
    }

    /// <summary>给料号写一条尺寸规格（长表一行），供测量项标准值合并测试使用。</summary>
    public static void SeedDimensionSpec(String itemCode, String inspectItemCode, Decimal std, Decimal upper, Decimal lower)
        => new ItemDimensionSpec
        {
            ItemCode = itemCode,
            InspectItemCode = inspectItemCode,
            StdValue = std,
            UpperDeviation = upper - std,
            LowerDeviation = lower - std,
            UpperLimit = upper,
            LowerLimit = lower,
            Unit = "mm",
            DecimalPlaces = 2,
            IncludeUpper = true,
            IncludeLower = true,
            Enable = true
        }.Insert();
}
