using System;
using System.IO;
using System.Linq;
using Microsoft.AspNetCore.Mvc;
using NewLife.IQC.Entities;
using NewLife.IQC.Services;
using NewLife.IQC.Web.Controllers.Api;
using NewLife.IQC.Web.Dtos;
using Xunit;

namespace NewLife.IQC.Tests;

/// <summary>
/// 整改记录（C-10）测试：原因→临时措施→长期措施→下批验证的轻量闭环。
/// </summary>
/// <remarks>
/// <para>本文件钉死五条规则：</para>
/// <para>① 只能挂不合格单（Reject / Concession），合格单登记直接拒绝；</para>
/// <para>② 快照字段由服务端从检验单填，前端传什么都不算；</para>
/// <para>③ 验证必须给批号（否则「哪批验的」无从追溯），结论只能是 Pass/Fail；</para>
/// <para>④ Pass 才闭环，Fail 保持 Open 继续跟踪；</para>
/// <para>⑤ 闭环后不可改、不可重复验证，历史靠新建一条继续跟。</para>
/// </remarks>
public class RectificationTests
{
    #region 夹具
    /// <summary>造一张检验单（默认拒收、已锁定），只填整改判定需要的列。</summary>
    private static InspectionOrder SeedOrder(Int32 seq, String disposition = "Reject", String rcNumber = null,
        Int32 rcLineNo = 1, Boolean isLocked = true, Int32 inspectCount = 1)
    {
        var order = new InspectionOrder
        {
            OrderNo = $"IQC-R-{seq:D3}",
            RCNumber = rcNumber ?? $"RC-R-{seq:D3}",
            RCLineNo = rcLineNo,
            InspectCount = inspectCount,
            ItemCode = "M001",
            SupplierCode = "S001",
            Status = "Completed",
            Disposition = disposition,
            IsLocked = isLocked,
            CreateTime = new DateTime(2026, 11, 23, 9, 0, 0)
        };
        order.Insert();
        return order;
    }

    private static RectificationService.RectificationInput Input(InspectionOrder order, String cause = "来料未做首件确认")
        => new()
        {
            OrderID = order.ID,
            Cause = cause,
            InterimAction = "本批全检挑选，隔离不良品",
            LongTermAction = "供应商增加首件确认工序并提交作业指导书",
            Owner = "张主管",
            DueDate = new DateTime(2026, 12, 5)
        };
    #endregion

    [Fact(DisplayName = "整改：登记后快照取检验单，状态 Open、验证待定")]
    public void Save_FillsSnapshotAndDefaults()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var order = SeedOrder(1);
            var svc = new RectificationService();

            var saved = svc.Save(Input(order));

