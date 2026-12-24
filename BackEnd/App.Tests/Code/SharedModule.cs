using App.Sdk;

namespace App.Tests.Code.Shared
{
    /// <summary>
    /// The tests' own process code (the test API runs this assembly in place of App.Processes) has one shared data module (SDK
    /// 1.14): its table, process.SharedNote, is every process's - the page designer offers it with the shared tables.
    /// </summary>
    [DataModule("a55e4011-2426-46b4-a562-a043659d9cdc")]
    public sealed class SharedModule
    {
    }

    /// <summary>A row of the shared module's one table.</summary>
    [DataModel("ac12d70b-a65a-4130-aa05-28bdc885d1e9")]
    public sealed class SharedNote
    {
        public Guid Id { get; set; }
        [MaxLength(100)] public string Text { get; set; } = "";
    }
}
