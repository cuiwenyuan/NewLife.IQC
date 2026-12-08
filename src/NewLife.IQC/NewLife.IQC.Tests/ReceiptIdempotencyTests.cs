using System;
using System.Linq;
using NewLife.IQC.Contracts;
using NewLife.IQC.Entities;
using NewLife.IQC.Services;
using Xunit;

namespace NewLife.IQC.Tests;

/// <summary>
/// 收货建单幂等与单据级失败归一（2026-12-08 线上事故回归）。
/// </summary>
/// <remarks>
/// 现场：SyncAgent 定时同步在推送收货单时抛
/// <c>IqcApiException: 服务器内部错误，请联系管理员</c>，每次同步都失败。
/// 复现后确认两个成因：
/// <list type="number">
///   <item><description>幂等只认 <c>ExternalReceiptId</c>。ERP 侧该字段带批次信息、每次推送会变，
///   于是同一张 RC 被当成新单重建，检验单撞 <c>IU_IQC_InspectionOrder_RCNumber_RCLineNo_InspectCount</c>
///   唯一索引 → 异常冒泡成 500。</description></item>
///   <item><description>同一张收货单内行号重复时同样撞唯一索引 → 500。</description></item>
/// </list>
/// SyncAgent 把 5xx 判定为链路故障（<c>IsChainFailure</c>）→ 整轮中断、水位不推进 →
/// 下一轮重推同样的单再失败，永久卡死。所以这里锁死：这两类都必须是「业务失败」（400 级），
/// 不能是 500。
/// </remarks>
public class ReceiptIdempotencyTests
{
    /// <summary>构造一张单行收货单同步数据。</summary>
    /// <param name="rcNumber">收货单号。</param>
    /// <param name="externalId">外部单据标识（模拟 ERP 每次推送变化的批次号）。</param>
    /// <param name="itemCode">料号。</param>
    /// <param name="rcLineNo">行号。</param>
    private static ReceiptSyncItem MakeItem(String rcNumber, String externalId, String itemCode = "M001", Int32 rcLineNo = 1) => new()
    {
        RCNumber = rcNumber,
        PONumber = "PO-IDEM",
        SupplierCode = "S001",
        ReceivedQty = 10,
        ReceiptDate = DateTime.Now,
        ExternalReceiptId = externalId,
        Lines =
        {
            new ReceiptSyncLine
            {
                RCLineNo = rcLineNo,
                PONumber = "PO-IDEM",
                POLineNo = "10",
                SequenceNo = rcLineNo,
                ItemCode = itemCode,
                OrderQty = 10,
                ReceivedQty = 10
            }
        }
    };

    [Fact(DisplayName = "收货建单：同一 RC 号、外部标识变了，仍判幂等命中而不是撞唯一索引")]
    public void Import_SameRCNumber_DifferentExternalId_IsDuplicate()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            TestDb.SeedPlanWithItems();
            var service = new ReceiptService(10);

            var first = service.Import(MakeItem("RC-IDEM-1", "EXT-BATCH-001"));
            Assert.False(first.IsDuplicate);
            Assert.Single(first.Orders);

            // 水位重叠窗口内 ERP 重推同一张单，外部标识换成了新批次号
            var second = service.Import(MakeItem("RC-IDEM-1", "EXT-BATCH-002"));

            Assert.True(second.IsDuplicate);
            Assert.Equal("RC-IDEM-1", second.Receipt.RCNumber);
            // 幂等命中沿用既有契约：不回带单号，调用方据 IsDuplicate 跳过建单
            Assert.Empty(second.Orders);

            // 库里只有一张收货单、一张检验单，没有重复建单
            Assert.NotNull(Receipt.Finder.FindByRCNumber("RC-IDEM-1"));
            Assert.Single(InspectionOrder.Finder.FindAllByRCNumbers(["RC-IDEM-1"]));
        }
        finally
        {
            TestDb.Cleanup(dbPath);
        }
    }

    [Fact(DisplayName = "收货建单：同一张单内行号重复给业务失败，不是数据库唯一索引报错")]
    public void Import_DuplicateLineNo_ThrowsBusinessException()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            TestDb.SeedPlanWithItems();
            var service = new ReceiptService(10);

            var item = MakeItem("RC-IDEM-2", "EXT-BATCH-101");
            // 上游把同一行推了两遍（行号相同、序号也相同）
            item.Lines.Add(new ReceiptSyncLine
            {
                RCLineNo = 1,
                PONumber = "PO-IDEM",
                POLineNo = "10",
                SequenceNo = 1,
                ItemCode = "M001",
                OrderQty = 10,
                ReceivedQty = 10
            });

            var ex = Assert.Throws<IqcBusinessException>(() => service.Import(item));

            Assert.Contains("行号重复", ex.Message, StringComparison.Ordinal);
            // 事务整体回滚：不留半成品收货单
            Assert.Null(Receipt.Finder.FindByRCNumber("RC-IDEM-2"));
            Assert.Empty(InspectionOrder.Finder.FindAllByRCNumbers(["RC-IDEM-2"]));
        }
        finally
        {
            TestDb.Cleanup(dbPath);
        }
    }

    [Fact(DisplayName = "收货建单：外部标识重复（RC 号不同）也判幂等命中")]
    public void Import_SameExternalId_DifferentRCNumber_IsDuplicate()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            TestDb.SeedPlanWithItems();
            var service = new ReceiptService(10);

            var first = service.Import(MakeItem("RC-IDEM-3", "EXT-SAME"));
            Assert.False(first.IsDuplicate);

            // 同一张外部单据、RC 号被改（保留外部标识查重的兜底能力）
            var second = service.Import(MakeItem("RC-IDEM-3-B", "EXT-SAME"));

            Assert.True(second.IsDuplicate);
            Assert.Equal("RC-IDEM-3", second.Receipt.RCNumber);
        }
        finally
        {
            TestDb.Cleanup(dbPath);
        }
    }
}
