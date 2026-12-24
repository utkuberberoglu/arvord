namespace App.Persistence.ProcessData
{
    /// <summary>process.DataModels: which table a process data model (its GUID) owns. Written by ProcessDataStore's own SQL.</summary>
    public sealed class ProcessDataModel
    {
        public Guid ModelId { get; set; }
        public string TableName { get; set; } = "";
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
    }

    /// <summary>process.DataMigrations: which migration file of which process (or shared module) has run.</summary>
    public sealed class ProcessDataMigration
    {
        public Guid TemplateWorkflowId { get; set; }
        public string FileName { get; set; } = "";
        public DateTime AppliedAt { get; set; }
    }
}
