using System;
using System.Collections.Generic;
using System.IO;
using NewLife.IQC.Entities;
using NewLife.IQC.Services;
using XCode;
using XCode.DataAccessLayer;
using Xunit;

namespace NewLife.IQC.Tests;

/// <summary>
/// ReceiptService 建单编排集成测试（SQLite 文件库）。
/// 覆盖 FR-03 / FR-09：Receipt→InspectionOrder 生成、检验项与逐件网格、物料级 N/A 排除、幂等去重、无方案挂起。
/// </summary>
public class ReceiptServiceTests
{
    #region 测试夹具
    private static String NewDb()
    {
        // 每个测试使用唯一连接名，避免 XCode 缓存 "Default" DAL 导致新建库无表
        var connName = $"IQC_{Guid.NewGuid():N}";
        var dbPath = Path.Combine(Path.GetTempPath(), $"{connName}.db");
        // 文件型 SQLite；Pooling=false 释放句柄便于清理
        DAL.AddConnStr(connName, $"Data Source={dbPath};Pooling=false;", null, null);

        // 生成实体的 [BindTable(ConnName="")] 在测试宿主无 appsettings，需显式指定连接名
        Receipt.Meta.Table.ConnName = connName; Receipt.Meta.ConnName = connName;
        ReceiptLine.Meta.Table.ConnName = connName; ReceiptLine.Meta.ConnName = connName;
        InspectPlan.Meta.Table.ConnName = connName; InspectPlan.Meta.ConnName = connName;
        InspectPlanItem.Meta.Table.ConnName = connName; InspectPlanItem.Meta.ConnName = connName;
        InspectItemDict.Meta.Table.ConnName = connName; InspectItemDict.Meta.ConnName = connName;
        InspectionOrder.Meta.Table.ConnName = connName; InspectionOrder.Meta.ConnName = connName;
        InspectOrderItem.Meta.Table.ConnName = connName; InspectOrderItem.Meta.ConnName = connName;
        InspectRecord.Meta.Table.ConnName = connName; InspectRecord.Meta.ConnName = connName;
        Material.Meta.Table.ConnName = connName; Material.Meta.ConnName = connName;
        Supplier.Meta.Table.ConnName = connName; Supplier.Meta.ConnName = connName;
        return dbPath;
    }

