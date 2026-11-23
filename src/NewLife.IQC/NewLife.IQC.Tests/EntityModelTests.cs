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

        Assert.Equal(21, types.Count);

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

    [Fact(DisplayName = "Supplier 以自然键 SupplierCode 为主键")]
    public void Supplier_PrimaryKey_IsSupplierCode()
    {
        var field = Supplier.Meta.Table.FindByName("SupplierCode");
        Assert.NotNull(field);
        Assert.Equal("SupplierCode", field.Name);
        Assert.True(field.PrimaryKey, "SupplierCode 应声明为主键");
    }
}
