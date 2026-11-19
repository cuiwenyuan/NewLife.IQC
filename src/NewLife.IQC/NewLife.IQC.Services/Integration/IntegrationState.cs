using System;
using NewLife.IQC.Entities;

namespace NewLife.IQC.Services.Integration;

/// <summary>
/// 集成水位存取（借 <see cref="SysParam"/> 落库，不新增表）。
/// </summary>
/// <remarks>
/// 水位是「上次成功同步的开始时刻」，写成 <c>yyyy-MM-dd HH:mm:ss.fff</c>。
/// 不新增表的原因：水位只有两三个键值，加一张同步状态表会让 19 表审计规范多一个维护面，
/// 而 Cube 后台本就有系统参数维护页，运维可人工改写（排障时想把水位往前拨就用它）。
/// </remarks>
public static class IntegrationState
{
    /// <summary>收货单拉取水位键。</summary>
    public const String ReceiptLastSyncKey = "ReceiptSync.LastSyncTime";

    /// <summary>收货单拉取最近一次摘要键。</summary>
    public const String ReceiptLastSummaryKey = "ReceiptSync.LastSummary";

    /// <summary>检验结果回推水位键。</summary>
    public const String ResultLastPushKey = "ResultPush.LastTime";

    /// <summary>检验结果回推最近一次摘要键。</summary>
    public const String ResultLastSummaryKey = "ResultPush.LastSummary";

    /// <summary>读取参数值；不存在返回 <c>null</c>。</summary>
    /// <param name="key">参数键。</param>
    /// <returns>参数值。</returns>
    public static String Get(String key)
    {
        if (String.IsNullOrWhiteSpace(key)) return null;

        return SysParam.Find(SysParam._.ParamKey == key)?.ParamValue;
    }

    /// <summary>写入参数值；不存在则新建。</summary>
    /// <param name="key">参数键。</param>
    /// <param name="value">参数值。</param>
    /// <param name="name">参数名（新建时写入，便于后台辨认）。</param>
    public static void Set(String key, String value, String name = null)
    {
        if (String.IsNullOrWhiteSpace(key)) return;

        var entity = SysParam.Find(SysParam._.ParamKey == key);
        if (entity == null)
        {
            entity = new SysParam
            {
                ParamKey = key,
                ParamName = String.IsNullOrEmpty(name) ? key : name,
                Enable = true
            };
        }

        entity.ParamValue = value ?? String.Empty;
        entity.Save();

        // Find/FindAll 可能命中实体缓存，写完立即清掉，避免同一进程内读到旧水位。
        SysParam.Meta.Cache.Clear(null, true);
    }

    /// <summary>读取时间水位；无记录或格式不符返回 <c>null</c>。</summary>
    /// <param name="key">参数键。</param>
    /// <returns>水位时刻。</returns>
    public static DateTime? GetTime(String key)
    {
        var text = Get(key);
        if (String.IsNullOrWhiteSpace(text)) return null;

        return DateTime.TryParse(text, out var time) ? time : (DateTime?)null;
    }

    /// <summary>按 <c>yyyy-MM-dd HH:mm:ss.fff</c> 写入时间水位。</summary>
    /// <param name="key">参数键。</param>
    /// <param name="time">水位时刻。</param>
    /// <remarks>
    /// 带毫秒：水位是「上次同步开始时刻」，若只存到秒，同一秒内已经处理过的单据
    /// 会在下次用 <c>&gt;</c> 比较时被整批重新捞出来（回推链路表现为重复推送）。
    /// </remarks>
    public static void SetTime(String key, DateTime time) => Set(key, time.ToString("yyyy-MM-dd HH:mm:ss.fff"));
}
