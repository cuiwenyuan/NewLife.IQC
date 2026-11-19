using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using NewLife.IQC.Entities;
using NewLife.IQC.Entities.Contracts;
using NewLife.IQC.Services.Integration;
using Xunit;

namespace NewLife.IQC.Tests;

/// <summary>
/// 主数据拉取测试（API-07 供应商 / API-08 物料，拉取模式）：自然键 Upsert、无效行跳过、水位与未配置提示。
/// </summary>
/// <remarks>
/// 落库复用 <see cref="MasterDataSyncService"/>，因此这里只需验证「拉取 → Upsert → 水位」的编排，
/// 推送模式（API-02/03）的字段保护边界另由 <c>MasterDataSyncTests</c> 覆盖。
/// </remarks>
public class MasterDataPullTests
{
    #region 测试夹具
    /// <summary>假供应商数据源：按页返回预置数据，忽略水位。</summary>
    private class FakeSupplierSource : ISupplierPullSource
    {
        public String Name => "Fake";

        public IList<SupplierSyncPage> Pages { get; } = new List<SupplierSyncPage>();

        public DateTime? LastSince { get; private set; }

        public Task<SupplierSyncPage> PullAsync(DateTime since, Int32 pageIndex, Int32 pageSize, CancellationToken cancellationToken = default)
        {
            LastSince = since;
            var page = pageIndex <= Pages.Count ? Pages[pageIndex - 1] : new SupplierSyncPage();
            return Task.FromResult(page);
        }
    }

    /// <summary>假物料数据源：按页返回预置数据，忽略水位。</summary>
    private class FakeMaterialSource : IMaterialPullSource
    {
        public String Name => "Fake";

        public IList<MaterialSyncPage> Pages { get; } = new List<MaterialSyncPage>();

        public Task<MaterialSyncPage> PullAsync(DateTime since, Int32 pageIndex, Int32 pageSize, CancellationToken cancellationToken = default)
        {
            var page = pageIndex <= Pages.Count ? Pages[pageIndex - 1] : new MaterialSyncPage();
            return Task.FromResult(page);
        }
    }

    private static MasterDataPullOptions PullOptions() => new() { BaseUrl = "http://erp.local", PageSize = 100 };
    #endregion

    #region 供应商
    [Fact(DisplayName = "供应商拉取：新增后再次拉取走更新，水位推进")]
    public async Task PullSuppliers_InsertsThenUpdates()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var source = new FakeSupplierSource();
            source.Pages.Add(new SupplierSyncPage
            {
                Total = 2,
                Items =
                {
                    new SupplierSyncItem { SupplierCode = "S001", Name = "测试供应商A" },
                    new SupplierSyncItem { SupplierCode = "S002", Name = "测试供应商B", IsActive = false }
                }
            });

            var service = new MasterDataPullService(source, new FakeMaterialSource(), PullOptions());

            var first = await service.PullSuppliersAsync();
            Assert.True(first.Success);
            Assert.Equal(2, first.Fetched);
            Assert.Equal(2, first.Inserted);
            Assert.Equal(0, first.Updated);
            Assert.Equal("Supplier", first.Target);
            Assert.NotNull(IntegrationState.GetTime(IntegrationState.SupplierLastSyncKey));

            var saved = Supplier.FindBySupplierCode("S001");
            Assert.NotNull(saved);
            Assert.Equal("测试供应商A", saved.Name);
            Assert.False(Supplier.FindBySupplierCode("S002").Enable);

            // 第二次：同编码改名字，走更新而不是重复插入
            source.Pages.Clear();
            source.Pages.Add(new SupplierSyncPage
            {
                Total = 1,
                Items = { new SupplierSyncItem { SupplierCode = "S001", Name = "改名后的供应商A" } }
            });

            var second = await service.PullSuppliersAsync();
            Assert.True(second.Success);
            Assert.Equal(0, second.Inserted);
            Assert.Equal(1, second.Updated);
            Assert.Equal("改名后的供应商A", Supplier.FindBySupplierCode("S001").Name);
        }
        finally
        {
            if (File.Exists(dbPath)) File.Delete(dbPath);
        }
    }
    #endregion

    #region 物料
    [Fact(DisplayName = "物料拉取：新增有效行，编码为空计入跳过")]
    public async Task PullMaterials_SkipsInvalidRow()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var source = new FakeMaterialSource();
            source.Pages.Add(new MaterialSyncPage
            {
                Total = 2,
                Items =
                {
                    new MaterialSyncItem { ItemCode = "M100", MaterialName = "拉取物料", Unit = "PCS" },
                    new MaterialSyncItem { ItemCode = " ", MaterialName = "缺编码" }
                }
            });

            var result = await new MasterDataPullService(new FakeSupplierSource(), source, PullOptions()).PullMaterialsAsync();

            Assert.True(result.Success);
            Assert.Equal(2, result.Fetched);
            Assert.Equal(1, result.Inserted);
            Assert.Equal(1, result.Skipped);
            Assert.Equal("Material", result.Target);
            Assert.NotNull(ItemMaster.FindByItemCode("M100"));
            Assert.NotNull(IntegrationState.GetTime(IntegrationState.MaterialLastSyncKey));
        }
        finally
        {
            if (File.Exists(dbPath)) File.Delete(dbPath);
        }
    }
    #endregion

    #region 配置缺失
    [Fact(DisplayName = "主数据拉取：未配置上游地址时给出明确提示，不写水位")]
    public async Task Pull_NotConfigured_ReturnsHint()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var supplier = new FakeSupplierSource();
            var service = new MasterDataPullService(supplier, new FakeMaterialSource(), new MasterDataPullOptions());

            var result = await service.PullSuppliersAsync();

            Assert.False(result.Success);
            Assert.Contains("BaseUrl", result.Message);
            Assert.Null(supplier.LastSince);
            Assert.Null(IntegrationState.GetTime(IntegrationState.SupplierLastSyncKey));
        }
        finally
        {
            if (File.Exists(dbPath)) File.Delete(dbPath);
        }
    }
    #endregion
}
