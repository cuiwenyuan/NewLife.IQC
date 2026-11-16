using System;
using System.IO;
using NewLife.IQC.Entities;
using XCode;
using XCode.DataAccessLayer;
using Xunit;

namespace NewLife.IQC.Tests;

/// <summary>
/// 集成测试：以 SQLite 文件库验证 XCode 实体映射与基础 CRUD（对应 testing-strategy 的集成测试）。
/// 复用开发/测试环境同源数据库（SQLite），测试结束时清理临时库文件。
/// </summary>
public class EntityCrudTests
{
    [Fact(DisplayName = "SQLite 下 Supplier 可插入并经主键回查")]
    public void Supplier_SqliteInsertAndFind()
    {
        var dbPath = Path.Combine(Path.GetTempPath(), $"iqc_test_{Guid.NewGuid():N}.db");
        try
        {
            // 指向 SQLite 文件库；XCode 首次访问时按实体元数据自动建表（CheckTableWhenFirstUse）。
            // 第三/四参传 null，由 XCode 依据连接串（文件型 Data Source）自动识别 SQLite 提供程序，
            // 与 Web 的 appsettings 行为一致（SQLite 提供程序类型为 internal，不可直接 typeof）。
            // Pooling=false 使每次访问后释放文件句柄，便于测试结束清理临时库文件。
            DAL.AddConnStr("Default", $"Data Source={dbPath};Pooling=false;", null, null);

            // 生成实体的 [BindTable(ConnName="")] 表示“使用默认连接名”；测试宿主无 appsettings，
            // 默认连接名为 null。按 XCode 规范（TableItem.ConnName 备注“可在启动时修改用于全局分表分库”）
            // 显式设置全局连接名；同时设置线程级 Meta.ConnName 以覆盖 Insert 等直连路径。
            Supplier.Meta.Table.ConnName = "Default";
            Supplier.Meta.ConnName = "Default";

            var code = "SUP-" + Guid.NewGuid().ToString("N")[..8];
            var supplier = new Supplier
            {
                SupplierCode = code,
                Name = "测试供应商",
                IsActive = true
            };
            var affected = supplier.Insert();
            Assert.Equal(1, affected);

            var loaded = Supplier.Find(Supplier._.SupplierCode == code);
            Assert.NotNull(loaded);
            Assert.Equal("测试供应商", loaded.Name);
            Assert.True(loaded.IsActive);
        }
        finally
        {
            // XCode 可能仍持有连接，删除失败属清理范畴，不计入断言结果（临时文件位于系统 Temp 目录）。
            try
            {
                if (File.Exists(dbPath)) File.Delete(dbPath);
            }
            catch (IOException)
            {
            }
        }
    }
}
