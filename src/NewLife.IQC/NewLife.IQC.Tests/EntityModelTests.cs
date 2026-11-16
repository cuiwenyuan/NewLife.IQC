using NewLife.IQC.Entities;
using Xunit;

namespace NewLife.IQC.Tests;

/// <summary>
/// 实体元数据单元测试：验证 XCode 生成实体的表名、主键与命名约定（对应 xml-comment-enrichment / newlife-global-standards）。
/// 纯内存反射，不触达数据库，属于 testing-strategy 的单元测试范畴。
/// 注：XCode 的 Fields 索引器按序号访问，按名称取字段须用 Meta.Table.FindByName。
/// </summary>
public class EntityModelTests
{
    [Fact(DisplayName = "InspectionOrder 表名须与类名一致")]
    public void InspectionOrder_TableName_MatchesClass()
    {
        Assert.Equal("InspectionOrder", InspectionOrder.Meta.TableName);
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