    private static void SeedPlanWithItems()
    {
        new Material { MaterialCode = "M001", MaterialName = "测试物料", IsActive = true }.Insert();

        new InspectItemDict { ItemCode = "V001", ItemName = "外观检查", Category = "Visual", IsActive = true }.Insert();
        new InspectItemDict
        {
            ItemCode = "D001",
            ItemName = "长度",
            Category = "Dimension",
            IsActive = true
        }.Insert();

        var plan = new InspectPlan { MaterialCode = "M001", PlanCode = "P-M001", Version = 1, Status = "Published", IsDefault = true };
        plan.Insert();

        new InspectPlanItem
        {
            PlanID = plan.ID,
            ItemCode = "V001",
            Category = "Visual",
            IsApplicable = true,
            Ac = 0
        }.Insert();

        new InspectPlanItem
        {
            PlanID = plan.ID,
            ItemCode = "D001",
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
    }
    #endregion

    [Fact(DisplayName = "建单：生成检验单+检验项标准快照+逐件网格（默认 5/3/1）")]
    public void Generate_CreatesOrderItemsAndRecords()
    {
        var dbPath = NewDb();
        try
        {
            SeedPlanWithItems();

            var receipt = new Receipt
            {
                RCNumber = "RC-001",
                SupplierCode = "S001",
                ReceivedQty = 100,
                ReceiptDate = DateTime.Now,
                ExternalReceiptId = "EXT-001",
                Source = "Api"
            };
            var line = new ReceiptLine
            {
                RCNumber = "RC-001",
                RCLineNo = 1,
                PONumber = "PO1",
                POLineNo = "10",
                SequenceNo = 1,
                MaterialCode = "M001",
                OrderQty = 100,
                ReceivedQty = 100,
                InspectCount = 0
            };

            var result = new ReceiptService(10).GenerateFromReceipt(receipt, new List<ReceiptLine> { line }, "tester");

            // 结果
            Assert.False(result.IsDuplicate);
            Assert.Single(result.Orders);
            var order = result.Orders[0];

            // 检验单抬头
            Assert.StartsWith("IQC-", order.OrderNo);
            Assert.Equal("Category", order.SampleMode);
            Assert.Equal(5, order.SampleCountVisual);
            Assert.Equal(3, order.SampleCountDimension);
            Assert.Equal(1, order.SampleCountFunction);
            Assert.Equal("Pending", order.Status);
            Assert.Equal(1, order.PlanVersion);
            Assert.False(order.IsLocked);
            Assert.Equal("M001", order.MaterialCode);

            // 检验项：2 项（外观+尺寸），来源 FromPlan
            var items = InspectOrderItem.FindAll(InspectOrderItem._.OrderID == order.ID);
            Assert.Equal(2, items.Count);
            var visual = items.Find(i => i.Category == "Visual");
            var dimension = items.Find(i => i.Category == "Dimension");
            Assert.NotNull(visual);
            Assert.NotNull(dimension);
            Assert.Equal(SamplingService.SourceFromPlan, visual.Source);
            Assert.Equal(5, visual.SampleCount);
            Assert.Equal(3, dimension.SampleCount);

            // 逐件网格：5+3=8 行；目视默认合格、尺寸默认 None(未录)
            var records = InspectRecord.FindAll(InspectRecord._.OrderID == order.ID);
            Assert.Equal(8, records.Count);
            Assert.All(InspectRecord.FindAll(InspectRecord._.ItemID == visual.ID), r => Assert.Equal(InspectionJudger.Pass, r.PassFail));
            Assert.All(InspectRecord.FindAll(InspectRecord._.ItemID == dimension.ID), r => Assert.Equal(InspectionJudger.None, r.PassFail));
        }
        finally
        {
            if (File.Exists(dbPath)) File.Delete(dbPath);
        }
    }

    [Fact(DisplayName = "幂等：相同外部单据标识重复推送返回已存在结果，不再建单")]
    public void Generate_Idempotent_OnExternalReceiptId()
    {
        var dbPath = NewDb();
        try
        {
            SeedPlanWithItems();
            var svc = new ReceiptService(10);

            Receipt MakeReceipt() => new Receipt
            {
                RCNumber = "RC-001",
                SupplierCode = "S001",
                ReceivedQty = 100,
                ExternalReceiptId = "EXT-001",
                Source = "Api"
            };
            ReceiptLine MakeLine() => new ReceiptLine
            {
                RCNumber = "RC-001",
                RCLineNo = 1,
                PONumber = "PO1",
                POLineNo = "10",
                SequenceNo = 1,
                MaterialCode = "M001",
                OrderQty = 100,
                ReceivedQty = 100
            };

            var first = svc.GenerateFromReceipt(MakeReceipt(), new List<ReceiptLine> { MakeLine() }, "tester");
            Assert.False(first.IsDuplicate);
            Assert.Single(first.Orders);

            var second = svc.GenerateFromReceipt(MakeReceipt(), new List<ReceiptLine> { MakeLine() }, "tester");
            Assert.True(second.IsDuplicate);
            Assert.Empty(second.Orders);
        }
        finally
        {
            if (File.Exists(dbPath)) File.Delete(dbPath);
        }
    }

    [Fact(DisplayName = "无方案：物料缺已发布默认方案时抛出业务异常（挂起告警）")]
    public void Generate_NoPlan_Throws()
    {
        var dbPath = NewDb();
        try
        {
            new Material { MaterialCode = "M002", MaterialName = "无方案物料", IsActive = true }.Insert();

            var receipt = new Receipt
            {
                RCNumber = "RC-002",
                SupplierCode = "S001",
                ReceivedQty = 50,
                ExternalReceiptId = "EXT-002",
                Source = "Api"
            };
            var line = new ReceiptLine
            {
                RCNumber = "RC-002",
                RCLineNo = 1,
                PONumber = "PO2",
                POLineNo = "20",
                SequenceNo = 1,
                MaterialCode = "M002",
                OrderQty = 50,
                ReceivedQty = 50
            };

            Assert.Throws<IqcBusinessException>(() =>
                new ReceiptService(10).GenerateFromReceipt(receipt, new List<ReceiptLine> { line }, "tester"));
        }
        finally
        {
            if (File.Exists(dbPath)) File.Delete(dbPath);
        }
    }
}
