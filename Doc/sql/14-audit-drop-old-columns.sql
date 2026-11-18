/* =============================================================
   14 · Business-table audit fields - drop the old columns
   Target : SQL Server, database IQC (Data Source=. / integrated auth)
   Run    : sqlcmd -S . -d IQC -E -b -i Doc/sql/14-audit-drop-old-columns.sql

   Preconditions:
     - 14-audit-backfill.sql has been executed
     - the 17 business tables show no NULL in CreateUserName / CreateTime /
       UpdateUserName / UpdateTime
     - a database backup has been taken

   Scope: only this project's own 8 legacy columns.
   Cube(Membership) tables are NOT touched - notably Attachment.UploadTime,
   which is a framework column and looks identical to our old UploadTime.

   Pure ASCII on purpose: see the note in 14-audit-backfill.sql.
   ============================================================= */
SET NOCOUNT ON;
SET XACT_ABORT ON;

BEGIN TRAN;

-- InspectionOrder.Creator       -> merged into CreateUserName
IF COL_LENGTH('dbo.InspectionOrder', 'Creator') IS NOT NULL
    ALTER TABLE dbo.InspectionOrder DROP COLUMN [Creator];

-- Receipt.Creator               -> merged into CreateUserName
IF COL_LENGTH('dbo.Receipt', 'Creator') IS NOT NULL
    ALTER TABLE dbo.Receipt DROP COLUMN [Creator];

-- DefectPhoto.Uploader          -> merged into CreateUserName
IF COL_LENGTH('dbo.DefectPhoto', 'Uploader') IS NOT NULL
    ALTER TABLE dbo.DefectPhoto DROP COLUMN [Uploader];

-- DefectPhoto.UploadTime        -> merged into CreateTime
IF COL_LENGTH('dbo.DefectPhoto', 'UploadTime') IS NOT NULL
    ALTER TABLE dbo.DefectPhoto DROP COLUMN [UploadTime];

-- InspectReport.Generator       -> merged into CreateUserName
IF COL_LENGTH('dbo.InspectReport', 'Generator') IS NOT NULL
    ALTER TABLE dbo.InspectReport DROP COLUMN [Generator];

-- InspectReport.GenerateTime    -> merged into CreateTime
IF COL_LENGTH('dbo.InspectReport', 'GenerateTime') IS NOT NULL
    ALTER TABLE dbo.InspectReport DROP COLUMN [GenerateTime];

-- DisposalRecord.Handler        -> merged into CreateUserName
IF COL_LENGTH('dbo.DisposalRecord', 'Handler') IS NOT NULL
    ALTER TABLE dbo.DisposalRecord DROP COLUMN [Handler];

-- DisposalRecord.HandleTime     -> merged into CreateTime
IF COL_LENGTH('dbo.DisposalRecord', 'HandleTime') IS NOT NULL
    ALTER TABLE dbo.DisposalRecord DROP COLUMN [HandleTime];

COMMIT;

/* ---------- self check: must return 0 rows ---------- */
/* Attachment.UploadTime belongs to Cube(Membership) and is out of scope. */
SELECT TABLE_NAME, COLUMN_NAME
  FROM INFORMATION_SCHEMA.COLUMNS
 WHERE COLUMN_NAME IN ('Creator','Uploader','UploadTime','Generator','GenerateTime','Handler','HandleTime')
   AND TABLE_NAME IN ('InspectionOrder','Receipt','DefectPhoto','InspectReport','DisposalRecord');
