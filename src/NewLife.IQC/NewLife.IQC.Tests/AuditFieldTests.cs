using System;
using System.Linq;
using System.Net;
using System.Reflection;
using Microsoft.AspNetCore.Http;
using NewLife.IQC.Entities;
using NewLife.IQC.Entities.Audit;
using NewLife.IQC.Web.Security;
using Xunit;
using XCode;

namespace NewLife.IQC.Tests;

/// <summary>业务表审计字段测试（Doc/14）：插入/更新留痕、上下文传递、无上下文兜底、全表接入覆盖。</summary>
public class AuditFieldTests
{
    /// <summary>构造一张最小可插入的检验单（唯一索引 RCNumber+RCLineNo+InspectCount 由调用方给不同值）。</summary>
    private static InspectionOrder NewOrder(String orderNo = "IQC-AUD-1", String rc = "RC-AUD", Int32 rcLine = 1) => new()
    {
        OrderNo = orderNo,
        RCNumber = rc,
        RCLineNo = rcLine,
        PONumber = "PO001",
        POLineNo = "10",
        SequenceNo = 1,
        InspectCount = 1,
        MaterialCode = "M001",
        SupplierCode = "SUP1",
        Status = "InProgress",
        Disposition = "Pending",
        IsLocked = false
    };

    [Fact(DisplayName = "审计字段：无上下文插入时落 system 身份，创建侧与更新侧同值")]
    public void Insert_WithoutContext_UsesSystemIdentity()
    {
        TestDb.NewDb();

        var order = NewOrder();
        order.Insert();

        var loaded = InspectionOrder.FindByID(order.ID);
        Assert.Equal(0, loaded.CreateUserId);
        Assert.Equal("system", loaded.CreateUserName);
        // SQLite 把 null 字符串回读成空串，故用 IsNullOrEmpty 而非 Assert.Null
        Assert.True(String.IsNullOrEmpty(loaded.CreateIP));
        Assert.True(loaded.CreateTime > DateTime.Now.AddMinutes(-1), "创建时间应由钩子自动补为当前时间");

        // 插入瞬间「最后更新」与「创建」一致，避免列表页出现空的更新人列
        Assert.Equal(loaded.CreateTime, loaded.UpdateTime);
        Assert.Equal("system", loaded.UpdateUserName);
    }

    [Fact(DisplayName = "审计字段：插入时显式指定的创建人/创建时间不被覆盖")]
    public void Insert_ExplicitCreateValues_Preserved()
    {
        TestDb.NewDb();

        var createTime = new DateTime(2026, 11, 17, 8, 0, 0);
        var order = NewOrder("IQC-AUD-2", "RC-AUD2");
        order.CreateUserName = "tester";
        order.CreateTime = createTime;
        order.Insert();

        var loaded = InspectionOrder.FindByID(order.ID);
        Assert.Equal("tester", loaded.CreateUserName);
        Assert.Equal(createTime, loaded.CreateTime);
    }

    [Fact(DisplayName = "审计字段：调用方显式置 null 时被兜底覆盖，不会撞列级 NOT NULL")]
    public void Insert_ExplicitNull_AbsorbedByHook()
    {
        TestDb.NewDb();

        // 列已全部置 NOT NULL：显式塞 null 若不兜底，整条 INSERT 会直接失败
        var order = NewOrder("IQC-AUD-NULL", "RC-AUD-NULL");
        order.CreateUserName = null;
        order.CreateIP = null;
        order.Insert();

        var loaded = InspectionOrder.FindByID(order.ID);
        Assert.Equal("system", loaded.CreateUserName);
        Assert.True(String.IsNullOrEmpty(loaded.CreateIP));
    }

