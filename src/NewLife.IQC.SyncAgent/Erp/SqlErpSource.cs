using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;
using NewLife.IQC.SyncAgent.Config;
using NewLife.IQC.SyncAgent.Contracts;
using NewLife.Log;

namespace NewLife.IQC.SyncAgent.Erp;

/// <summary>SQL Server 取数源：按配置里的 SQL 语句取数，列名反射映射到契约。</summary>
/// <remarks>
/// 设计取舍：<b>字段映射写在 SQL 里，不写在 C# 里</b>。
/// ERP 的表名/字段名各家不同（LN 是 <c>tdpur401</c>、SAP 是 <c>EKPO</c>、自研系统又是另一套），
/// 与其在代码里维护一堆 if/switch，不如让运维在配置里写：
/// <code>SELECT t_orno AS PONumber, t_item AS ItemCode FROM tdpur401 WHERE ...</code>
/// 这样换一家 ERP 只改配置、不动代码，也不会把业务知识散落到 C# 里。
/// <para>反射映射只做「列名 = 属性名」的宽松匹配（大小写不敏感），列的先后顺序无关。</para>
/// </remarks>
public class SqlErpSource : IErpSource
{
    private readonly SyncAgentSetting _set;

    /// <summary>实例化。</summary>
    /// <param name="set">同步代理配置。</param>
    public SqlErpSource(SyncAgentSetting set) => _set = set ?? throw new ArgumentNullException(nameof(set));

    /// <inheritdoc />
    public async Task<IList<SupplierSyncItem>> ReadSuppliersAsync(DateTime since, CancellationToken cancellationToken = default)
    {
        var rows = await QueryAsync(Required(_set.SupplierSql, nameof(SyncAgentSetting.SupplierSql)), since, cancellationToken).ConfigureAwait(false);

        return rows.Select(r => Map<SupplierSyncItem>(r)).ToList();
    }

    /// <inheritdoc />
    public async Task<IList<ItemMasterSyncItem>> ReadItemMastersAsync(DateTime since, CancellationToken cancellationToken = default)
    {
        var rows = await QueryAsync(Required(_set.ItemMasterSql, nameof(SyncAgentSetting.ItemMasterSql)), since, cancellationToken).ConfigureAwait(false);

        return rows.Select(r => Map<ItemMasterSyncItem>(r)).ToList();
    }

    /// <inheritdoc />
    public async Task<IList<ReceiptSyncItem>> ReadReceiptsAsync(DateTime since, CancellationToken cancellationToken = default)
    {
        var rows = await QueryAsync(Required(_set.ReceiptSql, nameof(SyncAgentSetting.ReceiptSql)), since, cancellationToken).ConfigureAwait(false);

        var list = new List<ReceiptSyncItem>();
        // 收货单是扁平结果集：抬头字段在每行重复，按 RCNumber 聚合成 抬头 + 行
        foreach (var group in rows.GroupBy(r => GetString(r, "RCNumber"), StringComparer.OrdinalIgnoreCase))
        {
            if (String.IsNullOrWhiteSpace(group.Key))
            {
                // 没有单号的行无法建单，直接丢弃；宁可少建也不要在 IQC 侧留脏数据
                XTrace.WriteLine("[取数] 跳过 {0} 行缺少 RCNumber 的收货单数据", group.Count());
                continue;
            }

            var head = group.First();
            var item = Map<ReceiptSyncItem>(head, nameof(ReceiptSyncItem.Lines), nameof(ReceiptSyncItem.ReceivedQty));
            item.RCNumber = group.Key;

            foreach (var row in group)
            {
                var line = Map<ReceiptSyncLine>(row);
                if (line.SequenceNo <= 0) line.SequenceNo = 1;
                item.Lines.Add(line);
            }

            // 抬头实收总数量由行汇总，避免 SQL 漏算或与行不一致
            item.ReceivedQty = item.Lines.Sum(l => l.ReceivedQty);
            if (String.IsNullOrWhiteSpace(item.ExternalReceiptId)) item.ExternalReceiptId = item.RCNumber;

            // 显式标记来源为拉取链路；IQC 侧对空值默认置 Api（外部推送），这里不能留空
            item.Source = "Sync";

            list.Add(item);
        }

        return list;
    }

