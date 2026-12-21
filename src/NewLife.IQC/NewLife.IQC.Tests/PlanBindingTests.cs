using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NewLife.IQC.Entities;
using NewLife.IQC.Services;
using Xunit;

namespace NewLife.IQC.Tests;

/// <summary>
/// 检验方案绑定服务（发布 / 绑定 / 换版）的集成测试（SQLite 文件库）。
/// 覆盖 Doc/01 §FR-03-02d：一个编码同时只有一版可用、只有已发布版本能被料号引用、换版只动指针。
/// </summary>
public class PlanBindingTests
{
    #region 夹具
    /// <summary>造一个方案版本行，并按需带一条适用明细（发布前要求至少有一项）。</summary>
    private static InspectPlan SeedPlan(String planCode, Int32 version, String status, Boolean withItem = true)
    {
        var plan = new InspectPlan { PlanCode = planCode, Version = version, Status = status, Enable = true };
        plan.Insert();

        if (withItem)
        {
            // 字典是自然键（InspectItemCode），一个用例里多次造方案时不能重复插入
            if (InspectItem.FindByInspectItemCode("V001") == null)
                new InspectItem { InspectItemCode = "V001", ItemName = "外观检查", Category = "Visual", Enable = true }.Insert();

            new InspectPlanLine
            {
                PlanId = plan.Id,
                InspectItemCode = "V001",
                Category = "Visual",
                IsApplicable = true,
                Ac = 0
            }.Insert();
        }

        return plan;
    }

    /// <summary>造一个料号，并可选地把默认方案指向某版本。</summary>
    private static ItemMaster SeedItem(String itemCode, Int32 planId = 0)
    {
        var item = new ItemMaster { ItemCode = itemCode, ItemName = $"物料{itemCode}", Enable = true };
        item.Insert();
        if (planId > 0)
        {
            item.DefaultVisualPlanId = planId;
            item.Update();
        }

        return item;
    }
    #endregion

    [Fact(DisplayName = "发布：本行置 Published，同编码其它已发布版本自动冻结，别的编码不受影响")]
    public void Publish_FreezesSiblingsOfSameCode()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var v1 = SeedPlan("P-A", 1, "Published");
            var v2 = SeedPlan("P-A", 2, "Draft");
            var other = SeedPlan("P-B", 1, "Published");

            var frozen = new PlanBindingService().Publish(v2.Id, "QE-张三");

