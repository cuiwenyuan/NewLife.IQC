using System;
using System.IO;
using System.Linq;
using Microsoft.AspNetCore.Mvc;
using NewLife.IQC.Entities;
using NewLife.IQC.Services;
using NewLife.IQC.Web.Controllers.Api;
using NewLife.IQC.Web.Dtos;
using NewLife.IQC.Contracts;
using NewLife.IQC.Web.Filters;
using Xunit;

namespace NewLife.IQC.Tests;

/// <summary>
/// 供应商联系人维护服务测试（SQLite）：主联系人唯一、首个自动设主、失效自动移交、编码校验。
/// </summary>
/// <remarks>规则见 <see cref="SupplierContactService"/>：联系人属本地质量数据，报告发送依赖「启用的主联系人 + 有效邮箱」。</remarks>
public class SupplierContactServiceTests
{
    #region 夹具
    /// <summary>造一个供应商主数据行（联系人校验要求供应商存在）。</summary>
    private static void SeedSupplier(String code, String name = null)
        => new Supplier { SupplierCode = code, Name = name ?? $"供应商{code}", Enable = true }.Insert();

    /// <summary>直接落一条联系人（绕过服务，用于构造初始状态）。</summary>
    private static SupplierContact SeedContact(String supplierCode, String name, String email,
        Boolean isPrimary = false, Boolean enable = true, Int32 sortCode = 0)
    {
        var contact = new SupplierContact
        {
            SupplierCode = supplierCode,
            ContactName = name,
            Email = email,
            IsPrimary = isPrimary,
            Enable = enable,
            SortCode = sortCode
        };
        contact.Insert();
        return contact;
    }

    /// <summary>取某供应商的主联系人（应最多一个）。</summary>
    private static SupplierContact PrimaryOf(String supplierCode)
        => SupplierContact.FindAllBySupplierCode(supplierCode).FirstOrDefault(e => e.IsPrimary);
    #endregion

    [Fact(DisplayName = "联系人：该供应商第一个联系人自动成为主联系人")]
    public void Save_FirstContact_BecomesPrimary()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            SeedSupplier("S001");

            var result = new SupplierContactService().Save(new SupplierContactInput
            {
                SupplierCode = "S001",
                ContactName = "张工",
                Email = "zhang@supplier.cn"
            });

