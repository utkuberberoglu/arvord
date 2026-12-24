namespace App.Processes
{
    /// <summary>
    /// Points the core at this assembly (WebApp.API: AddProcesses(typeof(ProcessesAssembly).Assembly)).
    /// The core finds every [Process] class here by reflection; nothing else needs registering.
    /// </summary>
    public static class ProcessesAssembly
    {
    }
}
