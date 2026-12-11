/*
================================================================================
37 号迁移：尺寸实测值「默认填标准值」全局开关 + 测值来源留痕
================================================================================
依据：2026-12-11 用户拍板
  - 录入页尺寸单元格默认填该项标准值，只改有差异的件（减少逐件手打）
  - 出厂默认开启（参数行随本脚本插入，值=1）
  - 本期只作用于「尺寸/测量」类（外观=点按钮、性能=勾选，不涉及数值预填）
  - 来源留痕：InspectRecord 新增 ValueSource，区分「默认填」与「人工录」

变更：
  1) IQC_InspectRecord 新增 ValueSource nvarchar(20) NULL
     取值：Default=默认填标准值 / Manual=人工录入 / NULL=未录或历史数据未标记
     说明：不设 DEFAULT、不回填历史数据——历史单的实测值本就无从区分，
           编造来源比留空更危险，NULL 即「未标记」。
  2) IQC_SysParam 插入参数行 PrefillMeasureValue=1（幂等，已存在则不覆盖）
     参数值语义：1/true = 预填；0/false/其它 = 不预填（安全侧，只认 1/true 为开）

特性：全脚本幂等（COL_LENGTH / NOT EXISTS 守卫），可重复执行。

执行方式：
  sqlcmd -S <服务器> -d IQC -E -f 65001 -i Doc/sql/37-prefill-measure-value.sql
  （加列属 DDL，建议先停 IQC 宿主，避免 XCode 连接占用）

部署序列：18~31 → 32/33/35 → 34 → 36 → 37
================================================================================
*/

SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

PRINT N'=== 37 号迁移开始 ===';
GO

/*------------------------------------------------------------------
  1. IQC_InspectRecord 增加 ValueSource 列
------------------------------------------------------------------*/
IF COL_LENGTH(N'IQC_InspectRecord', N'ValueSource') IS NULL
BEGIN
    ALTER TABLE IQC_InspectRecord ADD ValueSource nvarchar(20) NULL;
    PRINT N'已新增列 IQC_InspectRecord.ValueSource';
END
ELSE
    PRINT N'列 IQC_InspectRecord.ValueSource 已存在，跳过';
GO

-- XCode 的 Map 阶段需要列已存在后才允许访问；此处保持空值，不做历史回填
UPDATE IQC_InspectRecord SET ValueSource = NULL WHERE 1 = 0;  -- 占位：保持批处理边界，语义上无操作
GO

/*------------------------------------------------------------------
  2. 系统参数：尺寸实测值默认填标准值
------------------------------------------------------------------*/
IF NOT EXISTS (SELECT 1 FROM IQC_SysParam WHERE ParamKey = N'PrefillMeasureValue')
BEGIN
    INSERT INTO IQC_SysParam
        (ParamKey, ParamValue, ParamName, Remark, Enable,
         SortCode, Deleted, Enabled,
         CreateUserId, CreateUserName, CreateTime, CreateIP,
         UpdateUserId, UpdateUserName, UpdateTime, UpdateIP)
    VALUES
        (N'PrefillMeasureValue', N'1', N'尺寸实测值默认填标准值',
         N'1=预填(仅尺寸/测量类)；0=留空手填。只认 1/true 为开，改完刷新录入页生效',
         1, 0, 0, 1,
         0, N'system', GETDATE(), N'127.0.0.1',
         0, N'system', GETDATE(), N'127.0.0.1');
    PRINT N'已插入参数 PrefillMeasureValue=1（开启预填）';
END
ELSE
    PRINT N'参数 PrefillMeasureValue 已存在，保留现场值';
GO

PRINT N'=== 37 号迁移完成 ===';
GO