            Assert.True(saved.ID > 0);
            Assert.Equal(order.ID, saved.OrderID);
            Assert.Equal(order.OrderNo, saved.OrderNo);
            Assert.Equal(order.RCNumber, saved.RCNumber);
            Assert.Equal(order.RCLineNo, saved.RCLineNo);
            Assert.Equal(order.SupplierCode, saved.SupplierCode);
            Assert.Equal(order.ItemCode, saved.ItemCode);
            Assert.Equal(RectificationService.StatusOpen, saved.Status);
            Assert.Equal(RectificationService.VerifyPending, saved.VerifyResult);
            Assert.Equal("张主管", saved.Owner);
        }
        finally
        {
            if (File.Exists(dbPath)) File.Delete(dbPath);
        }
    }

    [Fact(DisplayName = "整改：合格单不允许登记，拒绝单与让步单可以")]
    public void Save_OnlyForNonConformingOrders()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var svc = new RectificationService();
            var accepted = SeedOrder(1, "Accept");

            var ex = Assert.Throws<IqcBusinessException>(() => svc.Save(Input(accepted)));
            Assert.Contains("只有拒收或让步接收", ex.Message);

            // 让步接收同样是不符合项，需要整改
            var concession = SeedOrder(2, "Concession");
            var saved = svc.Save(Input(concession));
            Assert.Equal(concession.ID, saved.OrderID);
        }
        finally
        {
            if (File.Exists(dbPath)) File.Delete(dbPath);
        }
    }

    [Fact(DisplayName = "整改：原因分析必填，超长前置拦截")]
    public void Save_RequiresCause_AndLimitsLength()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var order = SeedOrder(1);
            var svc = new RectificationService();

            var missing = Assert.Throws<IqcBusinessException>(() => svc.Save(Input(order, "   ")));
            Assert.Contains("原因分析不能为空", missing.Message);

            var tooLong = Assert.Throws<IqcBusinessException>(() => svc.Save(Input(order, new String('因', 501))));
            Assert.Contains("最多 500 个字符", tooLong.Message);

            Assert.Empty(Rectification.FindAllByOrderID(order.ID));
        }
        finally
        {
            if (File.Exists(dbPath)) File.Delete(dbPath);
        }
    }

    [Fact(DisplayName = "整改：验证通过则闭环，验证不通过保持 Open 继续跟踪")]
    public void Verify_PassCloses_FailKeepsOpen()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var order = SeedOrder(1);
            var svc = new RectificationService();
            var saved = svc.Save(Input(order));

            // 下批到货验证不通过：记录批号与结论，但仍需继续跟踪
            var failed = svc.Verify(saved.ID, "L20261201B", "fail", "仍有 2 件划伤，措施未落实");
            Assert.Equal(RectificationService.StatusOpen, failed.Status);
            Assert.Equal(RectificationService.VerifyFail, failed.VerifyResult);
            Assert.Equal("L20261201B", failed.VerifyBatchNo);
            Assert.NotEqual(default, failed.VerifyDate);

            // 再下一批通过：闭环
            var passed = svc.Verify(saved.ID, "L20261215C", "Pass", null);
            Assert.Equal(RectificationService.StatusClosed, passed.Status);
            Assert.Equal(RectificationService.VerifyPass, passed.VerifyResult);
            Assert.Equal("L20261215C", passed.VerifyBatchNo);
        }
        finally
        {
            if (File.Exists(dbPath)) File.Delete(dbPath);
        }
    }

    [Fact(DisplayName = "整改：验证必须给批号，结论只能是 Pass/Fail")]
    public void Verify_RequiresBatchNoAndKnownResult()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var svc = new RectificationService();
            var saved = svc.Save(Input(SeedOrder(1)));

            var noBatch = Assert.Throws<IqcBusinessException>(() => svc.Verify(saved.ID, "  ", "Pass", null));
            Assert.Contains("验证批号不能为空", noBatch.Message);

            var badResult = Assert.Throws<IqcBusinessException>(() => svc.Verify(saved.ID, "L1", "Maybe", null));
            Assert.Contains("只能是 Pass 或 Fail", badResult.Message);

            // 失败的校验不能把状态改掉
            var reload = Rectification.FindByID(saved.ID);
            Assert.Equal(RectificationService.StatusOpen, reload.Status);
            Assert.Equal(RectificationService.VerifyPending, reload.VerifyResult);
        }
        finally
        {
            if (File.Exists(dbPath)) File.Delete(dbPath);
        }
    }

    [Fact(DisplayName = "整改：闭环后不可修改、不可重复验证（历史靠新建）")]
    public void Closed_IsImmutable()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var order = SeedOrder(1);
            var svc = new RectificationService();
            var saved = svc.Save(Input(order));
            svc.Verify(saved.ID, "L20261215C", "Pass", null);

            var update = Input(order, "改个原因");
            update.ID = saved.ID;
            var ex = Assert.Throws<IqcBusinessException>(() => svc.Save(update));
            Assert.Contains("已闭环", ex.Message);

            var again = Assert.Throws<IqcBusinessException>(() => svc.Verify(saved.ID, "L20270101A", "Pass", null));
            Assert.Contains("无需重复验证", again.Message);

            // 允许在同一张单上再开一条新整改
            var next = svc.Save(Input(order, "第二次不合格：包装破损"));
            Assert.True(next.ID > 0);
            Assert.NotEqual(saved.ID, next.ID);
        }
        finally
        {
            if (File.Exists(dbPath)) File.Delete(dbPath);
        }
    }

    [Fact(DisplayName = "整改：按 RC 行带出未闭环项，跨单可查（复检提示）")]
    public void ListPendingByRCLine_CrossesOrders()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            // 同一 RC 行的初检与复检：整改登记在初检单上，复检时要能带出来验证
            // 同 RC 行同检验次序只允许一张单（唯一索引），复检单必须 InspectCount+1
            var first = SeedOrder(1, "Reject", "RC-R-100", 1);
            var recheck = SeedOrder(2, "Reject", "RC-R-100", 1, inspectCount: 2);
            var other = SeedOrder(3, "Reject", "RC-R-200", 1);

            var svc = new RectificationService();
            var pending = svc.Save(Input(first, "初检：尺寸超差"));
            svc.Save(Input(other, "另一行：外观划伤"));

            var list = svc.ListPendingByRCLine("RC-R-100", 1);

            var only = Assert.Single(list);
            Assert.Equal(pending.ID, only.ID);
            Assert.Equal(first.OrderNo, only.OrderNo);

            // 闭环后不再出现在待办里
            svc.Verify(pending.ID, "L20261220A", "Pass", null);
            Assert.Empty(svc.ListPendingByRCLine("RC-R-100", 1));

            // 按单查：整改挂在初检单上，复检单自己名下没有记录（提示走 pending 端点，不是复制）
            Assert.Single(svc.ListByOrder(first.ID));
            Assert.Empty(svc.ListByOrder(recheck.ID));
        }
        finally
        {
            if (File.Exists(dbPath)) File.Delete(dbPath);
        }
    }

    [Fact(DisplayName = "整改接口：单号不存在 404、缺 orderId 400、登记与验证走通")]
    public void Controller_EdgesAndHappyPath()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var ctrl = new RectificationController();
            var order = SeedOrder(1);

            Assert.Equal(400, Assert.IsType<BadRequestObjectResult>(ctrl.Get(0).Result).StatusCode);
            Assert.Equal(404, Assert.IsType<NotFoundObjectResult>(ctrl.Get(99999).Result).StatusCode);

            var created = Assert.IsType<RectificationDto>(
                Assert.IsType<OkObjectResult>(ctrl.Post(new RectificationSaveDto
                {
                    OrderID = order.ID,
                    Cause = "来料未做首件确认",
                    LongTermAction = "增加首件确认工序"
                }).Result).Value);

            var list = Assert.IsType<RectificationListDto>(
                Assert.IsType<OkObjectResult>(ctrl.Get(order.ID).Result).Value);
            Assert.Single(list.Items);
            Assert.Equal("Reject", list.Disposition);   // 前端据此判断能否新增

            var verified = Assert.IsType<RectificationDto>(
                Assert.IsType<OkObjectResult>(ctrl.Verify(created.ID, new RectificationVerifyDto
                {
                    VerifyBatchNo = "L20261215C",
                    Result = "Pass"
                }).Result).Value);
            Assert.Equal(RectificationService.StatusClosed, verified.Status);
        }
        finally
        {
            if (File.Exists(dbPath)) File.Delete(dbPath);
        }
    }
}
