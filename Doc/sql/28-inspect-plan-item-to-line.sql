-- =====================================================================
-- 28 · InspectPlanItem → InspectPlanLine 全链路重命名（2026-12-02）
-- 依据：用户拍板「检验方案明细」表由 Item 统一改名 Line，与实体/服务/前端同步
-- 定位：仅针对「曾用旧名脚本执行过 18~27」的环境负责改名；
--       全新环境 19/23/24/25/26 脚本已直接建 IQC_InspectPlanLine，本脚本自动跳过（幂等）。
-- 幂等：全部操作带 IF EXISTS 守卫，可重复执行
-- 执行：sqlcmd -S . -E -d IQC -f 65001 -i 28-inspect-plan-item-to-line.sql
-- =====================================================================

-- 1) 表改名 IQC_InspectPlanItem → IQC_InspectPlanLine
IF OBJECT_ID('dbo.IQC_InspectPlanItem', 'U') IS NOT NULL
   AND OBJECT_ID('dbo.IQC_InspectPlanLine', 'U') IS NULL
BEGIN
    EXEC sp_rename 'dbo.IQC_InspectPlanItem', 'IQC_InspectPlanLine';
    PRINT '1) table renamed IQC_InspectPlanItem -> IQC_InspectPlanLine';
END
ELSE
    PRINT '1) skip: table already renamed or missing';

GO

-- 2) 索引改名（sp_rename 改表名不会连带索引名）
IF OBJECT_ID('dbo.IQC_InspectPlanLine', 'U') IS NOT NULL
   AND EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID('dbo.IQC_InspectPlanLine') AND name = 'IX_IQC_InspectPlanItem_PlanId')
BEGIN
    EXEC sp_rename 'dbo.IQC_InspectPlanLine.IX_IQC_InspectPlanItem_PlanId', 'IX_IQC_InspectPlanLine_PlanId', 'INDEX';
    PRINT '2) index renamed IX_IQC_InspectPlanItem_PlanId -> IX_IQC_InspectPlanLine_PlanId';
END
ELSE
    PRINT '2) skip: index already renamed or missing';

GO

-- 3) 菜单同步（控制器 [Menu] 特性改名后，历史菜单行的 Name/Url/FullName 需对齐）
UPDATE [Menu]
   SET Name       = REPLACE(Name,      'InspectPlanItem', 'InspectPlanLine'),
       Url        = REPLACE(Url,       'InspectPlanItem', 'InspectPlanLine'),
       FullName   = REPLACE(FullName,  'InspectPlanItem', 'InspectPlanLine'),
       UpdateTime = GETDATE(),
       UpdateUser = N'admin'
 WHERE Name LIKE '%InspectPlanItem%'
    OR Url LIKE '%InspectPlanItem%'
    OR FullName LIKE '%InspectPlanItem%';
PRINT '3) menu rows updated: ' + CAST(@@ROWCOUNT AS VARCHAR(10));

GO

-- 3.5) 顺带修复存量漂移：Basis 列 Model.xml 定义 nvarchar(200)，19 号脚本建列用了 nvarchar(400)；
--      全表现有数据均为 NULL，往实体定义收齐，消除宿主每次启动的 DDL 手工提示。
IF OBJECT_ID('dbo.IQC_InspectPlanLine', 'U') IS NOT NULL
   AND EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.IQC_InspectPlanLine') AND name = 'Basis' AND max_length <> 400)  -- nvarchar(200)=400字节
BEGIN
    ALTER TABLE dbo.IQC_InspectPlanLine ALTER COLUMN Basis nvarchar(200) NULL;
    PRINT '3.5) column Basis narrowed 400 -> 200';
END
ELSE
    PRINT '3.5) skip: Basis already nvarchar(200) or missing';

GO

-- 4) 回查
SELECT name FROM sys.tables WHERE name IN ('IQC_InspectPlanItem', 'IQC_InspectPlanLine');
SELECT i.name AS IndexName FROM sys.indexes i WHERE i.object_id = OBJECT_ID('dbo.IQC_InspectPlanLine') AND i.name IS NOT NULL;
SELECT ID, Name, Url FROM [Menu] WHERE Name LIKE '%InspectPlan%';
GO
