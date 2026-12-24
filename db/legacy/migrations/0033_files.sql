/* ============================================================================
   Migration 0033: Files (Files) and the field type Files
   ----------------------------------------------------------------------------
   User decision (2026-10-08): the information about uploaded files is in the
   database, their content in the file store on the server (Files:Path). A new
   field type Files in the form: one or more files (a list of { id, name }).
   First use: images of the goods in the warehouse.
   Customer data impact: none (a new table; the CHECK only widens).
   One transaction; skipped if already applied.
   ============================================================================ */

SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

IF EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE Version = 33)
    SET NOEXEC ON;
GO

BEGIN TRANSACTION;
GO

/* Uploaded files (user decision 2026-10-08): only the information is here, the content is in the file store (IFileStore;
   the first implementation is a folder on the server, Files:Path), named by the SHA-256 hash of the content - the same
   content is stored once. Who it belongs to isn't here: the owner keeps that in its own link table (item image:
   process.Inventory_ItemImage; later a step attachment). A file is never served statically; the screen that shows it
   (it checks the permission) gives a signed link with an expiry. */
CREATE TABLE dbo.Files (
    Id          UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_Files_Id DEFAULT (NEWSEQUENTIALID()),
    Sha256      BINARY(32)       NOT NULL,   -- the content's hash = its name in the store
    Size        BIGINT           NOT NULL,
    ContentType NVARCHAR(100)    NOT NULL,   -- the type found from the first bytes of the content (image/jpeg...)
    FileName    NVARCHAR(260)    NOT NULL,   -- the name given at upload
    ActorId     UNIQUEIDENTIFIER NOT NULL,   -- the uploader (Actors)
    CreatedAt   DATETIME2(0)     NOT NULL CONSTRAINT DF_Files_CreatedAt DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT PK_Files PRIMARY KEY (Id),
    CONSTRAINT FK_Files_Actor FOREIGN KEY (ActorId) REFERENCES dbo.Actors (Id),
    CONSTRAINT CK_Files_Size CHECK (Size > 0)
);
GO

CREATE INDEX IX_Files_Sha256 ON dbo.Files (Sha256);
GO

ALTER TABLE dbo.TemplateWorkflowFields DROP CONSTRAINT CK_TplWfFields_DataType;
ALTER TABLE dbo.TemplateWorkflowFields ADD CONSTRAINT CK_TplWfFields_DataType
    CHECK (DataType IN (N'Text', N'Number', N'Decimal', N'Date', N'Bool', N'Table', N'Reference', N'Files'));
GO

INSERT INTO dbo.SchemaVersions (Version, Name) VALUES (33, N'Files: Files; field type Files');
GO

COMMIT TRANSACTION;
GO

SET NOEXEC OFF;
GO