    [Fact(DisplayName = "审计字段：更新只刷新最后更新人/时间/IP，创建侧保持不变")]
    public void Update_RefreshesUpdateSideOnly()
    {
        TestDb.NewDb();

        var order = NewOrder("IQC-AUD-3", "RC-AUD3");
        using (AuditContext.Push(AuditUser.Create(1, "creator", "10.0.0.1"))) order.Insert();

        var created = InspectionOrder.FindByID(order.ID);
        var createTime = created.CreateTime;

        using (AuditContext.Push(AuditUser.Create(2, "updater", "10.0.0.2")))
        {
            created.Status = "Review";
            created.Update();
        }

        var loaded = InspectionOrder.FindByID(order.ID);
        Assert.Equal("creator", loaded.CreateUserName);
        Assert.Equal(1, loaded.CreateUserId);
        Assert.Equal("10.0.0.1", loaded.CreateIP);
        Assert.Equal(createTime, loaded.CreateTime);

        Assert.Equal("updater", loaded.UpdateUserName);
        Assert.Equal(2, loaded.UpdateUserId);
        Assert.Equal("10.0.0.2", loaded.UpdateIP);
        Assert.True(loaded.UpdateTime >= createTime);
    }

    [Fact(DisplayName = "审计上下文：无 HTTP 上下文时返回 system，不抛异常")]
    public void AuditContext_WithoutScope_ReturnsSystem()
    {
        // 单测环境本来就没有 HttpContext，这里同时验证「读不炸」与默认值
        Assert.Equal("system", AuditContext.Current.UserName);
        Assert.Equal(0, AuditContext.Current.UserId);

        // 8 个审计列已全部置 NOT NULL，取不到 IP 必须是空串而不是 null
        Assert.Equal(String.Empty, AuditContext.Current.IP);
    }

    [Fact(DisplayName = "审计上下文：Push 作用域结束后恢复原身份")]
    public void AuditContext_Push_RestoresAfterDispose()
    {
        using (AuditContext.Push(AuditUser.Create(9, "temp", "1.1.1.1")))
        {
            Assert.Equal("temp", AuditContext.Current.UserName);
            Assert.Equal(9, AuditContext.Current.UserId);
        }

        Assert.Equal("system", AuditContext.Current.UserName);
        Assert.Equal(0, AuditContext.Current.UserId);
    }

    [Fact(DisplayName = "审计上下文：超长 IP 按列宽 50 截断，接口账号名称前缀 api:")]
    public void AuditUser_LongIp_TruncatedToColumnWidth()
    {
        var user = AuditUser.Create(0, "api:erp", new String('9', 80));

        Assert.Equal(50, user.IP.Length);
        Assert.Equal("api:erp", user.UserName);
        Assert.Equal(0, user.UserId);
    }

    [Fact(DisplayName = "审计字段：全部 19 张表都接了 OnInsert/OnUpdate 钩子")]
    public void AllBusinessEntities_HaveAuditHooks()
    {
        // 新增实体后若忘记生成 *.Audit.cs，本断言会立刻失败，避免留痕悄悄缺表
        var types = typeof(InspectionOrder).Assembly.GetTypes()
            .Where(t => t.IsClass && !t.IsAbstract && typeof(IEntity).IsAssignableFrom(t))
            .OrderBy(t => t.Name)
            .ToList();

        Assert.Equal(19, types.Count);

        foreach (var type in types)
        {
            var insert = type.GetMethod("OnInsert", BindingFlags.Instance | BindingFlags.NonPublic);
            var update = type.GetMethod("OnUpdate", BindingFlags.Instance | BindingFlags.NonPublic);

            Assert.NotNull(insert);
            Assert.NotNull(update);
            Assert.Equal(type, insert.DeclaringType);
            Assert.Equal(type, update.DeclaringType);
        }
    }

    [Fact(DisplayName = "审计中间件：回环地址与 IPv4 映射地址归一化")]
    public void ResolveClientIp_NormalizesAddress()
    {
        var loopback = new DefaultHttpContext();
        loopback.Connection.RemoteIpAddress = IPAddress.IPv6Loopback;
        Assert.Equal("127.0.0.1", AuditContextMiddleware.ResolveClientIp(loopback));

        var mapped = new DefaultHttpContext();
        mapped.Connection.RemoteIpAddress = IPAddress.Parse("::ffff:192.168.1.10");
        Assert.Equal("192.168.1.10", AuditContextMiddleware.ResolveClientIp(mapped));

        var unknown = new DefaultHttpContext();
        Assert.Null(AuditContextMiddleware.ResolveClientIp(unknown));
    }
}