            Assert.Equal(1, frozen);
            Assert.Equal("Published", InspectPlan.FindById(v2.Id).Status);
            Assert.Equal("QE-张三", InspectPlan.FindById(v2.Id).Publisher);
            Assert.Equal("Freezed", InspectPlan.FindById(v1.Id).Status);
            // 其它编码的已发布版本不参与冻结
            Assert.Equal("Published", InspectPlan.FindById(other.Id).Status);
        }
        finally
        {
            TestDb.Cleanup(dbPath);
        }
    }

    [Fact(DisplayName = "发布：已冻结版本不能重新发布，没有适用检验项的方案也不能发布")]
    public void Publish_RejectsFreezedAndEmpty()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var freezed = SeedPlan("P-F", 1, "Freezed");
            var empty = SeedPlan("P-E", 1, "Draft", withItem: false);
            var svc = new PlanBindingService();

            Assert.Contains("已冻结", Assert.Throws<IqcBusinessException>(() => svc.Publish(freezed.Id)).Message);
            Assert.Contains("没有适用的检验项", Assert.Throws<IqcBusinessException>(() => svc.Publish(empty.Id)).Message);

            // 校验失败不应改状态
            Assert.Equal("Draft", InspectPlan.FindById(empty.Id).Status);
        }
        finally
        {
            TestDb.Cleanup(dbPath);
        }
    }

    [Fact(DisplayName = "绑定：只有已发布版本能被引用，非法绑定整批不落库")]
    public void Bind_RejectsUnpublishedPlan()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var published = SeedPlan("P-A", 1, "Published");
            var draft = SeedPlan("P-A", 2, "Draft");
            SeedItem("M-1");
            SeedItem("M-2");

            var svc = new PlanBindingService();

            // 同一批里一条合法一条非法：合法那条也不能落库（不允许半套绑定）
            var ex = Assert.Throws<IqcBusinessException>(() => svc.Bind(new List<PlanBindingChange>
            {
                new() { ItemCode = "M-1", PlanId = published.Id },
                new() { ItemCode = "M-2", PlanId = draft.Id }
            }));
            Assert.Contains("只有已发布版本", ex.Message);
            Assert.Equal(0, ItemMaster.FindByItemCode("M-1").DefaultVisualPlanId);
            Assert.Equal(0, ItemMaster.FindByItemCode("M-2").DefaultVisualPlanId);
        }
        finally
        {
            TestDb.Cleanup(dbPath);
        }
    }

    [Fact(DisplayName = "绑定：设置后默认方案查询立即生效，非外观槽位 PlanId=0 表示解绑")]
    public void Bind_SetsAndClearsPointer()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var plan = SeedPlan("P-A", 1, "Published");
            SeedItem("M-1");

            var svc = new PlanBindingService();
            svc.Bind(new List<PlanBindingChange> { new() { ItemCode = "M-1", PlanId = plan.Id } });

            // 绑定后「按料号查默认方案」必须立刻可用（服务内部清了实体缓存）
            var found = InspectPlan.FindDefaultPublished("M-1");
            Assert.NotNull(found);
            Assert.Equal(plan.Id, found.Id);

            // 尺寸槽位本来就没绑，清空是幂等空操作；外观槽位不允许清空（见下一条用例）
            svc.Bind(new List<PlanBindingChange>
            {
                new() { ItemCode = "M-1", Category = InspectPlan.CategoryDimension, PlanId = 0 }
            });
            Assert.NotNull(InspectPlan.FindDefaultPublished("M-1"));
        }
        finally
        {
            TestDb.Cleanup(dbPath);
        }
    }

    [Fact(DisplayName = "绑定：外观槽位不可清空（服务层拦截，两个入口同一判据）")]
    public void Bind_RejectsClearingVisualPointer()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var plan = SeedPlan("P-A", 1, "Published");
            SeedItem("M-1");

            var svc = new PlanBindingService();
            svc.Bind(new List<PlanBindingChange> { new() { ItemCode = "M-1", PlanId = plan.Id } });

            // 方案绑定页（/Basics/InspectPlanBinding）与料号维护页共用本服务，
            // 外观硬必选必须在这里拦住，否则料号带着空外观槽位进建单才报错。
            var ex = Assert.Throws<IqcBusinessException>(() => svc.Bind(new List<PlanBindingChange>
            {
                new() { ItemCode = "M-1", PlanId = 0 }
            }));
            Assert.Contains("外观", ex.Message);

            // 被拒后指针保持原值，不留半成品
            Assert.Equal(plan.Id, InspectPlan.FindDefaultPublished("M-1")?.Id);
        }
        finally
        {
            TestDb.Cleanup(dbPath);
        }
    }

    [Fact(DisplayName = "换版：引用旧版的料号整体切到新版，未引用旧版的不动")]
    public void Rebind_MovesAllReferences()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var v1 = SeedPlan("P-A", 1, "Published");
            var v2 = SeedPlan("P-A", 2, "Draft");
            var other = SeedPlan("P-B", 1, "Published");

            SeedItem("M-1", v1.Id);
            SeedItem("M-2", v1.Id);
            SeedItem("M-3", other.Id);

            var svc = new PlanBindingService();
            svc.Publish(v2.Id);

            var moved = svc.Rebind(v1.Id, v2.Id);

            Assert.Equal(2, moved);
            Assert.Equal(v2.Id, ItemMaster.FindByItemCode("M-1").DefaultVisualPlanId);
            Assert.Equal(v2.Id, ItemMaster.FindByItemCode("M-2").DefaultVisualPlanId);
            Assert.Equal(other.Id, ItemMaster.FindByItemCode("M-3").DefaultVisualPlanId);

            // 换版后按料号取方案拿到的是 v2，说明「版本随料号指针整体切换」
            var found = InspectPlan.FindDefaultPublished("M-1");
            Assert.NotNull(found);
            Assert.Equal(2, found.Version);
        }
        finally
        {
            TestDb.Cleanup(dbPath);
        }
    }

    [Fact(DisplayName = "换版：目标版本未发布时拒绝执行，指针保持不变")]
    public void Rebind_RequiresPublishedTarget()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var v1 = SeedPlan("P-A", 1, "Published");
            var v2 = SeedPlan("P-A", 2, "Draft");
            SeedItem("M-1", v1.Id);

            var svc = new PlanBindingService();

            Assert.Contains("请先发布再换版", Assert.Throws<IqcBusinessException>(() => svc.Rebind(v1.Id, v2.Id)).Message);
            Assert.Equal(v1.Id, ItemMaster.FindByItemCode("M-1").DefaultVisualPlanId);
            // 同一版本互换了无意义，直接拒绝
            Assert.Throws<IqcBusinessException>(() => svc.Rebind(v1.Id, v1.Id));
        }
        finally
        {
            TestDb.Cleanup(dbPath);
        }
    }

    [Fact(DisplayName = "看板数据：方案引用计数与料号可用性标记正确")]
    public void Board_CountsBindingsAndFlagsUnavailable()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var v1 = SeedPlan("P-A", 1, "Published");
            var v2 = SeedPlan("P-A", 2, "Draft");
            SeedItem("M-1", v1.Id);
            SeedItem("M-2", v1.Id);
            SeedItem("M-3", v2.Id);   // 指向草稿：属于「不可用」绑定，建单会挂起

            var svc = new PlanBindingService();
            var counts = svc.CountBindings();

            Assert.Equal(2, counts[v1.Id]);
            Assert.Equal(1, counts[v2.Id]);
            Assert.Equal(3, svc.GetItems().Count);
            Assert.Equal(2, svc.GetPlans().Count(e => e.PlanCode == "P-A"));
        }
        finally
        {
            TestDb.Cleanup(dbPath);
        }
    }

    [Fact(DisplayName = "绑定：同一料号一次改多槽位，变更日志各字段 OldValue 都是改前值（快照不覆盖）")]
    public void Bind_MultipleSlotsSameItem_KeepsOriginalBeforeSnapshot()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var visual = SeedPlan("P-VIS", 1, "Published");
            visual.Category = InspectPlan.CategoryVisual;
            visual.Update();
            var dimension = SeedPlan("P-DIM", 1, "Published");
            dimension.Category = InspectPlan.CategoryDimension;
            dimension.Update();

            SeedItem("M-MULTI");   // 初始三个槽位都是 0

            var changed = new PlanBindingService().Bind(new List<PlanBindingChange>
            {
                new() { ItemCode = "M-MULTI", Category = InspectPlan.CategoryVisual, PlanId = visual.Id },
                new() { ItemCode = "M-MULTI", Category = InspectPlan.CategoryDimension, PlanId = dimension.Id },
            });

            // 同一料号只算一次变更（不是一个槽位一次）
            Assert.Equal(1, changed);
            var after = ItemMaster.FindByItemCode("M-MULTI");
            Assert.Equal(visual.Id, after.DefaultVisualPlanId);
            Assert.Equal(dimension.Id, after.DefaultDimensionPlanId);

            // 两个字段的改前值都必须是原始 0：原实现第二次快照会覆盖成「外观已改」的值，
            // 于是 DefaultVisualPlanId 的 OldValue 变成 visual.Id（丢改前值）、该字段日志缺失。
            var logs = ChangeLog.FindAll(ChangeLog.Col.ObjectType == ChangeLogService.ObjectItemMaster
                & ChangeLog.Col.ObjectId == "M-MULTI").ToList();
            var visualLog = Assert.Single(logs, e => e.FieldName == nameof(ItemMaster.DefaultVisualPlanId));
            var dimLog = Assert.Single(logs, e => e.FieldName == nameof(ItemMaster.DefaultDimensionPlanId));
            Assert.Equal("0", visualLog.OldValue);
            Assert.Equal(visual.Id.ToString(), visualLog.NewValue);
            Assert.Equal("0", dimLog.OldValue);
            Assert.Equal(dimension.Id.ToString(), dimLog.NewValue);
        }
        finally
        {
            TestDb.Cleanup(dbPath);
        }
    }
}
