using App.Sdk;

namespace App.Processes.CretditRequest
{
    /// <summary>
    /// "Cretdit Request" process code, tied to the design by GUID. Paths/ holds one file per path
    /// condition; action handlers ([Action("action-guid")]) can go in their own files too.
    /// </summary>
    [Process("8b838906-a714-4fce-a550-44b855b75349")]
    public sealed partial class CretditRequestProcess : ProcessDefinition<CretditRequestFormData>
    {
    }
}
