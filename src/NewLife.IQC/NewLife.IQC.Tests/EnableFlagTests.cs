using System;
using System.Linq;
using NewLife.IQC.Entities;
using NewLife.IQC.Entities.State;
using XCode;
using XCode.DataAccessLayer;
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
        new ItemMaster { ItemCode = "M-DEF", ItemName = "默认启用物料" }.Insert();

        var loaded = ItemMaster.FindByItemCode("M-DEF");
        Assert.NotNull(loaded);
        Assert.True(loaded.Enable);
    }

    [Fact(DisplayName = "启停标志：显式置 false 不被默认值覆盖")]
    public void Insert_ExplicitFalse_Preserved()
    {
        TestDb.NewDb();

        new ItemMaster { ItemCode = "M-OFF", ItemName = "已停用物料", Enable = false }.Insert();

        var loaded = ItemMaster.FindByItemCode("M-OFF");
        Assert.NotNull(loaded);
        Assert.False(loaded.Enable);
    }

    [Fact(DisplayName = "启停标志：停用物料不出现在启用列表，重新启用后回归")]
    public void DisabledItemMaster_HiddenFromActiveList()
    {
        TestDb.NewDb();

        new ItemMaster { ItemCode = "M-A", ItemName = "物料A", Enable = true }.Insert();
        new ItemMaster { ItemCode = "M-B", ItemName = "物料B", Enable = false }.Insert();

        var active = ItemMaster.FindAllActive();
        Assert.Single(active);
        Assert.Equal("M-A", active[0].ItemCode);

        // 停用是可逆的：改回 true 立即恢复可选（历史单据不受影响，由其他测试覆盖）
        var b = ItemMaster.FindByItemCode("M-B");
        b.Enable = true;
        b.Update();

        Assert.Equal(2, ItemMaster.FindAllActive().Count);
    }

    [Fact(DisplayName = "启停标志：全部 21 张表都带 Enable 列")]
    public void AllEntities_HaveEnableColumn()
    {
        // Model.xml 新增表时若忘记加列，本断言立刻失败（与 Doc/03 §1.2 的「全表统一」对齐）
        var types = typeof(InspectionOrder).Assembly.GetTypes()
            .Where(t => t.IsClass && !t.IsAbstract && typeof(IEntity).IsAssignableFrom(t))
            .OrderBy(t => t.Name)
            .ToList();

        Assert.Equal(21, types.Count);

        foreach (var type in types)
        {
            var property = type.GetProperty("Enable");
            Assert.NotNull(property);
            Assert.Equal(typeof(Boolean), property.PropertyType);
        }
    }

    [Fact(DisplayName = "启停标志：新实体初始值默认启用（魔方新增表单显示 1，2026-11-24）")]
    public void NewEntity_InitialValue_DefaultsToEnabled()
    {
        // 根因：EntityFactory.Create(true)（魔方新增表单的实体来源）不填 Model.xml 的 DefaultValue，
        // 初始值是 CLR 默认 0；表单把 0 提交回去会被当作「显式赋值」，EnableStamp 不再兜底 → 落库 0。
        // 修复：Entities/State/EntityDefaults.cs 给每个业务实体的无参构造补 Enable=true、Enabled=1。
        var factory = EntityFactory.CreateFactory(typeof(InspectPlan));
        var created = (InspectPlan)factory.Create(true);

        Assert.Equal((Byte)1, created.Enabled);
        Assert.True(created.Enable);

        Assert.Equal((Byte)1, new Supplier().Enabled);
        Assert.Equal((Byte)1, new InspectItemDict().Enabled);
        Assert.True(new SysParam().Enable);
    }

    [Fact(DisplayName = "启停标志：新实体落库后 Enabled=1，显式停用仍被尊重")]
    public void Insert_NewEntity_EnabledDefaultsToOne()
    {
        TestDb.NewDb();

        // 模拟魔方表单提交：实体来自工厂（构造默认已启用），即便前台字段仍提交 0，也应能区分显式停用
        var plan = (InspectPlan)EntityFactory.CreateFactory(typeof(InspectPlan)).Create(true);
        plan.PlanCode = "PLAN-DEF-TEST";
        plan.Status = "Published";
        plan.Insert();

        var loaded = InspectPlan.FindById(plan.Id);
        Assert.NotNull(loaded);
        Assert.Equal((Byte)1, loaded.Enabled);
        Assert.True(loaded.Enable);

        // 显式停用（表单或业务代码把 Enabled 改 0）不被默认值覆盖
        var off = new ItemMaster { ItemCode = "M-EN0", ItemName = "通用标志停用", Enabled = 0 };
        EnableStamp.Fill(off);
        off.Insert();

        var loadedOff = ItemMaster.FindByItemCode("M-EN0");
        Assert.NotNull(loadedOff);
        Assert.Equal((Byte)0, loadedOff.Enabled);
        Assert.True(loadedOff.Enable); // Enable 与 Enabled 独立，互不改写
    }
}
