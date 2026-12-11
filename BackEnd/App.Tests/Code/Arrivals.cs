using App.Sdk;

namespace App.Tests.Code.Arrivals
{
    /// <summary>
    /// The tests' process whose page rules read the action that brought it to its step (IFlowContext.ArrivedBy, SDK 1.10):
    /// "Came by" shows that action's name, worked out by the code; "Note" is asked for only on a step the process arrived at -
    /// hidden on the first step, required after it. Its design is made once per test API with these Ids
    /// (CodedDesigns.ArrivalsAsync): Start ("Send") -> Check (the initiator: "Done"), Note editable on Check.
    /// </summary>
    [Process(ArrivalsProcess.Id)]
    public sealed class ArrivalsProcess : ProcessDefinition<ArrivalsForm>
    {
        public const string Id = "71cb8efd-849b-4580-8379-ee168d1eeb0a";
        public const string NoteId = "9b422f62-1d97-45cd-8f5d-d4e2f7f2a124";
        public const string CameById = "a050788e-dc68-46b7-badd-22a7df67cb74";

        [FieldStates]
        public void States(PageRequest<ArrivalsForm> request)
        {
            request.Computed(f => f.CameBy);
            request.Form.CameBy = request.Context.ArrivedBy?.ActionName;
            if (request.Context.ArrivedBy is null)
                request.Hide(f => f.Note);
            else
                request.Require(f => f.Note);
        }
    }

    public sealed class ArrivalsForm
    {
        [Field(ArrivalsProcess.NoteId)] public string? Note { get; set; }
        [Field(ArrivalsProcess.CameById)] public string? CameBy { get; set; }
    }
}
