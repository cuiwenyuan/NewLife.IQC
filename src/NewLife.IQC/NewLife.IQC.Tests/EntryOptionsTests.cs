using System;
using Microsoft.AspNetCore.Mvc;
using NewLife.IQC.Entities;
using NewLife.IQC.Services;
using NewLife.IQC.Web.Controllers.Api;
using NewLife.IQC.Web.Dtos;
using Xunit;

namespace NewLife.IQC.Tests;

/// <summary>
/// 尺寸实测值「默认填标准值」开关的读法与端点契约（2026-12-11）。
/// </summary>
/// <remarks>
/// 这个开关决定「检验员要不要逐件打数」，误开的代价是把标准值当实测值大量落库，
/// 所以三态口径必须锁死：缺行=开（出厂）、停用=关、值只认 1/true/on/yes。
/// </remarks>
public class EntryOptionsTests
{
    [Fact(DisplayName = "预填开关·缺行：按出厂默认开启（换库不会静默失效）")]
    public void PrefillMeasureValue_MissingRow_DefaultsOn()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            Assert.Null(SysParam.Finder.FindByKey(IqcSysParamService.PrefillMeasureValueKey));
            Assert.True(IqcSysParamService.PrefillMeasureValue());
        }
        finally
        {
            TestDb.Cleanup(dbPath);
        }
    }

    [Fact(DisplayName = "预填开关·取值：1/true/on 为开，0/false/乱写为关，停用视为关")]
    public void PrefillMeasureValue_ParsesParamValue()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var param = new SysParam
            {
                ParamKey = IqcSysParamService.PrefillMeasureValueKey,
                ParamValue = "1",
                ParamName = "尺寸实测值默认填标准值",
                Enable = true
            };
            param.Insert();

            Assert.True(IqcSysParamService.PrefillMeasureValue());

            param.ParamValue = "0";
            param.Update();
            Assert.False(IqcSysParamService.PrefillMeasureValue());

            param.ParamValue = "True";
            param.Update();
            Assert.True(IqcSysParamService.PrefillMeasureValue());

            // 值认不出来一律按关：宁可让检验员多打几个数，也不能莫名默认放行
            param.ParamValue = "yes-please";
            param.Update();
            Assert.False(IqcSysParamService.PrefillMeasureValue());

            // 后台停用参数行 = 关闭开关（符合操作直觉，不必再改成 0）
            param.ParamValue = "1";
            param.Enable = false;
            param.Update();
            Assert.False(IqcSysParamService.PrefillMeasureValue());
        }
        finally
        {
            TestDb.Cleanup(dbPath);
        }
    }

    [Fact(DisplayName = "entry-options 端点：把开关原样带给前端")]
    public void GetEntryOptions_ReturnsSwitch()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            new SysParam
            {
                ParamKey = IqcSysParamService.PrefillMeasureValueKey,
                ParamValue = "1",
                ParamName = "尺寸实测值默认填标准值",
                Enable = true
            }.Insert();

            var ctrl = new InspectionOrderController();
            var ok = Assert.IsType<OkObjectResult>(ctrl.GetEntryOptions().Result);
            var dto = Assert.IsType<EntryOptionsDto>(ok.Value);
            Assert.True(dto.PrefillMeasureValue);
        }
        finally
        {
            TestDb.Cleanup(dbPath);
        }
    }
}
