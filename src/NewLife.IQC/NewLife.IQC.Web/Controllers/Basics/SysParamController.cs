using System.ComponentModel;
using Microsoft.AspNetCore.Mvc;
using NewLife.Cube;
using NewLife.IQC.Entities;

namespace NewLife.IQC.Web.Controllers.Basics;

/// <summary>
/// 系统参数（未录默认判定、抽样上限等）Cube 后台维护（Doc/08 下一步 §2，ConfigController 思路）。
/// 以 key/value 行存储，按 ParamKey 检索；新增参数行即可被应用服务层读取，无需改代码。
/// </summary>
[Area("Basics")]
[Menu(61, true, Icon = "fa-cog")]
[DisplayName("系统参数")]
public class SysParamController : EntityController<SysParam>
{
    static SysParamController()
    {
        // 列表页只保留业务字段，隐藏创建/更新/备注等扩展列（Cube 约定优于配置）。
        ListFields.RemoveCreateField().RemoveUpdateField().RemoveRemarkField();
    }
}
