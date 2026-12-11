using App.Sdk;

namespace App.Tests.Code.Signoffs
{
    /// <summary>
    /// The tests' process with the page designer's two person pieces (owner's request 2026-12-02; docs/processes/choices-and-values.md
    /// "Who started and who acts"): Started by and Acting person, read-only Reference fields whose values come from the code the
    /// designer writes for them (DataCode.PersonPiece, the same text), and the steps' Post-work writing them into this process's
    /// Signoff row with a Dropdown's line: Started by into EmployeeId on Start, Acting person into ApproverId on Check. Its design
    /// is made once per test API with these Ids (CodedDesigns.SignoffsAsync): Start ("Send") -> Check (the approver: "Approve";
    /// its timer takes "Approve" after a minute); both fields read-only on both steps.
    /// </summary>
    [Process(SignoffsProcess.Id)]
    public sealed partial class SignoffsProcess : ProcessDefinition<SignoffsForm>
    {
        public const string Id = "d8eeade0-426f-40f8-ae39-732e2790abb5";
        public const string StartId = "55ab6862-d071-4593-8ad4-35449e6075a6";
        public const string SendId = "b5f0e8cb-92ce-426a-af0b-d64de1668c3c";
        public const string CheckId = "2d37cb9e-1c25-4bca-b932-82cc5329a13e";
        public const string ApproveId = "ec061166-d069-4989-b58a-30e9369b3d07";
        public const string StartedById = "926fa885-4082-47b8-a75a-9ef9c9bc80cf";
        public const string ActingPersonId = "a2203cc5-8fce-462a-b828-a29c8c14d1fd";

        /// <summary>
        /// "Started by": the person who started the process - their name shows on the page, their Id is kept in the form.
        /// Written once, at the start (where the field is read-only and still empty): every step shows the same person.
        /// </summary>
        [FieldDefault("926fa885-4082-47b8-a75a-9ef9c9bc80cf")] // the field's Id: "Started by"
        public Reference? StartedByValue(PageRequest<SignoffsForm> request)
        {
            var person = request.Context.Initiator;
            return new Reference(person.Id, person.Name);
        }

        /// <summary>
        /// "Acting person": the person acting on the step - their name shows on the page, their Id is kept in the form. Written
        /// again on every step: while the step is open the page shows whoever opens it; its action saves who took it.
        /// </summary>
        [FieldDefault("a2203cc5-8fce-462a-b828-a29c8c14d1fd", Refresh = true)] // the field's Id: "Acting person"
        public Reference? ActingPersonValue(PageRequest<SignoffsForm> request)
        {
            var person = request.Context.Organization.FindPerson(request.Context.Actor.Id); // nobody when a timer, a schedule or sub-processes act
            return person is null ? null : new Reference(person.Id, person.Name); // nobody: the field keeps the person it had
        }

        /// <summary>Runs on "Start" when the process leaves it (the page designer's line for Started by).</summary>
        [StepExit("55ab6862-d071-4593-8ad4-35449e6075a6")] // the step's Id: "Start"
        public StepResult OnStartExit(StepRequest<SignoffsForm> request)
        {
            // Saves this step's fields to the Signoff table (Saves/SignoffRecord.cs).
            var signoff = SignoffRecord.Open(request.Context);
            signoff.EmployeeId = request.Form.StartedBy?.Id ?? signoff.EmployeeId;
            // bpm:fields Signoff
            if (SignoffRecord.Save(request.Context, signoff) is StepResult notSaved) return notSaved;
            return StepResult.Continue();
        }

        /// <summary>Runs on "Check" when the process leaves it (the page designer's line for Acting person).</summary>
        [StepExit("2d37cb9e-1c25-4bca-b932-82cc5329a13e")] // the step's Id: "Check"
        public StepResult OnCheckExit(StepRequest<SignoffsForm> request)
        {
            // Saves this step's fields to the Signoff table (Saves/SignoffRecord.cs).
            var signoff = SignoffRecord.Open(request.Context);
            signoff.ApproverId = request.Form.ActingPerson?.Id;
            // bpm:fields Signoff
            if (SignoffRecord.Save(request.Context, signoff) is StepResult notSaved) return notSaved;
            return StepResult.Continue();
        }

        /// <summary>A process's Signoff row as the steps wrote it (args: process - its Id).</summary>
        [Command("row", ReadOnly = true)]
        public object Row(CommandRequest<SignoffsForm> request)
        {
            var id = Guid.Parse(request.Arg<string>("process")!);
            var signoff = request.Context.Data.Query<Signoff>().FirstOrDefault(s => s.Id == id);
            return new SignoffRow(signoff?.EmployeeId, signoff?.ApproverId);
        }
    }

    /// <summary>A process's Signoff row as the "row" command answers it (null: no row, or no value).</summary>
    public sealed record SignoffRow(Guid? EmployeeId, Guid? ApproverId);

    public sealed class SignoffsForm
    {
        [Field(SignoffsProcess.StartedById)] public Reference? StartedBy { get; set; }
        [Field(SignoffsProcess.ActingPersonId)] public Reference? ActingPerson { get; set; }
    }

    /// <summary>
    /// Who asked and who approved: its Id is its process's. EmployeeId points to User and is required; ApproverId points to User
    /// and may be empty (nobody approved yet).
    /// </summary>
    [DataModel("e21a1d03-b96b-4823-86d7-e8429690328c")]
    public sealed class Signoff
    {
        public Guid Id { get; set; }
        [References(typeof(App.Sdk.Tables.User))] public Guid EmployeeId { get; set; }
        [References(typeof(App.Sdk.Tables.User))] public Guid? ApproverId { get; set; }
    }

    // The shared part as the page designer writes it (DataCode.Record): open this process's row, save it.

    /// <summary>This process's Signoff row: the row whose Id is the process's Id.</summary>
    public static class SignoffRecord
    {
        /// <summary>Opens the row: as it was last saved, or a new one while this process has none.</summary>
        public static Signoff Open(IFlowContext context) =>
            context.Data.Set<Signoff>().Find(context.InstanceId) ?? new Signoff { Id = context.InstanceId };

        /// <summary>Saves the row and answers null; a new row with a required column empty is not saved - Save answers why.</summary>
        public static StepResult? Save(IFlowContext context, Signoff signoff)
        {
            var rows = context.Data.Set<Signoff>();
            if (rows.Find(signoff.Id) is not null)
            {
                rows.Update(signoff); // saved before: updated
                return null;
            }
            // A new row: a required column left empty (0001-01-01, an empty Guid, 0, "") is not saved.
            if (signoff.EmployeeId == default) return NotSaved("Employee must be filled.");
            rows.Add(signoff);
            return null;
        }

        // Why the row is not saved: the person sees this sentence on the page, and nothing is saved.
        private static StepResult NotSaved(string sentence) => StepResult.Reject(sentence);
    }
}
