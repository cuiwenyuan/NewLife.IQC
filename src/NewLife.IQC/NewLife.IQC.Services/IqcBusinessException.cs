using System;

namespace NewLife.IQC.Services;

/// <summary>
/// IQC 业务异常。用于表示可预期的业务阻断（如物料缺少检验方案），
/// 与系统级异常区分，便于上层（API/界面）给出明确提示而非 500。
/// </summary>
public class IqcBusinessException : Exception
{
    #region 构造
    /// <summary>
    /// 使用指定错误消息初始化业务异常。
    /// </summary>
    /// <param name="message">错误描述。</param>
    public IqcBusinessException(String message) : base(message) { }

    /// <summary>
    /// 使用指定错误消息与内部异常初始化业务异常。
    /// </summary>
    /// <param name="message">错误描述。</param>
    /// <param name="innerException">导致当前异常的底层异常。</param>
    public IqcBusinessException(String message, Exception innerException) : base(message, innerException) { }
    #endregion
}
