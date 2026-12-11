using System;
using NewLife;
using NewLife.IQC.Entities;

namespace NewLife.IQC.Services;

/// <summary>
/// 系统参数读取：把后台「系统参数」页（<see cref="SysParam"/>，菜单 61）维护的键值接线到业务逻辑。
/// </summary>
/// <remarks>
/// <para>
/// 只做「读 + 解析 + 兜底」，不做本地缓存：参数一律走 <see cref="SysParam.Finder.FindByKey"/> 直查库
/// （与同步水位同一口径，见 Doc/17），管理员改完刷新页面即生效，不需要重启宿主，也不会读到旧缓存。
/// </para>
/// <para>
/// 开关类参数一律「宁关勿开」：类型不对、值认不出来都按关闭处理，
/// 只有缺行（未部署参数）时才按出厂默认值走——见 <see cref="PrefillMeasureValue"/>。
/// </para>
/// </remarks>
public static class IqcSysParamService
{
    /// <summary>参数键：尺寸实测值是否默认填标准值。</summary>
    public const String PrefillMeasureValueKey = "PrefillMeasureValue";

    /// <summary>
    /// 尺寸实测值是否默认填标准值（2026-12-11 决议：出厂默认开启，仅作用于尺寸/测量类）。
    /// </summary>
    /// <remarks>
    /// 三态口径：
    /// <list type="bullet">
    ///   <item><description>参数行不存在 → <c>true</c>（出厂默认开启，避免换库后开关"静默失效"）；</description></item>
    ///   <item><description>参数行被停用（<c>Enable=false</c>）→ <c>false</c>（停用即关闭，符合后台操作直觉）；</description></item>
    ///   <item><description>参数值为 1/true/on/yes → <c>true</c>，其余一律 <c>false</c>。</description></item>
    /// </list>
    /// </remarks>
    /// <returns>是否预填。</returns>
    public static Boolean PrefillMeasureValue()
    {
        var param = SysParam.Finder.FindByKey(PrefillMeasureValueKey);
        if (param == null) return true;
        if (!param.Enable) return false;

        return IsOn(param.ParamValue);
    }

    /// <summary>取参数的原始值；不存在返回 <c>null</c>。</summary>
    /// <param name="key">参数键。</param>
    /// <returns>参数值。</returns>
    public static String GetValue(String key) => key.IsNullOrEmpty() ? null : SysParam.Finder.FindByKey(key)?.ParamValue;

    /// <summary>开关值解析：只认 1 / true / on / yes（大小写不敏感）为开。</summary>
    /// <param name="value">参数值原文。</param>
    /// <returns>是否开启。</returns>
    private static Boolean IsOn(String value)
    {
        if (value.IsNullOrEmpty()) return false;

        var v = value.Trim();
        return v.EqualIgnoreCase("1")
            || v.EqualIgnoreCase("true")
            || v.EqualIgnoreCase("on")
            || v.EqualIgnoreCase("yes");
    }
}
