using System;
using System.Linq;
using System.Reflection;
using NewLife.IQC.Entities;
using XCode;
using XCode.DataAccessLayer;
using Xunit;

namespace NewLife.IQC.Tests;

/// <summary>
/// 实体元数据单元测试：验证 XCode 生成实体的表名、主键与命名约定（对应 xml-comment-enrichment / newlife-global-standards）。
/// 纯内存反射，不触达数据库，属于 testing-strategy 的单元测试范畴。
/// 注：XCode 的 Fields 索引器按序号访问，按名称取字段须用 Meta.Table.FindByName。
/// </summary>
public class EntityModelTests
{
    [Fact(DisplayName = "物理表名统一带 IQC_ 前缀，类名保持不带前缀")]
    public void AllTables_UseIqcPrefix()
    {
        // 业务表与魔方框架表（User / Menu / Role / AccessRule…）同库共存，
        // 物理表名统一加 IQC_ 前缀区分；C# 类名刻意不加，避免牵连 DTO / 控制器 / 前端。
        var types = typeof(InspectionOrder).Assembly.GetTypes()
            .Where(t => t.IsClass && !t.IsAbstract && typeof(IEntity).IsAssignableFrom(t))
            .OrderBy(t => t.Name)
            .ToList();

        Assert.Equal(26, types.Count);

        foreach (var type in types)
        {
            // 生成的 [BindTable("IQC_xxx")] 第一个参数就是物理表名，比反射 Meta 更直接
            var attr = type.GetCustomAttribute<BindTableAttribute>();
            Assert.NotNull(attr);
            Assert.Equal("IQC_" + type.Name, attr.Name);
        }
    }

    [Fact(DisplayName = "布尔字段须遵循 IsXxx/HasXxx 命名约定（IsLocked 已修正）")]
    public void InspectionOrder_HasIsLockedField()
    {
        var field = InspectionOrder.Meta.Table.FindByName("IsLocked");
        Assert.NotNull(field);
        Assert.Equal("IsLocked", field.Name);
    }

    [Fact(DisplayName = "主键铁律：全部业务表主键必须是自增整数 Id（自然键一律降级为唯一索引）")]
    public void AllEntities_PrimaryKey_MustBeIdentityId()
    {
        // 2026-11-24 铁律钉死：Cube 框架只为整数主键自动补列表排序，
        // 自然键主键（Supplier/InspectItem/Defect 曾用业务码当主键）翻页到第二页
        // 会报 XCode「requires a sort column」。业务规范：主键一律自增 Id，业务码做唯一键。
        var types = typeof(InspectionOrder).Assembly.GetTypes()
            .Where(t => t.IsClass && !t.IsAbstract && typeof(IEntity).IsAssignableFrom(t))
            .OrderBy(t => t.Name)
            .ToList();

        Assert.Equal(26, types.Count);

        foreach (var type in types)
        {
            // Meta 是 Entity<T> 的泛型嵌套类，typeof(T).GetProperty("Meta") 取不到；走实体工厂最直接
            var table = EntityFactory.CreateFactory(type).Table;
            Assert.True(table != null, $"{type.Name} 应有实体元数据");

            var pk = table.PrimaryKeys?.FirstOrDefault();
            Assert.True(pk != null, $"{type.Name} 必须有主键");
            Assert.True(pk.IsIdentity, $"{type.Name} 主键必须是自增（Identity），实际 {pk.Name}");
            Assert.True(pk.Type == typeof(Int32) || pk.Type == typeof(Int64),
                $"{type.Name} 主键必须是整数类型，实际 {pk.Name}:{pk.Type.Name}");
            Assert.Equal("Id", pk.Name);
        }
    }

    [Fact(DisplayName = "字段序铁律：每表第一个列必须是 Id 主键（Model.xml 声明序 = 实体序 = 数据库 column_id 1）")]
    public void AllTables_FirstColumn_MustBeId()
    {
        // 2026-11-24 用户手动把数据库里全部 IQC_ 表的 Id 列重排到 column_id=1，
        // 代码侧三处顺序必须保持一致：Model.xml 列声明序（XCode 生成器依据）、生成实体属性序、库表列序。
        // 这里钉住 Model.xml 声明序（实体序由 xcode 按它生成，库序由重排脚本对齐）。
        var types = typeof(InspectionOrder).Assembly.GetTypes()
            .Where(t => t.IsClass && !t.IsAbstract && typeof(IEntity).IsAssignableFrom(t))
            .OrderBy(t => t.Name)
            .ToList();

        Assert.Equal(26, types.Count);

        foreach (var type in types)
        {
            var table = EntityFactory.CreateFactory(type).Table;
            var first = table.Fields.FirstOrDefault();
            Assert.True(first != null, $"{type.Name} 应有字段");
            Assert.Equal("Id", first.Name);
            Assert.True(first.PrimaryKey, $"{type.Name} 第一个列应是 Id 主键");
        }
    }

    [Fact(DisplayName = "业务码唯一键：SupplierCode/InspectItemCode/DefectCode 必须有唯一索引")]
    public void NaturalKeyColumns_MustHaveUniqueIndex()
    {
        AssertUniqueIndex(Supplier.Meta.Table, "SupplierCode");
        AssertUniqueIndex(InspectItem.Meta.Table, "InspectItemCode");
        AssertUniqueIndex(Defect.Meta.Table, "DefectCode");

        // ItemMaster 是既有先例（Id 主键 + ItemCode 唯一索引），一并在守卫范围内
        AssertUniqueIndex(ItemMaster.Meta.Table, "ItemCode");

        // ItemGroupMap 同口径（Id 主键 + ItemGroup 唯一索引，Doc/18 P1）
        AssertUniqueIndex(ItemGroupMap.Meta.Table, "ItemGroup");

        // Gauge 同口径（Id 主键 + GaugeCode 唯一索引，Doc/19 C-6）
        AssertUniqueIndex(Gauge.Meta.Table, "GaugeCode");
    }

    private static void AssertUniqueIndex(XCode.Configuration.TableItem table, String column)
    {
        // 索引定义挂在 DataTable（XCode.DataAccessLayer.IDataTable）上
        var indexes = table.DataTable?.Indexes;
        var hit = indexes?.Any(i => i.Unique && i.Columns is { Length: 1 } cols && cols[0].EqualIgnoreCase(column));
        Assert.True(hit == true, $"{table.TableName} 必须有 {column} 单列唯一索引");
    }
}
