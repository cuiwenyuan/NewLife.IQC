// 兼容垫片（Compatibility Shim）
//
// NewLife.XCode 代码生成器（xcodetool 11.25.2026.719-beta）在为实体生成 Biz 分部类时，
// 会无条件输出以下两条 using 指令：
//     using System.Web;
//     using System.Web.Script.Serialization;
// 这两个命名空间仅存在于 .NET Framework，在 .NET 8 运行时/编译期均不存在。
// 经验证，生成代码本身从未实际使用其中的任何类型，因此这里仅声明两个空命名空间以满足
// using 指令的解析，从而保持「Model.xml -> xcode -gen -> *.cs」单一事实源流程不被破坏
// （不手工修改生成文件）。
//
// 当代码生成器升级为不再输出这两条 using 时，本文件可安全删除。
namespace System.Web
{
}

namespace System.Web.Script.Serialization
{
}
