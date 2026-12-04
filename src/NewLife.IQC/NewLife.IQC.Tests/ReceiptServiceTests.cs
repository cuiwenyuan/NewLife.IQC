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
        InspectPlanLine.Meta.Table.ConnName = connName; InspectPlanLine.Meta.ConnName = connName;
        ItemDimensionSpec.Meta.Table.ConnName = connName; ItemDimensionSpec.Meta.ConnName = connName;
        InspectItem.Meta.Table.ConnName = connName; InspectItem.Meta.ConnName = connName;
        InspectionOrder.Meta.Table.ConnName = connName; InspectionOrder.Meta.ConnName = connName;
        InspectOrderItem.Meta.Table.ConnName = connName; InspectOrderItem.Meta.ConnName = connName;
        InspectRecord.Meta.Table.ConnName = connName; InspectRecord.Meta.ConnName = connName;
        ItemMaster.Meta.Table.ConnName = connName; ItemMaster.Meta.ConnName = connName;
        Supplier.Meta.Table.ConnName = connName; Supplier.Meta.ConnName = connName;
        return dbPath;
    }

    private static void SeedPlanWithItems()
    {
        var item = new ItemMaster { ItemCode = "M001", ItemName = "测试物料", Enable = true };
        item.Insert();

        new InspectItem { InspectItemCode = "V001", ItemName = "外观检查", Category = "Visual", Enable = true }.Insert();
        new InspectItem
        {
            InspectItemCode = "D001",
            ItemName = "长度",
            Category = "Dimension",
            Enable = true
        }.Insert();

        var plan = new InspectPlan { ItemCode = "M001", PlanCode = "P-M001", Version = 1, Status = "Published", IsDefault = true };
        plan.Insert();

        // 方案已模板化：绑定关系改为料号指向方案（锁 PlanId）
        item.DefaultVisualPlanId = plan.Id;
        item.Update();

        new InspectPlanLine
        {
            PlanId = plan.Id,
            InspectItemCode = "V001",
            Category = "Visual",
            IsApplicable = true,
            Ac = 0
        }.Insert();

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

        TestDb.SeedDimensionSpec("M001", "D001", 50m, 50.10m, 49.90m);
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
                ItemCode = "M001",
                OrderQty = 100,
                ReceivedQty = 100,
                InspectCount = 0
            };

            var result = new ReceiptService(10).GenerateFromReceipt(receipt, new List<ReceiptLine> { line });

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
            Assert.Equal("M001", order.ItemCode);

            // 检验项：2 项（外观+尺寸），来源 FromPlan
            var items = InspectOrderItem.FindAll(InspectOrderItem.Col.OrderId == order.Id);
            Assert.Equal(2, items.Count);
            var visual = items.Find(i => i.Category == "Visual");
            var dimension = items.Find(i => i.Category == "Dimension");
            Assert.NotNull(visual);
            Assert.NotNull(dimension);
            Assert.Equal(SamplingService.SourceFromPlan, visual.Source);
            Assert.Equal(5, visual.SampleCount);
            Assert.Equal(3, dimension.SampleCount);

            // 逐件网格：5+3=8 行；目视默认合格、尺寸默认 None(未录)
            var records = InspectRecord.FindAll(InspectRecord.Col.OrderId == order.Id);
            Assert.Equal(8, records.Count);
            Assert.All(InspectRecord.FindAll(InspectRecord.Col.ItemId == visual.Id), r => Assert.Equal(InspectionJudger.Pass, r.PassFail));
            Assert.All(InspectRecord.FindAll(InspectRecord.Col.ItemId == dimension.Id), r => Assert.Equal(InspectionJudger.None, r.PassFail));
        }
        finally
        {
            TestDb.Cleanup(dbPath);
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
                ItemCode = "M001",
                OrderQty = 100,
                ReceivedQty = 100
            };

            var first = svc.GenerateFromReceipt(MakeReceipt(), new List<ReceiptLine> { MakeLine() });
            Assert.False(first.IsDuplicate);
            Assert.Single(first.Orders);

            var second = svc.GenerateFromReceipt(MakeReceipt(), new List<ReceiptLine> { MakeLine() });
            Assert.True(second.IsDuplicate);
            Assert.Empty(second.Orders);
        }
        finally
        {
            TestDb.Cleanup(dbPath);
        }
    }

    [Fact(DisplayName = "无方案：降级建空单（PlanId=0、无快照行），不再中断收货建单")]
    public void Generate_NoPlan_CreatesEmptyOrder()
    {
        var dbPath = NewDb();
        try
        {
            new ItemMaster { ItemCode = "M002", ItemName = "无方案物料", Enable = true }.Insert();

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
                ItemCode = "M002",
                OrderQty = 50,
                ReceivedQty = 50
            };

            var result = new ReceiptService(10).GenerateFromReceipt(receipt, new List<ReceiptLine> { line });

            Assert.False(result.IsDuplicate);
            var order = Assert.Single(result.Orders);
            Assert.Equal(0, order.PlanId);
            Assert.Equal(0, order.PlanVersion);
            Assert.Equal(0, order.VisualPlanId);
            Assert.Equal(0, order.FunctionPlanId);
            Assert.Equal(0, order.DimensionPlanId);
            Assert.Equal("Pending", order.Status);

            // 无快照行：录入页首次手动添加检验项
            Assert.Empty(InspectOrderItem.FindAllByOrderId(order.Id));

            var warning = Assert.Single(result.NoPlanWarnings);
            Assert.Contains("暂无可用检验方案", warning);
            Assert.Contains("M002", warning);
        }
        finally
        {
            TestDb.Cleanup(dbPath);
        }
    }

    [Fact(DisplayName = "默认方案：版本由料号锁定，不随同编码方案的最新版本漂移")]
    public void FindDefaultPublished_LocksVersionByItem()
    {
        var dbPath = NewDb();
        try
        {
            var item = new ItemMaster { ItemCode = "M-LOCK", ItemName = "锁版本物料", Enable = true };
            item.Insert();

            // 同编码两个版本：v1 已发布、v2 草稿
            var v1 = new InspectPlan { ItemCode = "M-LOCK", PlanCode = "P-LOCK", Version = 1, Status = "Published", IsDefault = true };
            v1.Insert();
            var v2 = new InspectPlan { ItemCode = "M-LOCK", PlanCode = "P-LOCK", Version = 2, Status = "Draft" };
            v2.Insert();

            // 料号未配置默认方案 → null（不由 ItemCode 反查兜底）
            Assert.Null(InspectPlan.FindDefaultPublished("M-LOCK"));

            // 指向 v1 → 取 v1，而不是「同编码里版本号最大的 v2」
            item.DefaultVisualPlanId = v1.Id;
            item.Update();
            var plan = InspectPlan.FindDefaultPublished("M-LOCK");
            Assert.NotNull(plan);
            Assert.Equal(v1.Id, plan.Id);
            Assert.Equal(1, plan.Version);

            // 方案被退回草稿 → 按未配置处理，不静默降级到别的版本
            v1.Status = "Draft";
            v1.Update();
            Assert.Null(InspectPlan.FindDefaultPublished("M-LOCK"));

            // 升级为受控动作：v2 发布后把料号指针切过去，整体换版
            v1.Status = "Published";
            v1.Update();
            v2.Status = "Published";
            v2.Update();
            item.DefaultVisualPlanId = v2.Id;
            item.Update();
            plan = InspectPlan.FindDefaultPublished("M-LOCK");
            Assert.NotNull(plan);
            Assert.Equal(v2.Id, plan.Id);
            Assert.Equal(2, plan.Version);

            // 停用的方案同样视为不可用
            v2.Enable = false;
            v2.Update();
            Assert.Null(InspectPlan.FindDefaultPublished("M-LOCK"));
        }
        finally
        {
            TestDb.Cleanup(dbPath);
        }
    }

    [Fact(DisplayName = "共用模板：两个料号指向同一方案，各自建单成功且快照同一 PlanId")]
    public void Generate_SharedPlan_ServesMultipleItems()
    {
        var dbPath = NewDb();
        try
        {
            // 只维护一份方案模板
            new InspectItem { InspectItemCode = "V001", ItemName = "外观检查", Category = "Visual", Enable = true }.Insert();
            new InspectItem { InspectItemCode = "D001", ItemName = "长度", Category = "Dimension", Enable = true }.Insert();

            var plan = new InspectPlan { PlanCode = "P-SHARED", Version = 1, Status = "Published", IsDefault = true };
            plan.Insert();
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

            // 两个料号共用同一份模板；尺寸标准值按料号各自在规格表里维护
            foreach (var code in new[] { "M-SHARED-1", "M-SHARED-2" })
            {
                var item = new ItemMaster { ItemCode = code, ItemName = $"共用模板物料{code}", Enable = true };
                item.Insert();
                item.DefaultVisualPlanId = plan.Id;
                item.Update();
                TestDb.SeedDimensionSpec(code, "D001", 50m, 50.10m, 49.90m);
            }

            var receipt = new Receipt
            {
                RCNumber = "RC-SHARED",
                SupplierCode = "S001",
                ReceivedQty = 200,
                ReceiptDate = DateTime.Now,
                ExternalReceiptId = "EXT-SHARED",
                Source = "Api"
            };
            var lines = new List<ReceiptLine>();
            for (var i = 1; i <= 2; i++)
            {
                lines.Add(new ReceiptLine
                {
                    RCNumber = "RC-SHARED",
                    RCLineNo = i,
                    PONumber = "PO-SHARED",
                    POLineNo = $"{i}0",
                    SequenceNo = i,
                    ItemCode = $"M-SHARED-{i}",
                    OrderQty = 100,
                    ReceivedQty = 100
                });
            }

            var result = new ReceiptService(10).GenerateFromReceipt(receipt, lines);

            // 两行各成一单，且都锁定同一份方案（证明复用成立、互不干扰）
            Assert.False(result.IsDuplicate);
            Assert.Equal(2, result.Orders.Count);
            Assert.All(result.Orders, o => Assert.Equal(plan.Id, o.PlanId));
            Assert.All(result.Orders, o => Assert.Equal(1, o.PlanVersion));
            Assert.NotEqual(result.Orders[0].OrderNo, result.Orders[1].OrderNo);

            // 检验项与逐件网格各自独立生成，不串单
            foreach (var order in result.Orders)
            {
                var items = InspectOrderItem.FindAll(InspectOrderItem.Col.OrderId == order.Id);
                Assert.Equal(2, items.Count);
                var records = InspectRecord.FindAll(InspectRecord.Col.OrderId == order.Id);
                Assert.Equal(8, records.Count);
            }
            Assert.All(InspectRecord.FindAll(InspectRecord.Col.OrderId == result.Orders[0].Id),
                r => Assert.Equal(result.Orders[0].Id, r.OrderId));

            // 模板仍然只有一份，料号只是指针
            Assert.Single(InspectPlan.FindAll());
            Assert.Equal(2, InspectPlanLine.FindAllByPlanId(plan.Id).Count);
        }
        finally
        {
            TestDb.Cleanup(dbPath);
        }
    }
}
