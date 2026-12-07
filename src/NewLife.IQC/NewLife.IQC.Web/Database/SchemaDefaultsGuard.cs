using System;
using System.Data;
using NewLife.Log;
using XCode.DataAccessLayer;

namespace NewLife.IQC.Web.Database;

/// <summary>表结构守护：审计时间列的默认值必须是「数据库当前时间」。</summary>
/// <remarks>
/// <para>背景（2026-12-07 全新库实测）：XCode 建表时把非空 <c>DateTime</c> 列写成
/// <c>DEFAULT ('0001-01-01')</c>。SQL Server 的 <c>datetime</c> 下限是 <b>1753-01-01</b>，
/// 于是任何**省略审计列**的 INSERT（直连修数据、ETL、第三方工具）都会撞
/// <c>Msg 242 The conversion of a datetime2 data type to a datetime data type resulted in an out-of-range value</c>；
/// 只有走应用层（审计钩子显式赋值）才不会发作——这种「安静的错误默认值」不能留。</para>
/// <para>为什么不在 <c>Model.xml</c> 里写 <c>DefaultValue="getdate()"</c>：实测生成器会产出
/// <c>DefaultValue = "getdate()"</c>，而 SQL Server 元数据把它当**字面量加引号**下发，得到
/// <c>DEFAULT ('getdate()')</c>——字符串转 datetime 同样报错，比原问题更糟。所以只能在建表之后改写约束。</para>
/// <para>执行时机：<c>UseCube()</c> 完成实体/建表之后调用一次；幂等，只重写 definition 里不含
/// <c>getdate</c> 的约束，第二次启动零改动。</para>
/// <para>覆盖范围：整库（含魔方自己的 <c>User</c>/<c>Menu</c>/<c>Department</c> 等表，同库同规则）。
/// 只处理 SQL Server；其它数据库在 <see cref="Fix"/> 里显式跳过并给出现由，原因见方法内注释。</para>
/// </remarks>
public static class SchemaDefaultsGuard
{
    /// <summary>连接名。与 Model.xml 的 <c>&lt;ConnName&gt;</c>、appsettings 的 ConnectionStrings:Default 对齐。</summary>
    public const String ConnName = "Default";

    /// <summary>需要守护的列名。审计四要素里只有时间列会被写成无效默认值。</summary>
    private static readonly String[] _columns = ["CreateTime", "UpdateTime"];

    /// <summary>统计待修正的约束数量。</summary>
    private const String CountSql = @"
select count(*)
  from sys.default_constraints dc
 inner join sys.columns c on c.object_id = dc.parent_object_id and c.column_id = dc.parent_column_id
 where c.name in ('CreateTime','UpdateTime')
   and dc.definition not like '%getdate%'";

    /// <summary>一次性生成并执行全部 ALTER（服务端拼串，避免逐表往返）。</summary>
    private const String FixSql = @"
declare @sql nvarchar(max) = N'';
select @sql = @sql
    + N'alter table [' + t.name + N'] drop constraint [' + dc.name + N'];'
    + N'alter table [' + t.name + N'] add constraint [DF_' + t.name + N'_' + c.name
    + N'] default getdate() for [' + c.name + N'];' + char(13)
  from sys.default_constraints dc
 inner join sys.columns c on c.object_id = dc.parent_object_id and c.column_id = dc.parent_column_id
 inner join sys.tables t on t.object_id = dc.parent_object_id
 where c.name in ('CreateTime','UpdateTime')
   and dc.definition not like '%getdate%';
if @sql <> N'' exec sp_executesql @sql;";

    /// <summary>把整库的审计时间列默认约束改成数据库当前时间。</summary>
    /// <param name="dal">数据访问层。为空时取连接名 <see cref="ConnName"/> 的默认 DAL。</param>
    /// <returns>被改写的约束数量；非 SQL Server 或无需改动时返回 0。</returns>
    public static Int32 Fix(DAL dal = null)
    {
        dal ??= DAL.Create(ConnName);
        if (dal == null) return 0;

        // 只做 SQL Server：
        //   · SQLite 没有“改列默认值”的语法，只能重建表（有数据丢失风险，收益不成比例）；
        //     而单元测试库的审计列一律由审计钩子显式赋值，不依赖默认值，跳过不影响任何断言。
        //   · 若将来真的支持 MySQL/PostgreSQL，在这里补分支：
        //       alter table `t` alter column `CreateTime` set default current_timestamp
        //     两家都不支持“就地改默认值”之外的写法，语句比 SQL Server 简单得多。
        if (dal.DbType != DatabaseType.SqlServer)
        {
            XTrace.WriteLine("[SchemaDefaults] {0} 不改写审计列默认值（原因见 SchemaDefaultsGuard 注释）", dal.DbType);
            return 0;
        }

        var count = dal.ExecuteScalar<Int32>(CountSql, CommandType.Text, null);
        if (count <= 0) return 0;

        dal.Execute(FixSql);
        XTrace.WriteLine("[SchemaDefaults] {0} 个审计时间列默认约束已改为 getdate()（原为 0001-01-01，超出 datetime 下限）", count);

        return count;
    }

    /// <summary>需要守护的列名集合（只读）。</summary>
    public static String[] Columns => _columns;
}