    private static String Required(String sql, String name)
        => String.IsNullOrWhiteSpace(sql)
            ? throw new InvalidOperationException($"配置项 {name} 为空，无法取数。请在 Config/SyncAgent.config 中填写对应 SQL。")
            : sql;

    private async Task<IList<Dictionary<String, Object>>> QueryAsync(String sql, DateTime since, CancellationToken cancellationToken)
    {
        if (String.IsNullOrWhiteSpace(_set.ErpConnection))
            throw new InvalidOperationException("配置项 ErpConnection 为空，无法连接 ERP 数据库。");

        var list = new List<Dictionary<String, Object>>();

        await using var conn = new SqlConnection(_set.ErpConnection);
        await conn.OpenAsync(cancellationToken).ConfigureAwait(false);

        await using var cmd = new SqlCommand(sql, conn)
        {
            CommandTimeout = _set.SqlTimeout > 0 ? _set.SqlTimeout : 60,
        };
        // 只用参数化传 since，SQL 文本本身来自配置文件（受信运维输入），不做拼接
        cmd.Parameters.Add(new SqlParameter("@since", System.Data.SqlDbType.DateTime2) { Value = since });

        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            var row = new Dictionary<String, Object>(StringComparer.OrdinalIgnoreCase);
            for (var i = 0; i < reader.FieldCount; i++)
            {
                var value = reader.GetValue(i);
                row[reader.GetName(i)] = value == DBNull.Value ? null : value;
            }
            list.Add(row);
        }

        return list;
    }

    private static T Map<T>(Dictionary<String, Object> row, params String[] skip) where T : new()
    {
        var obj = new T();
        foreach (var pi in typeof(T).GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if (!pi.CanWrite) continue;
            if (skip != null && skip.Any(e => String.Equals(e, pi.Name, StringComparison.OrdinalIgnoreCase))) continue;
            if (!row.TryGetValue(pi.Name, out var value) || value == null) continue;

            pi.SetValue(obj, ConvertTo(value, pi.PropertyType));
        }

        return obj;
    }

    private static String GetString(Dictionary<String, Object> row, String name)
        => row.TryGetValue(name, out var v) && v != null ? Convert.ToString(v, CultureInfo.InvariantCulture)?.Trim() : null;

    private static Object ConvertTo(Object value, Type targetType)
    {
        var type = Nullable.GetUnderlyingType(targetType) ?? targetType;

        if (type == typeof(String)) return Convert.ToString(value, CultureInfo.InvariantCulture);
        if (type == typeof(Boolean)) return ToBoolean(value);
        if (type == typeof(DateTime)) return Convert.ToDateTime(value, CultureInfo.InvariantCulture);
        if (type == typeof(Int32)) return Convert.ToInt32(value, CultureInfo.InvariantCulture);
        if (type == typeof(Int64)) return Convert.ToInt64(value, CultureInfo.InvariantCulture);
        if (type == typeof(Decimal)) return Convert.ToDecimal(value, CultureInfo.InvariantCulture);
        if (type == typeof(Double)) return Convert.ToDouble(value, CultureInfo.InvariantCulture);
        if (type.IsEnum) return Enum.Parse(type, Convert.ToString(value, CultureInfo.InvariantCulture), true);

        return Convert.ChangeType(value, type, CultureInfo.InvariantCulture);
    }

    /// <summary>容忍 ERP 常见的布尔表达：bit/0-1、"Y"/"N"、"true"/"false"、1/0。</summary>
    private static Boolean ToBoolean(Object value)
    {
        if (value is Boolean b) return b;
        if (value is Byte or SByte or Int16 or Int32 or Int64)
            return Convert.ToInt64(value, CultureInfo.InvariantCulture) != 0;

        var text = Convert.ToString(value, CultureInfo.InvariantCulture)?.Trim();
        if (String.IsNullOrEmpty(text)) return false;

        return text.Equals("1", StringComparison.OrdinalIgnoreCase)
            || text.Equals("Y", StringComparison.OrdinalIgnoreCase)
            || text.Equals("YES", StringComparison.OrdinalIgnoreCase)
            || text.Equals("TRUE", StringComparison.OrdinalIgnoreCase)
            || text.Equals("T", StringComparison.OrdinalIgnoreCase);
    }
}
