using System;
using NewLife.IQC.Entities;
using Xunit;

namespace NewLife.IQC.Tests;

/// <summary>
/// 集成测试：以 SQLite 文件库验证 XCode 实体映射与基础 CRUD（对应 testing-strategy 的集成测试）。
/// </summary>
/// <remarks>
/// <para>2026-12-10 改为走 <see cref="TestDb.NewDb"/>：原实现自己 <c>DAL.AddConnStr("Default", …)</c> 并改
/// <c>Supplier.Meta.Table.ConnName</c>，动的是<b>全局</b> DAL 与实体元数据，而 xUnit 默认按类并行——
/// 与其它同时用库的用例抢同一份全局状态，出现过「SQLite 下 Supplier 可插入并经主键回查」偶发变红
/// （同一天两次全绿、一次红，报文指向 DAL 已被别的用例重置）。</para>
/// <para>现在每个用例拿到唯一连接名的独立库（<see cref="TestDb"/> 会把 24 个实体的全局 + 线程级连接名
/// 都指过去），不再碰 <c>Default</c>，也不再需要手工回收连接句柄。</para>
/// </remarks>
public class EntityCrudTests
{
    [Fact(DisplayName = "SQLite 下 Supplier 可插入并经主键回查")]
    public void Supplier_SqliteInsertAndFind()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var code = "SUP-" + Guid.NewGuid().ToString("N")[..8];
            var supplier = new Supplier
            {
                SupplierCode = code,
                Name = "测试供应商",
                Enable = true
            };
            var affected = supplier.Insert();
            Assert.Equal(1, affected);

            var loaded = Supplier.Find(Supplier.Col.SupplierCode == code);
            Assert.NotNull(loaded);
            Assert.Equal("测试供应商", loaded.Name);
            Assert.True(loaded.Enable);
        }
        finally
        {
            TestDb.Cleanup(dbPath);
        }
    }
}
