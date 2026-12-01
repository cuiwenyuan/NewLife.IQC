using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NewLife.IQC.Contracts;
using Xunit;

namespace NewLife.IQC.Tests;

/// <summary>
/// 接口契约唯一性守卫（对应 newlife-global-standards #7「单一事实源」）。
/// </summary>
/// <remarks>
/// <para>
/// 背景：改造前同一份报文契约在服务端（<c>NewLife.IQC.Entities.Contracts</c>）与取数代理
/// （<c>NewLife.IQC.SyncAgent.Contracts</c>）各写一遍，靠 <c>SyncAgentContractTests</c> 的报文快照兜底。
/// 快照只能发现「已有人改完并跑了测试」，发现不了「两边都改了但改得不一样」。
/// </para>
/// <para>
/// 现在统一收敛到零依赖的 <c>NewLife.IQC.Contracts</c>，两侧引用同一份类型，字段漂移从运行期隐患
/// 变成编译错误。本测试钉住「不许再长出第二份定义」：一旦有人图省事在某个工程里重新声明同名契约，
/// 这里立刻红。
/// </para>
/// </remarks>
public class ContractSingleSourceTests
{
    /// <summary>参与扫描的程序集：契约本体 + 全部会消费契约的业务工程。</summary>
    private static readonly Assembly[] _scanAssemblies =
    [
        typeof(ApiError).Assembly,
        typeof(Entities.Supplier).Assembly,
        typeof(Services.ReceiptService).Assembly,
        typeof(Web.Filters.ApiExceptionFilter).Assembly,
        typeof(SyncAgent.Iqc.IqcClient).Assembly,
    ];

    /// <summary>对外报文契约的全部类型名（新增契约时同步补到这里）。</summary>
    private static readonly String[] _contractNames =
    [
        // 收货链路（API-00 推送 / API-05 取消 / API-07 拉取）
        "ReceiptSyncItem",
        "ReceiptSyncLine",
        "ReceiptSyncPage",
        "ReceiptCancelRequest",
        "SyncFailure",
        // 主数据链路（API-02 / 03 推送，API-08 / 09 拉取）
        "SupplierSyncItem",
        "ItemMasterSyncItem",
        "SupplierSyncPage",
        "ItemMasterSyncPage",
        // 响应体
        "ReceiptGenResult",
        "MasterDataSyncResult",
        "SyncItemResult",
        "ApiError",
    ];

    [Fact(DisplayName = "接口契约_全部只在 Contracts 工程定义一份，不得在业务工程重复声明")]
    public void ContractTypes_DefinedOnceInContractsAssembly()
    {
        var contractsAssembly = typeof(ApiError).Assembly;
        Assert.Equal("NewLife.IQC.Contracts", contractsAssembly.GetName().Name);

        var duplicates = new List<String>();
        foreach (var name in _contractNames)
        {
            var found = _scanAssemblies
                .SelectMany(a => a.GetTypes())
                .Where(t => t.Name == name && t.IsPublic)
                .ToArray();

            if (found.Length == 0)
            {
                duplicates.Add($"{name}：契约工程里找不到该类型");
                continue;
            }
            if (found.Length > 1)
            {
                var where = String.Join(" / ", found.Select(t => t.Assembly.GetName().Name));
                duplicates.Add($"{name}：在 {found.Length} 个程序集里重复定义（{where}）");
                continue;
            }
            if (found[0].Assembly != contractsAssembly)
                duplicates.Add($"{name}：定义在 {found[0].Assembly.GetName().Name}，应在 NewLife.IQC.Contracts");
        }

        Assert.Empty(duplicates);
    }

    [Fact(DisplayName = "接口契约_工程零依赖：不得引用 XCode 或 ASP.NET Core")]
    public void ContractsAssembly_HasNoHeavyDependency()
    {
        // 取数代理部署在 ERP 服务器上，契约工程一旦拖入 XCode / ASP.NET Core，
        // Agent 安装体积与 NewLife.Core 版本约束都会被动绑定到服务端。
        var referenced = typeof(ApiError).Assembly
            .GetReferencedAssemblies()
            .Select(a => a.Name)
            .ToArray();

        Assert.DoesNotContain("NewLife.XCode", referenced);
        Assert.DoesNotContain("NewLife.Cube", referenced);
        Assert.DoesNotContain("Microsoft.AspNetCore.Mvc.Core", referenced);
        Assert.DoesNotContain("Microsoft.AspNetCore.Http.Abstractions", referenced);
    }
}
