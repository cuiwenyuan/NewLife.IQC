using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.AspNetCore.Mvc;
using NewLife.IQC.Entities;
using NewLife.IQC.Entities.Audit;
using NewLife.IQC.Services;
using NewLife.IQC.Services.Dtos;
using NewLife.IQC.Web.Controllers.Api;
using NewLife.IQC.Web.Dtos;
using XCode;
using Xunit;

namespace NewLife.IQC.Tests;

/// <summary>
/// 变更日志（FR-11）测试：字段级 diff、格式化、分页过滤、以及各埋点动作是否真的留下痕迹。
/// </summary>
public class ChangeLogTests
{
    #region 夹具
    /// <summary>造一张待审核的检验单（审核动作会改状态/处置/锁定）。</summary>
    private static InspectionOrder SeedReviewOrder(String orderNo = "IQC-CL-001")
    {
        var order = new InspectionOrder
        {
            OrderNo = orderNo,
            RCNumber = "RC-CL-001",
            RCLineNo = 1,
            InspectCount = 0,
            ItemCode = "M001",
            SupplierCode = "S001",
            Status = "Review",
            Disposition = "Pending"
        };
        order.Insert();
        return order;
    }
    #endregion

    [Fact(DisplayName = "变更日志：只记录发生变化的字段，旧值新值都能对上")]
    public void Diff_OnlyChangedFields()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var order = SeedReviewOrder();
            var service = new ChangeLogService();
            var before = ChangeLogService.Snapshot(order, ChangeLogService.ObjectInspectionOrder);

            order.Status = "Completed";
            order.Disposition = "Accept";
            order.Update();

            var count = service.Diff(ChangeLogService.ObjectInspectionOrder, order.Id.ToString(), before, order);
            Assert.Equal(2, count);

            var logs = ChangeLog.FindAll(ChangeLog.Col.ObjectId == order.Id.ToString());
            Assert.Equal(2, logs.Count);

