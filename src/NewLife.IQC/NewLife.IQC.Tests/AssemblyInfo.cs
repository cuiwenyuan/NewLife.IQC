using Xunit;

// XCode 实体的 Meta.ConnName 是全局静态状态，TestDb.NewDb() 会改写全部实体的连接名。
// 若 xUnit 并行执行不同测试类，A 类的 NewDb() 可能在 B 类查询途中切走连接名，
// 导致偶发「新库无表」或查到空结果。这里禁用默认并行，用少量执行时间换测试稳定性。
[assembly: CollectionBehavior(DisableTestParallelization = true)]
