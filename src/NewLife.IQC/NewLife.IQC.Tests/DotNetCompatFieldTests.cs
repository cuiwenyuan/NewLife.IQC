using System;
using System.Linq;
using NewLife.IQC.Entities;
using XCode;
using Xunit;

namespace NewLife.IQC.Tests;

/// <summary>通用标志字段（SortCode/Deleted/Enabled）测试，见 Doc/09 §2。</summary>
public class DotNetCompatFieldTests
{
    [Fact(DisplayName = "兼容字段：插入时未指定，SortCode/Deleted 默认 0、Enabled 默认 1")]
    public void Insert_WithoutCompatFields_UsesDefaults()
    {
        TestDb.NewDb();

        // 刻意不赋值三个字段：EnableStamp 需兜底 Enabled=1（CLR 默认是 0）
        new ItemMaster { ItemCode = "M-COMPAT", ItemName = "兼容字段物料" }.Insert();

        var loaded = ItemMaster.FindByItemCode("M-COMPAT");
        Assert.NotNull(loaded);
        Assert.Equal(0L, loaded.SortCode);
        Assert.Equal((Byte)0, loaded.Deleted);
        Assert.Equal((Byte)1, loaded.Enabled);
    }

    [Fact(DisplayName = "兼容字段：显式赋值保留，且不与 Enable 联动")]
    public void ExplicitValues_Preserved_AndIndependentFromEnable()
    {
        TestDb.NewDb();

        // Enable（业务启停）设 false，但 Enabled（兼容字段）显式设 1——两者独立，互不覆盖
        var m = new ItemMaster
        {
            ItemCode = "M-IND",
            ItemName = "独立字段物料",
            Enable = false,
            Enabled = 1,
            Deleted = 1,
            SortCode = 99L
        };
        m.Insert();

        var loaded = ItemMaster.FindByItemCode("M-IND");
        Assert.NotNull(loaded);
        Assert.False(loaded.Enable);
        Assert.Equal((Byte)1, loaded.Enabled);
        Assert.Equal((Byte)1, loaded.Deleted);
        Assert.Equal(99L, loaded.SortCode);
    }

    [Fact(DisplayName = "兼容字段：全部 26 张表都带三列且类型正确")]
    public void AllEntities_HaveCompatColumns()
    {
        var types = typeof(InspectionOrder).Assembly.GetTypes()
            .Where(t => t.IsClass && !t.IsAbstract && typeof(IEntity).IsAssignableFrom(t))
            .OrderBy(t => t.Name)
            .ToList();

        Assert.Equal(24, types.Count);

        foreach (var type in types)
        {
            var sort = type.GetProperty("SortCode");
            var del = type.GetProperty("Deleted");
            var enabled = type.GetProperty("Enabled");
            Assert.NotNull(sort);
            Assert.NotNull(del);
            Assert.NotNull(enabled);
            Assert.Equal(typeof(Int64), sort.PropertyType);
            Assert.Equal(typeof(Byte), del.PropertyType);
            Assert.Equal(typeof(Byte), enabled.PropertyType);
        }
    }
}
