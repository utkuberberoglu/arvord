using App.Sdk;
using System.Runtime.CompilerServices;

namespace App.Tests.Code.Trips
{
    /// <summary>
    /// The tests' process whose steps write this process's rows of its tables in their Post-work, the code as the page designer
    /// writes it (owner's decision 2026-12-01; docs/processes/writing-to-a-table.md): Start's Post-work writes Destination into
    /// the Trip row and Phone into the Contact row - two tables in one step's Post-work - with two ready values, the person who
    /// started into TravellerId and now into SentAt (no field), and Check's writes only Note. The actions' own code, as the Flow
    /// designer writes it since 2026-12-02 (one row per press, saved once at the end): "Send" sets the Outcome on the row Start's
    /// Post-work then makes, "Close" is the code untouched, "Done" sets the Outcome on the row Check's Post-work then saves - and
    /// a second method of "Done", as the designer wrote it before, sets IsChecked and saves the row itself. TripRecord and
    /// ContactRecord are the shared part (Saves/&lt;Table&gt;Record.cs). Its design is made once per test API with these Ids
    /// (CodedDesigns.TripsAsync): Start ("Send", "Close" - no path: the process ends) -> Check (the initiator: "Done");
    /// Destination and Note editable on both steps.
    /// </summary>
    [Process(TripsProcess.Id)]
    public sealed partial class TripsProcess : ProcessDefinition<TripsForm>
    {
        public const string Id = "6edf9f2c-5752-45ce-aaf2-2a0318efaa03";
        public const string StartId = "920fe6de-a943-40f1-a56d-a38d0e0298c9";
        public const string SendId = "b652f1b4-3a1a-4d50-9277-6819a72a401e";
        public const string CloseId = "5e0c8a91-7d24-4b6f-a3e8-2c9f1d7b6a40";
        public const string CheckId = "3148fd3d-c78a-464d-8511-e8ed6ab0afef";
        public const string DoneId = "a86c35b8-157d-4750-ae67-2084e1a810b7";
        public const string DestinationId = "c08f4b1e-e167-41f4-93e7-6cdeadcde714";
        public const string PhoneId = "749919f9-7631-42ba-8fd8-4d9106cec355";
        public const string NoteId = "0f5181c7-ca2a-453a-8d49-15353d19c5d6";

        /// <summary>Runs on "Start" when the request leaves it (the page designer's lines for Destination and Phone).</summary>
        [StepExit("920fe6de-a943-40f1-a56d-a38d0e0298c9")] // the step's Id (TemplateWorkflowSteps.Id): "Start"; the method's name does not bind it
        public StepResult OnStartExit(StepRequest<TripsForm> request)
        {
            // Saves this step's fields to the Trip table (Saves/TripRecord.cs).
            var trip = TripRecord.Open(request.Context);
            trip.Destination = request.Form.Destination ?? trip.Destination;
            trip.TravellerId = request.Context.Initiator.Id;
            trip.SentAt = request.Context.UtcNow;
            // bpm:fields Trip
            if (TripRecord.Save(request.Context, trip) is StepResult notSaved) return notSaved;

            // Saves this step's fields to the Contact table (Saves/ContactRecord.cs).
            var contact = ContactRecord.Open(request.Context);
            contact.Phone = request.Form.Phone ?? contact.Phone;
            // bpm:fields Contact
            if (ContactRecord.Save(request.Context, contact) is StepResult notSaved2) return notSaved2;
            return StepResult.Continue();
        }

        /// <summary>Runs on "Check" when the request leaves it (the page designer's line for Note).</summary>
        [StepExit("3148fd3d-c78a-464d-8511-e8ed6ab0afef")] // the step's Id (TemplateWorkflowSteps.Id): "Check"; the method's name does not bind it
        public StepResult OnCheckExit(StepRequest<TripsForm> request)
        {
            // Saves this step's fields to the Trip table (Saves/TripRecord.cs).
            var trip = TripRecord.Open(request.Context);
            trip.Note = request.Form.Note;
            // bpm:fields Trip
            if (TripRecord.Save(request.Context, trip) is StepResult notSaved) return notSaved;
            return StepResult.Continue();
        }

