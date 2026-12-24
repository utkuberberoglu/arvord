using App.Sdk;

// A table before and after the page designer's "Edit table…" (Features/PageDesign/TableEditTests, Rules/TableEditSqlTests): the
// same [DataModel] GUID in two shapes, so the migration "Edit table…" writes can be run on a database that has the old shape and
// rows, as a customer's server has it when the changed code arrives. Neither owner is a process (no [Process]): the catalog never
// sees them; a test hands their models to the store itself. The owner's name gives the table its prefix: process.Shelf_Box.

namespace App.Tests.Code.TableEdits.Before
{
    public sealed class ShelfProcess
    {
    }

    [DataModel("5f0c2f0e-6a43-4e57-9d2b-6b1f3f0d9a11")]
    public sealed class Box
    {
        public Guid Id { get; set; }
        [Index, MaxLength(50)] public string Label { get; set; } = "";
        [References(typeof(App.Sdk.Tables.User))] public Guid? OwnerId { get; set; }
        public string? Note { get; set; }
        public int? Count { get; set; }
        [MaxLength(20)] public string? Size { get; set; }
    }
}

// A table made before every table had IsDeleted and its own times (2026-12-06), then given them (Edit table… offers them): the rows
// already there get No and the moment the columns are added.
namespace App.Tests.Code.TableEdits.Unstamped
{
    public sealed class CrateProcess
    {
    }

    [DataModel("7a3d9c21-4b6e-4f0a-8c5d-2e1f9b7a6c33")]
    public sealed class Crate
    {
        public Guid Id { get; set; }
        [MaxLength(50)] public string Label { get; set; } = "";
    }
}

namespace App.Tests.Code.TableEdits.Stamped
{
    public sealed class CrateProcess
    {
    }

    [DataModel("7a3d9c21-4b6e-4f0a-8c5d-2e1f9b7a6c33")]
    public sealed class Crate
    {
        public Guid Id { get; set; }
        [MaxLength(50)] public string Label { get; set; } = "";
        public bool IsDeleted { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
    }
}

namespace App.Tests.Code.TableEdits.After
{
    public sealed class ShelfProcess
    {
    }

    /// <summary>Label renamed to Title and OwnerId to KeeperId, Note removed, Count required, Size longer.</summary>
    [DataModel("5f0c2f0e-6a43-4e57-9d2b-6b1f3f0d9a11")]
    public sealed class Box
    {
        public Guid Id { get; set; }
        [Index, MaxLength(50)] public string Title { get; set; } = "";
        [References(typeof(App.Sdk.Tables.User))] public Guid? KeeperId { get; set; }
        public int Count { get; set; }
        [MaxLength(40)] public string? Size { get; set; }
    }
}