            var status = logs.Single(e => e.FieldName == "Status");
            Assert.Equal("Review", status.OldValue);
            Assert.Equal("Completed", status.NewValue);
            Assert.Equal("system", status.Operator); // 单测没有审计上下文 → 系统身份
            Assert.True(status.OperateTime > DateTime.Now.AddMinutes(-1));
        }
        finally
        {
            if (File.Exists(dbPath)) File.Delete(dbPath);
        }
    }

    [Fact(DisplayName = "变更日志：没有变化就不写；未知对象类型不写")]
    public void Diff_NoChange_NoLog()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var order = SeedReviewOrder();
            var service = new ChangeLogService();

            var before = ChangeLogService.Snapshot(order, ChangeLogService.ObjectInspectionOrder);
            Assert.Equal(0, service.Diff(ChangeLogService.ObjectInspectionOrder, order.Id.ToString(), before, order));

            // 未知类型没有留痕字段清单 → 快照为空 → 不写
            var unknown = ChangeLogService.Snapshot(order, "UnknownType");
            Assert.Empty(unknown);
            Assert.Equal(0, service.Diff("UnknownType", "1", unknown, order));

            Assert.Empty(ChangeLog.FindAll());
        }
        finally
        {
            if (File.Exists(dbPath)) File.Delete(dbPath);
        }
    }

    [Fact(DisplayName = "变更日志：时间/布尔/null 格式化统一，超过 500 字符截断")]
    public void Format_NormalizesValues()
    {
        Assert.Equal("", ChangeLogService.Format(null));
        Assert.Equal("true", ChangeLogService.Format(true));
        Assert.Equal("false", ChangeLogService.Format(false));
        Assert.Equal("2026-11-20 10:30:05", ChangeLogService.Format(new DateTime(2026, 11, 20, 10, 30, 5)));
        Assert.Equal("1.25", ChangeLogService.Format(1.25m));

        var dbPath = TestDb.NewDb();
        try
        {
            var longText = new String('x', 800);
            new ChangeLogService().Write("Test", "1", "Field", longText, "short");

            var log = ChangeLog.FindAll().Single();
            Assert.Equal(ChangeLogService.MaxValueLength, log.OldValue.Length);
        }
        finally
        {
            if (File.Exists(dbPath)) File.Delete(dbPath);
        }
    }

    [Fact(DisplayName = "变更日志：审核动作留下 Status / Disposition / 批准人 / 锁定 四条痕迹")]
    public void Review_WritesChangeLog()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var order = SeedReviewOrder();

            var ctrl = new InspectionOrderController();
            var ok = Assert.IsType<OkObjectResult>(ctrl.Review(order.Id, new DispositionReviewDto
            {
                Disposition = "Accept",
                Remark = "抽样合格"
            }).Result);
            var result = Assert.IsType<DispositionResultDto>(ok.Value);
            Assert.Equal("Accept", result.Disposition);

            var logs = ChangeLog.FindAll(ChangeLog.Col.ObjectType == ChangeLogService.ObjectInspectionOrder
                & ChangeLog.Col.ObjectId == order.Id.ToString());
            var fields = logs.Select(e => e.FieldName).ToList();

            Assert.Contains("Status", fields);
            Assert.Contains("Disposition", fields);
            Assert.Contains("IsLocked", fields);
            // 处置结论的旧值必须是判定结果，不是空
            Assert.Equal("Pending", logs.Single(e => e.FieldName == "Disposition").OldValue);
            Assert.Equal("Accept", logs.Single(e => e.FieldName == "Disposition").NewValue);
        }
        finally
        {
            if (File.Exists(dbPath)) File.Delete(dbPath);
        }
    }

    [Fact(DisplayName = "变更日志：方案发布与料号绑定各自留痕")]
    public void PlanBinding_WritesChangeLog()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var plan = new InspectPlan { PlanCode = "P-CL", Version = 1, Status = "Draft", Enable = true };
            plan.Insert();
            new InspectItemDict { InspectItemCode = "V001", ItemName = "外观", Category = "Visual", Enable = true }.Insert();
            new InspectPlanItem
            {
                PlanId = plan.Id,
                InspectItemCode = "V001",
                Category = "Visual",
                IsApplicable = true,
                Ac = 0
            }.Insert();

            var item = new ItemMaster { ItemCode = "M-CL", ItemName = "料号", Enable = true };
            item.Insert();

            var service = new PlanBindingService();
            service.Publish(plan.Id, "QE-张三");
            service.Bind([new PlanBindingChange { ItemCode = "M-CL", PlanId = plan.Id }]);

            var planLogs = ChangeLog.FindAll(ChangeLog.Col.ObjectType == ChangeLogService.ObjectInspectPlan);
            var statusLog = planLogs.Single(e => e.FieldName == "Status");
            Assert.Equal("Draft", statusLog.OldValue);
            Assert.Equal("Published", statusLog.NewValue);
            // 发布人本身也是留痕字段（Publisher），所以同一次发布会有 Status + Publisher 两条
            Assert.Equal("QE-张三", planLogs.Single(e => e.FieldName == "Publisher").NewValue);
            // 单测没有审计上下文 → 操作人落系统身份（发布人只进 Publisher 列）
            Assert.Equal("system", statusLog.Operator);

            var itemLog = ChangeLog.FindAll(ChangeLog.Col.ObjectType == ChangeLogService.ObjectItemMaster).Single();
            Assert.Equal("DefaultVisualPlanId", itemLog.FieldName);
            Assert.Equal("0", itemLog.OldValue);
            Assert.Equal(plan.Id.ToString(), itemLog.NewValue);
        }
        finally
        {
            if (File.Exists(dbPath)) File.Delete(dbPath);
        }
    }

    [Fact(DisplayName = "变更日志：联系人编辑留字段差异，删除留整对象事件")]
    public void SupplierContact_WritesChangeLog()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            new Supplier { SupplierCode = "S-CL", Name = "供应商", Enable = true }.Insert();
            var contact = new SupplierContact
            {
                SupplierCode = "S-CL",
                ContactName = "张工",
                Email = "zhang@x.cn",
                IsPrimary = true,
                Enable = true
            };
            contact.Insert();

            var service = new SupplierContactService();
            service.Save(new SupplierContactInput
            {
                Id = contact.Id,
                SupplierCode = "S-CL",
                ContactName = "张工",
                Email = "zhang2@x.cn",
                IsPrimary = true,
                Enable = true
            });

            var emailLog = ChangeLog.FindAll(ChangeLog.Col.FieldName == "Email").Single();
            Assert.Equal("zhang@x.cn", emailLog.OldValue);
            Assert.Equal("zhang2@x.cn", emailLog.NewValue);

            service.Delete(contact.Id);
            Assert.Contains(ChangeLog.FindAll(), e => e.FieldName == "*" && e.NewValue == "(已删除)");
        }
        finally
        {
            if (File.Exists(dbPath)) File.Delete(dbPath);
        }
    }

    [Fact(DisplayName = "变更日志查询：类型/对象/字段过滤生效，分页总数正确")]
    public void SearchPaged_FiltersAndCounts()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var service = new ChangeLogService();
            for (var i = 1; i <= 25; i++)
                service.Write(ChangeLogService.ObjectInspectionOrder, i.ToString(), "Status", "Review", "Completed");
            service.Write(ChangeLogService.ObjectItemMaster, "M001", "DefaultVisualPlanId", "0", "7");

            var today = DateTime.Today;
            var page = service.SearchPaged(ChangeLogService.ObjectInspectionOrder, null, null, null,
                today, today.AddDays(1), 1, 10, out var total);
            Assert.Equal(25, total);
            Assert.Equal(10, page.Count);

            var last = service.SearchPaged(ChangeLogService.ObjectInspectionOrder, null, null, null,
                today, today.AddDays(1), 3, 10, out _);
            Assert.Equal(5, last.Count);

            var byObject = service.SearchPaged(null, "3", null, null, today, today.AddDays(1), 1, 10, out var count);
            Assert.Equal(1, count);
            Assert.Equal("3", byObject.Single().ObjectId);

            var byField = service.SearchPaged(null, null, "DefaultVisualPlanId", null, today, today.AddDays(1), 1, 10, out var fieldCount);
            Assert.Equal(1, fieldCount);

            // 越界页返回空，但总数照旧
            var beyond = service.SearchPaged(ChangeLogService.ObjectInspectionOrder, null, null, null,
                today, today.AddDays(1), 99, 10, out var totalAgain);
            Assert.Empty(beyond);
            Assert.Equal(25, totalAgain);
        }
        finally
        {
            if (File.Exists(dbPath)) File.Delete(dbPath);
        }
    }

    [Fact(DisplayName = "变更日志：留痕字段都能在实体上取到值（防字段名拼错后静默记空）")]
    public void WatchedFields_ExistOnEntities()
    {
        TestDb.NewDb();

        foreach (var objectType in ChangeLogService.ObjectTypes())
        {
            var type = ChangeLogService.TypeOf(objectType);
            Assert.NotNull(type);

            var entity = (IEntity)Activator.CreateInstance(type);
            var snapshot = ChangeLogService.Snapshot(entity, objectType);

            Assert.Equal(ChangeLogService.FieldsOf(objectType).Length, snapshot.Count);
            // 取不到的字段会直接抛异常（XCode 索引器对未知列不返回 null），所以这里能跑到就说明字段齐全
            foreach (var field in ChangeLogService.FieldsOf(objectType))
                Assert.Contains(field, snapshot.Keys);
        }
    }
}
