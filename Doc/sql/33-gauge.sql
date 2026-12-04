/*
  33-gauge.sql
  ----------------------------------------------------------------------------
  量具台账与校准有效期约束（Doc/19，C-6）。

  ① 新建 IQC_Gauge（量具台账：编号/名称/类型/量程/校准周期/最近与下次校准/证书号/状态/保管人/位置）；
  ② 唯一索引 GaugeCode；普通索引 Status、NextCalibrationDate（到期提醒扫描）；
  ③ IQC_InspectOrderItem 加列 GaugeCode（检验项快照所选量具编号；空=手输未登记）；
  ④ 审计列带 DB 级 DEFAULT + NOT NULL（Doc/09 规范）。

  注意：主键铁律（Doc/09）——自增 Int Id 主键，GaugeCode 是业务码做唯一索引，不做主键。

  特性：幂等（OBJECT_ID / sys.indexes / sys.columns 守卫）。
  执行：sqlcmd -S . -E -d IQC -f 65001 -b -i "Doc/sql/33-gauge.sql"
        （无 BOM UTF-8 必须 -f 65001；Git Bash 用相对路径）
  顺序：在 18~32 全部执行之后运行。全新库由 XCode 按 Model.xml 建表，无需本脚本。
  台账数据不迁移：量具由 QE 在 Cube 后台「量具台账」直接登记（量级小）。
  ----------------------------------------------------------------------------
*/
SET NOCOUNT ON;
SET XACT_ABORT ON;

BEGIN TRAN;

-- ① 新建量具台账表
IF OBJECT_ID('IQC_Gauge', 'U') IS NULL
BEGIN
    CREATE TABLE IQC_Gauge
    (
        Id                      int           IDENTITY(1,1) NOT NULL CONSTRAINT PK_IQC_Gauge PRIMARY KEY,
        GaugeCode               nvarchar(50)  NOT NULL,
        Name                    nvarchar(100) NOT NULL,
        Type                    nvarchar(50)  NULL,
        [Range]                 nvarchar(50)  NULL,
        Resolution              nvarchar(20)  NULL,
        CalibrationCycleMonths  int           NOT NULL CONSTRAINT DF_IQC_Gauge_CalibrationCycleMonths DEFAULT ((0)),
        LastCalibrationDate     datetime      NULL,
        NextCalibrationDate     datetime      NULL,
        CertificateNo           nvarchar(100) NULL,
        Status                  nvarchar(20)  NOT NULL CONSTRAINT DF_IQC_Gauge_Status DEFAULT (N'InUse'),
        Keeper                  nvarchar(50)  NULL,
        Location                nvarchar(100) NULL,
        Remark                  nvarchar(200) NULL,
        Enable                  bit           NOT NULL CONSTRAINT DF_IQC_Gauge_Enable DEFAULT ((1)),
        SortCode                bigint        NOT NULL CONSTRAINT DF_IQC_Gauge_SortCode DEFAULT ((0)),
        Deleted                 tinyint       NOT NULL CONSTRAINT DF_IQC_Gauge_Deleted DEFAULT ((0)),
        Enabled                 tinyint       NOT NULL CONSTRAINT DF_IQC_Gauge_Enabled DEFAULT ((1)),
        CreateUserId            int           NOT NULL CONSTRAINT DF_IQC_Gauge_CreateUserId DEFAULT ((0)),
        CreateUserName          nvarchar(100) NOT NULL CONSTRAINT DF_IQC_Gauge_CreateUserName DEFAULT (N'system'),
        CreateTime              datetime      NOT NULL CONSTRAINT DF_IQC_Gauge_CreateTime DEFAULT (getdate()),
        CreateIP                nvarchar(100) NOT NULL CONSTRAINT DF_IQC_Gauge_CreateIP DEFAULT (N''),
        UpdateUserId            int           NOT NULL CONSTRAINT DF_IQC_Gauge_UpdateUserId DEFAULT ((0)),
        UpdateUserName          nvarchar(100) NOT NULL CONSTRAINT DF_IQC_Gauge_UpdateUserName DEFAULT (N'system'),
        UpdateTime              datetime      NOT NULL CONSTRAINT DF_IQC_Gauge_UpdateTime DEFAULT (getdate()),
        UpdateIP                nvarchar(100) NOT NULL CONSTRAINT DF_IQC_Gauge_UpdateIP DEFAULT (N'')
    );
END;

-- ② 索引
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IU_IQC_Gauge_GaugeCode' AND object_id = OBJECT_ID('IQC_Gauge'))
    CREATE UNIQUE INDEX IU_IQC_Gauge_GaugeCode ON IQC_Gauge (GaugeCode);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_IQC_Gauge_Status' AND object_id = OBJECT_ID('IQC_Gauge'))
    CREATE INDEX IX_IQC_Gauge_Status ON IQC_Gauge (Status);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_IQC_Gauge_NextCalibrationDate' AND object_id = OBJECT_ID('IQC_Gauge'))
    CREATE INDEX IX_IQC_Gauge_NextCalibrationDate ON IQC_Gauge (NextCalibrationDate);

-- ③ 检验单项快照所选量具编号（幂等：sys.columns 守卫）
IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('IQC_InspectOrderItem') AND name = 'GaugeCode')
    ALTER TABLE IQC_InspectOrderItem ADD GaugeCode nvarchar(50) NULL;

COMMIT;
GO

IF OBJECT_ID('IQC_Gauge', 'U') IS NOT NULL
   AND EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('IQC_InspectOrderItem') AND name = 'GaugeCode')
    PRINT N'33 号脚本完成：IQC_Gauge 与 IQC_InspectOrderItem.GaugeCode 已就绪（台账由 QE 在后台登记）';
ELSE
    RAISERROR(N'33 号脚本失败：表或列未就绪', 16, 1);
GO