        /// <summary>Runs when "Send" is taken on "Start", before the step's Post-work: the outcome, on the row the Post-work makes.</summary>
        [Action(SendId)]
        public ActionResult OnStartSend(ActionRequest<TripsForm> request)
        {
            var trip = TripRecord.Open(request.Context);
            trip.Outcome = "Sent";

            // The step's Post-work (Steps/OnStartExit.cs) saves the Trip row after this code, with the step's fields.
            return ActionResult.Continue();
        }

        /// <summary>Runs when "Close" is taken on "Start", before the step's Post-work: the ready code as the Flow designer writes it, untouched.</summary>
        [Action(CloseId)]
        public ActionResult OnStartClose(ActionRequest<TripsForm> request)
        {
            // request.Form holds the fields; what you set on it is saved.
            var trip = TripRecord.Open(request.Context);
            // Set its columns here.

            // The step's Post-work (Steps/OnStartExit.cs) saves the Trip row after this code, with the step's fields.
            // To stop the action, return ActionResult.Reject("your sentence"): the person sees the sentence and nothing is saved.
            return ActionResult.Continue();
        }

        /// <summary>Runs when "Done" is taken on "Check", before the step's Post-work: the outcome, on the row the Post-work saves.</summary>
        [Action(DoneId)]
        public ActionResult OnCheckDone(ActionRequest<TripsForm> request)
        {
            var trip = TripRecord.Open(request.Context);
            trip.Outcome = "Done";

            // The step's Post-work (Steps/OnCheckExit.cs) saves the Trip row after this code, with the step's fields.
            return ActionResult.Continue();
        }

        /// <summary>
        /// Runs after OnCheckDone (method-name order) when "Done" is taken: an action's code as the Flow designer wrote it before
        /// 2026-12-02, which saves the row itself - it gets the same row, and the row saved twice in one press is harmless.
        /// </summary>
        [Action(DoneId)]
        public ActionResult OnCheckDoneAsBefore(ActionRequest<TripsForm> request)
        {
            var trip = TripRecord.Open(request.Context);
            trip.IsChecked = true;

            if (TripRecord.Save(request.Context, trip) is StepResult notSaved) return ActionResult.Reject(notSaved.Message!);
            return ActionResult.Continue();
        }

        /// <summary>What a process's rows hold (args: process - its Id).</summary>
        [Command("rows", ReadOnly = true)]
        public object Rows(CommandRequest<TripsForm> request)
        {
            var id = Guid.Parse(request.Arg<string>("process")!);
            var trip = request.Context.Data.Query<Trip>().FirstOrDefault(t => t.Id == id);
            var contact = request.Context.Data.Query<Contact>().FirstOrDefault(c => c.Id == id);
            return new TripRows(trip?.Destination, trip?.Note, trip?.Outcome, contact?.Phone, trip?.IsChecked);
        }

        /// <summary>Who started a process's trip and when it was sent, as Start's ready values wrote them (args: process - its Id).</summary>
        [Command("starter", ReadOnly = true)]
        public object Starter(CommandRequest<TripsForm> request)
        {
            var id = Guid.Parse(request.Arg<string>("process")!);
            var trip = request.Context.Data.Query<Trip>().FirstOrDefault(t => t.Id == id);
            return new TripStarter(trip?.TravellerId, trip?.SentAt);
        }

        /// <summary>How many trips go to a destination (args: destination).</summary>
        [Command("count", ReadOnly = true)]
        public object Count(CommandRequest<TripsForm> request)
        {
            var destination = request.Arg<string>("destination")!;
            return request.Context.Data.Query<Trip>().Count(t => t.Destination == destination);
        }
    }

    /// <summary>A process's rows as the "rows" command answers them (null: no row, or no value).</summary>
    public sealed record TripRows(string? Destination, string? Note, string? Outcome, string? Phone, bool? IsChecked = null);

    /// <summary>A trip's ready values as the "starter" command answers them (null: no row).</summary>
    public sealed record TripStarter(Guid? TravellerId, DateTime? SentAt);

    public sealed class TripsForm
    {
        [Field(TripsProcess.DestinationId)] public string? Destination { get; set; }
        [Field(TripsProcess.PhoneId)] public string? Phone { get; set; }
        [Field(TripsProcess.NoteId)] public string? Note { get; set; }
    }

