-- =====================================================================
-- 29 · InspectItemDict → InspectItem、DefectDict → Defect 全链路重命名（2026-12-02）
-- 依据：用户拍板字典表去 Dict 后缀，与实体/服务/前端/API 路由同步
-- 定位：仅针对「曾用旧名执行过 18~27」的环境负责改名；
--       全新环境 19/22/23/24/25 已直接建 IQC_InspectItem / IQC_Defect，本脚本自动跳过（幂等）。
-- 幂等：全部操作带 IF EXISTS 守卫，可重复执行
-- 执行：sqlcmd -S . -E -d IQC -f 65001 -i 29-dict-tables-rename.sql
-- =====================================================================

-- 1) 表改名
IF OBJECT_ID('dbo.IQC_InspectItemDict', 'U') IS NOT NULL
   AND OBJECT_ID('dbo.IQC_InspectItem', 'U') IS NULL
BEGIN
    EXEC sp_rename 'dbo.IQC_InspectItemDict', 'IQC_InspectItem';
    PRINT '1a) table renamed IQC_InspectItemDict -> IQC_InspectItem';
END
ELSE
    PRINT '1a) skip: IQC_InspectItemDict already renamed or missing';

IF OBJECT_ID('dbo.IQC_DefectDict', 'U') IS NOT NULL
   AND OBJECT_ID('dbo.IQC_Defect', 'U') IS NULL
BEGIN
    EXEC sp_rename 'dbo.IQC_DefectDict', 'IQC_Defect';
    PRINT '1b) table renamed IQC_DefectDict -> IQC_Defect';
END
ELSE
    PRINT '1b) skip: IQC_DefectDict already renamed or missing';

GO

-- 2) 索引改名（PK / 业务码唯一索引 / 类别普通索引；sp_rename 改表名不连带索引名）
IF OBJECT_ID('dbo.IQC_InspectItem', 'U') IS NOT NULL
BEGIN
    IF EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID('dbo.IQC_InspectItem') AND name = 'PK_IQC_InspectItemDict')
        EXEC sp_rename 'dbo.IQC_InspectItem.PK_IQC_InspectItemDict', 'PK_IQC_InspectItem', 'INDEX';
    IF EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID('dbo.IQC_InspectItem') AND name = 'IU_IQC_InspectItemDict_InspectItemCode')
        EXEC sp_rename 'dbo.IQC_InspectItem.IU_IQC_InspectItemDict_InspectItemCode', 'IU_IQC_InspectItem_InspectItemCode', 'INDEX';
    IF EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID('dbo.IQC_InspectItem') AND name = 'IX_IQC_InspectItemDict_Category')
        EXEC sp_rename 'dbo.IQC_InspectItem.IX_IQC_InspectItemDict_Category', 'IX_IQC_InspectItem_Category', 'INDEX';
    PRINT '2a) IQC_InspectItem indexes renamed';
END

IF OBJECT_ID('dbo.IQC_Defect', 'U') IS NOT NULL
BEGIN
    IF EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID('dbo.IQC_Defect') AND name = 'PK_IQC_DefectDict')
        EXEC sp_rename 'dbo.IQC_Defect.PK_IQC_DefectDict', 'PK_IQC_Defect', 'INDEX';
    IF EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID('dbo.IQC_Defect') AND name = 'IU_IQC_DefectDict_DefectCode')
        EXEC sp_rename 'dbo.IQC_Defect.IU_IQC_DefectDict_DefectCode', 'IU_IQC_Defect_DefectCode', 'INDEX';
    IF EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID('dbo.IQC_Defect') AND name = 'IX_IQC_DefectDict_Category')
        EXEC sp_rename 'dbo.IQC_Defect.IX_IQC_DefectDict_Category', 'IX_IQC_Defect_Category', 'INDEX';
    PRINT '2b) IQC_Defect indexes renamed';
END

GO

-- 3) 菜单同步（控制器 [Menu] 特性改名后，历史菜单行的 Name/Url/FullName 需对齐）
UPDATE [Menu]
   SET Name       = REPLACE(Name,     'InspectItemDict', 'InspectItem'),
       Url        = REPLACE(Url,      'InspectItemDict', 'InspectItem'),
       FullName   = REPLACE(FullName, 'InspectItemDict', 'InspectItem'),
       UpdateTime = GETDATE(),
       UpdateUser = N'admin'
 WHERE Name LIKE '%InspectItemDict%' OR Url LIKE '%InspectItemDict%' OR FullName LIKE '%InspectItemDict%';

UPDATE [Menu]
   SET Name       = REPLACE(Name,     'DefectDict', 'Defect'),
       Url        = REPLACE(Url,      'DefectDict', 'Defect'),
       FullName   = REPLACE(FullName, 'DefectDict', 'Defect'),
       UpdateTime = GETDATE(),
       UpdateUser = N'admin'
 WHERE Name LIKE '%DefectDict%' OR Url LIKE '%DefectDict%' OR FullName LIKE '%DefectDict%';
PRINT '3) menu rows updated';

GO

-- 4) 回查
SELECT name FROM sys.tables WHERE name IN ('IQC_InspectItemDict','IQC_InspectItem','IQC_DefectDict','IQC_Defect');
SELECT t.name AS Tbl, i.name AS IdxName FROM sys.indexes i JOIN sys.tables t ON i.object_id=t.object_id
 WHERE t.name IN ('IQC_InspectItem','IQC_Defect') AND i.name IS NOT NULL ORDER BY t.name, i.name;
SELECT ID, Name, Url FROM [Menu] WHERE Name LIKE '%InspectItem%' OR Name LIKE '%Defect%';
GO
