using System;
using System.Linq;
using NewLife.IQC.Entities;
using XCode;
using Xunit;

namespace NewLife.IQC.Tests;

/// <summary>启停标志 Enable 测试（Doc/03 §1.2）：默认启用、显式停用、全表覆盖。</summary>
public class EnableFlagTests
{
    [Fact(DisplayName = "启停标志：插入时未指定 Enable 默认落 true")]
    public void Insert_WithoutEnable_DefaultsToTrue()
    {
        TestDb.NewDb();

        // 刻意不赋值：DefaultValue="1" 应在 INSERT 时生效，否则新数据会「生下来就是停用」
        new Material { MaterialCode = "M-DEF", MaterialName = "默认启用物料" }.Insert();

        var loaded = Material.FindByKey("M-DEF");
        Assert.NotNull(loaded);
        Assert.True(loaded.Enable);
    }

    [Fact(DisplayName = "启停标志：显式置 false 不被默认值覆盖")]
    public void Insert_ExplicitFalse_Preserved()
    {
        TestDb.NewDb();

        new Material { MaterialCode = "M-OFF", MaterialName = "已停用物料", Enable = false }.Insert();

        var loaded = Material.FindByKey("M-OFF");
        Assert.NotNull(loaded);
        Assert.False(loaded.Enable);
    }

    [Fact(DisplayName = "启停标志：停用物料不出现在启用列表，重新启用后回归")]
    public void DisabledMaterial_HiddenFromActiveList()
    {
        TestDb.NewDb();

        new Material { MaterialCode = "M-A", MaterialName = "物料A", Enable = true }.Insert();
        new Material { MaterialCode = "M-B", MaterialName = "物料B", Enable = false }.Insert();

        var active = Material.FindAllActive();
        Assert.Single(active);
        Assert.Equal("M-A", active[0].MaterialCode);

        // 停用是可逆的：改回 true 立即恢复可选（历史单据不受影响，由其他测试覆盖）
        var b = Material.FindByKey("M-B");
        b.Enable = true;
        b.Update();

        Assert.Equal(2, Material.FindAllActive().Count);
    }

    [Fact(DisplayName = "启停标志：全部 19 张表都带 Enable 列")]
    public void AllEntities_HaveEnableColumn()
    {
        // Model.xml 新增表时若忘记加列，本断言立刻失败（与 Doc/03 §1.2 的「全表统一」对齐）
        var types = typeof(InspectionOrder).Assembly.GetTypes()
            .Where(t => t.IsClass && !t.IsAbstract && typeof(IEntity).IsAssignableFrom(t))
            .OrderBy(t => t.Name)
            .ToList();

        Assert.Equal(19, types.Count);

        foreach (var type in types)
        {
            var property = type.GetProperty("Enable");
            Assert.NotNull(property);
            Assert.Equal(typeof(Boolean), property.PropertyType);
        }
    }
}