    /// <summary>
    /// A trip: its Id is its process's. Destination, the traveller (a person: a reference to User) and when it was sent are
    /// required; Note, Outcome and IsChecked may be empty.
    /// </summary>
    [DataModel("ff125dd5-815a-4e31-9bad-552614d8cd63")]
    public sealed class Trip
    {
        public Guid Id { get; set; }
        [MaxLength(100)] public string Destination { get; set; } = "";
        [MaxLength(200)] public string? Note { get; set; }
        [MaxLength(20)] public string? Outcome { get; set; }
        public bool? IsChecked { get; set; }
        [References(typeof(App.Sdk.Tables.User))] public Guid TravellerId { get; set; }
        public DateTime SentAt { get; set; }
    }

    /// <summary>Who to call about a trip: its Id is its process's. Phone is required.</summary>
    [DataModel("84e77e2e-f9b4-4894-80d6-7b284b13977b")]
    public sealed class Contact
    {
        public Guid Id { get; set; }
        [MaxLength(50)] public string Phone { get; set; } = "";
    }

    // The shared part as the page designer writes it (DataCode.Record): open this process's row - one row per press -, save it.

    /// <summary>This process's Trip row: the row whose Id is the process's Id.</summary>
    public static class TripRecord
    {
        /// <summary>Opens the row: as it was last saved, or a new one while this process has none; a press opens it once.</summary>
        public static Trip Open(IFlowContext context) =>
            Opened.GetValue(context.Data, _ =>
                context.Data.Set<Trip>().Find(context.InstanceId) ?? new Trip { Id = context.InstanceId });

        // The row each press of a button opened (a press has one context.Data), forgotten when the press ends.
        private static readonly ConditionalWeakTable<IProcessData, Trip> Opened = new();

        /// <summary>Saves the row and answers null; a new row with a required column empty is not saved - Save answers why.</summary>
        public static StepResult? Save(IFlowContext context, Trip trip)
        {
            var rows = context.Data.Set<Trip>();
            if (rows.Find(trip.Id) is not null)
            {
                rows.Update(trip); // saved before: updated
                return null;
            }
            // A new row: a required column left empty (0001-01-01, an empty Guid, 0, "") is not saved.
            // Where 0 is a real value, change its line.
            if (string.IsNullOrEmpty(trip.Destination)) return NotSaved("Destination must be filled.");
            if (trip.TravellerId == default) return NotSaved("Traveller must be filled.");
            if (trip.SentAt == default) return NotSaved("Sent at must be filled.");
            rows.Add(trip);
            return null;
        }

        // Why the row is not saved: the person sees this sentence on the page, and nothing is saved.
        private static StepResult NotSaved(string sentence) => StepResult.Reject(sentence);
    }

    /// <summary>This process's Contact row: the row whose Id is the process's Id.</summary>
    public static class ContactRecord
    {
        /// <summary>Opens the row: as it was last saved, or a new one while this process has none; a press opens it once.</summary>
        public static Contact Open(IFlowContext context) =>
            Opened.GetValue(context.Data, _ =>
                context.Data.Set<Contact>().Find(context.InstanceId) ?? new Contact { Id = context.InstanceId });

        // The row each press of a button opened (a press has one context.Data), forgotten when the press ends.
        private static readonly ConditionalWeakTable<IProcessData, Contact> Opened = new();

        /// <summary>Saves the row and answers null; a new row with a required column empty is not saved - Save answers why.</summary>
        public static StepResult? Save(IFlowContext context, Contact contact)
        {
            var rows = context.Data.Set<Contact>();
            if (rows.Find(contact.Id) is not null)
            {
                rows.Update(contact); // saved before: updated
                return null;
            }
            // A new row: a required column left empty (0001-01-01, an empty Guid, 0, "") is not saved.
            // Where 0 is a real value, change its line.
            if (string.IsNullOrEmpty(contact.Phone)) return NotSaved("Phone must be filled.");
            rows.Add(contact);
            return null;
        }

        // Why the row is not saved: the person sees this sentence on the page, and nothing is saved.
        private static StepResult NotSaved(string sentence) => StepResult.Reject(sentence);
    }
}
