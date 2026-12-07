using System;
using System.Linq;
using NewLife.IQC.Entities;
using NewLife.IQC.Web.Database;
using XCode.DataAccessLayer;
using Xunit;

namespace NewLife.IQC.Tests;

/// <summary>
/// 建表默认值守护测试。
/// 规则：审计时间列的默认值必须是数据库当前时间，不能是 DateTime 的零值——
/// SQL Server 的 datetime 下限是 1753-01-01，省略审计列的直连 INSERT 会撞 Msg 242（见 Doc/09 §6）。
/// </summary>
public class SchemaDefaultsGuardTests
{
    /// <summary>守护范围只有两个审计时间列；改这个集合等于改规则，必须有意识。</summary>
    [Fact]
    public void GuardedColumns_AreAuditTimeOnly()
    {
        Assert.Equal(new[] { "CreateTime", "UpdateTime" }, SchemaDefaultsGuard.Columns);
    }

    /// <summary>
    /// 非 SQL Server（测试用 SQLite）必须是「跳过且不抛」：
    /// SQLite 没有就地改列默认值的语法，只能重建表；而测试库的审计列一律由审计钩子显式赋值，
    /// 跳过不影响任何断言。这条断言防止有人把 MSSQL 专用 SQL 无脑跑到其它库上。
    /// </summary>
    [Fact]
    public void Fix_OnSqlite_IsNoOp()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var dal = DAL.Create(Supplier.Meta.ConnName);
            Assert.Equal(DatabaseType.SQLite, dal.DbType);

            // 不抛异常、返回 0
            Assert.Equal(0, SchemaDefaultsGuard.Fix(dal));

            // 再跑一次仍为 0，确认幂等
            Assert.Equal(0, SchemaDefaultsGuard.Fix(dal));
        }
        finally
        {
            TestDb.Cleanup(dbPath);
        }
    }
}