            Assert.True(result.Contact.IsPrimary);
            Assert.Contains("自动设为主联系人", result.Message);
            Assert.True(PrimaryOf("S001").Id == result.Contact.Id);
        }
        finally
        {
            if (File.Exists(dbPath)) File.Delete(dbPath);
        }
    }

    [Fact(DisplayName = "联系人：设新主联系人自动取消旧主，且不影响其它供应商")]
    public void Save_NewPrimary_DowngradesOld()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            SeedSupplier("S001");
            SeedSupplier("S002");
            var old = SeedContact("S001", "旧主", "old@supplier.cn", isPrimary: true);
            var other = SeedContact("S002", "别家", "other@supplier.cn", isPrimary: true);

            var result = new SupplierContactService().Save(new SupplierContactInput
            {
                SupplierCode = "S001",
                ContactName = "新主",
                Email = "new@supplier.cn",
                IsPrimary = true
            });

            Assert.True(result.Contact.IsPrimary);
            Assert.Contains("原主联系人已自动取消", result.Message);
            Assert.False(SupplierContact.FindById(old.Id).IsPrimary);
            // 别的供应商的主联系人不受牵连
            Assert.True(SupplierContact.FindById(other.Id).IsPrimary);
            Assert.Single(SupplierContact.FindAllBySupplierCode("S001"), e => e.IsPrimary);
        }
        finally
        {
            if (File.Exists(dbPath)) File.Delete(dbPath);
        }
    }

    [Fact(DisplayName = "联系人：供应商编码不在主数据中直接拒绝（不做孤儿数据）")]
    public void Save_UnknownSupplier_Rejected()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var ex = Assert.Throws<IqcBusinessException>(() => new SupplierContactService().Save(new SupplierContactInput
            {
                SupplierCode = "NOT-EXIST",
                ContactName = "张工",
                Email = "zhang@supplier.cn"
            }));

            Assert.Contains("不在供应商主数据", ex.Message);
            Assert.Empty(SupplierContact.FindAllBySupplierCode("NOT-EXIST"));
        }
        finally
        {
            if (File.Exists(dbPath)) File.Delete(dbPath);
        }
    }

    [Fact(DisplayName = "联系人：主联系人必须有合法邮箱，停用的不能当主")]
    public void Save_PrimaryRequiresEmailAndEnabled()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            SeedSupplier("S001");
            SeedContact("S001", "已有", "a@supplier.cn", isPrimary: true);

            var noEmail = Assert.Throws<IqcBusinessException>(() => new SupplierContactService().Save(new SupplierContactInput
            {
                SupplierCode = "S001",
                ContactName = "无邮箱",
                IsPrimary = true
            }));
            Assert.Contains("主联系人必须填邮箱", noEmail.Message);

            var badEmail = Assert.Throws<IqcBusinessException>(() => new SupplierContactService().Save(new SupplierContactInput
            {
                SupplierCode = "S001",
                ContactName = "错邮箱",
                Email = "not-an-email",
                IsPrimary = true
            }));
            Assert.Contains("邮箱格式不正确", badEmail.Message);

            var disabled = Assert.Throws<IqcBusinessException>(() => new SupplierContactService().Save(new SupplierContactInput
            {
                SupplierCode = "S001",
                ContactName = "停用还想当主",
                Email = "x@supplier.cn",
                IsPrimary = true,
                Enable = false
            }));
            Assert.Contains("停用", disabled.Message);
        }
        finally
        {
            if (File.Exists(dbPath)) File.Delete(dbPath);
        }
    }

    [Fact(DisplayName = "联系人：停用主联系人后自动移交给其它可用联系人")]
    public void Save_DisablePrimary_HandsOver()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            SeedSupplier("S001");
            var primary = SeedContact("S001", "主", "primary@supplier.cn", isPrimary: true, sortCode: 1);
            SeedContact("S001", "备选", "backup@supplier.cn", sortCode: 2);
            // 没邮箱的不能被选为候选
            SeedContact("S001", "无邮箱", null, sortCode: 0);

            new SupplierContactService().Save(new SupplierContactInput
            {
                Id = primary.Id,
                SupplierCode = "S001",
                ContactName = "主",
                Email = "primary@supplier.cn",
                Enable = false,
                IsPrimary = false
            });

            var now = PrimaryOf("S001");
            Assert.NotNull(now);
            Assert.Equal("备选", now.ContactName);
            Assert.False(SupplierContact.FindById(primary.Id).IsPrimary);
        }
        finally
        {
            if (File.Exists(dbPath)) File.Delete(dbPath);
        }
    }

    [Fact(DisplayName = "联系人：删除主联系人自动移交，删除普通联系人不动主")]
    public void Delete_HandsOverPrimary()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            SeedSupplier("S001");
            var primary = SeedContact("S001", "主", "primary@supplier.cn", isPrimary: true, sortCode: 1);
            var backup = SeedContact("S001", "备选", "backup@supplier.cn", sortCode: 2);
            var plain = SeedContact("S001", "普通", "plain@supplier.cn", sortCode: 3);

            var service = new SupplierContactService();

            // 删普通联系人：主联系人不变
            Assert.Equal("已删除", service.Delete(plain.Id));
            Assert.True(SupplierContact.FindById(primary.Id).IsPrimary);

            // 删主联系人：移交给备选
            var message = service.Delete(primary.Id);
            Assert.Contains("主联系人已转给 备选", message);
            Assert.True(SupplierContact.FindById(backup.Id).IsPrimary);
            Assert.Null(SupplierContact.FindById(primary.Id));
        }
        finally
        {
            if (File.Exists(dbPath)) File.Delete(dbPath);
        }
    }

    [Fact(DisplayName = "联系人：最后一个可用联系人被删后给出「暂无可用主联系人」提示")]
    public void Delete_LastContact_Warns()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            SeedSupplier("S001");
            var only = SeedContact("S001", "唯一", "only@supplier.cn", isPrimary: true);

            var message = new SupplierContactService().Delete(only.Id);

            Assert.Contains("暂无可用主联系人", message);
            Assert.Empty(SupplierContact.FindAllBySupplierCode("S001"));

            // 删除不存在的行返回 null（控制器据此给 404）
            Assert.Null(new SupplierContactService().Delete(999999));
        }
        finally
        {
            if (File.Exists(dbPath)) File.Delete(dbPath);
        }
    }

    [Fact(DisplayName = "联系人接口：看板带出联系人统计与选中供应商的联系人")]
    public void Api_Get_ReturnsBoard()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            SeedSupplier("S001", "供应商一");
            SeedSupplier("S002", "供应商二");
            SeedContact("S001", "主", "primary@supplier.cn", isPrimary: true);
            SeedContact("S001", "备", null);
            SeedContact("S002", "别家", "other@supplier.cn");

            var ctrl = new SupplierContactApiController();
            var ok = Assert.IsType<OkObjectResult>(ctrl.Get("S001", null).Result);
            var board = Assert.IsType<SupplierContactBoardDto>(ok.Value);

            var s1 = board.Suppliers.Single(e => e.SupplierCode == "S001");
            Assert.Equal(2, s1.ContactCount);
            Assert.Equal("主", s1.PrimaryName);
            Assert.True(s1.HasUsablePrimary);

            // S002 有联系人但没有主联系人 → 页面要能标红提示
            var s2 = board.Suppliers.Single(e => e.SupplierCode == "S002");
            Assert.False(s2.HasUsablePrimary);

            Assert.Equal(2, board.Contacts.Count);
            Assert.Equal("主", board.Contacts[0].ContactName); // 主联系人在前
        }
        finally
        {
            if (File.Exists(dbPath)) File.Delete(dbPath);
        }
    }

    [Fact(DisplayName = "联系人接口：删不存在返回 404，保存校验失败走统一业务异常")]
    public void Api_Delete_NotFound()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var ctrl = new SupplierContactApiController();

            var notFound = Assert.IsType<NotFoundObjectResult>(ctrl.Delete(123456).Result);
            Assert.Equal(404, Assert.IsType<ApiError>(notFound.Value).Code);

            // 校验失败由 ApiExceptionFilter 统一转 400；直接调动作方法时表现为抛 IqcBusinessException
            Assert.Throws<IqcBusinessException>(() => ctrl.Save(new SupplierContactSaveDto
            {
                SupplierCode = "NOPE",
                ContactName = "张工",
                Email = "z@supplier.cn"
            }));
        }
        finally
        {
            if (File.Exists(dbPath)) File.Delete(dbPath);
        }
    }
}
