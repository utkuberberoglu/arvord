using App.Sdk;
using App.Tests.Code.Shared;

namespace App.Tests.Code.Hooks
{
    /// <summary>
    /// The tests' process with code for what the trade package needs from the product (SDK 1.17): a [Cancelled] handler, read
    /// only commands, the steps processes wait on, a state in a list cell and a start button. Its design is made once per
    /// test API with this Id (CodedDesigns.HooksAsync): Start ("Send") -> Review (the reviewer: "Approve").
    /// </summary>
    [Process(HooksProcess.Id)]
    [StartButton(typeof(TargetProcess), "New target", Fill = "Title=Subject")]
    public sealed class HooksProcess : ProcessDefinition<HooksForm>
    {
        public const string Id = "b49fae6d-2885-473a-9bf2-03ff35060712";
        public const string SubjectId = "4d0aeb97-391b-4bfb-873f-8c2e48bd6d6a";

        /// <summary>A note per instance, read by the tests ("cancelled ...", "touched ...").</summary>
        public static string Mark(Guid instanceId) => instanceId.ToString("N");

        // Writes a note, then lets the cancel go on - except for a process started by someone named "Refuser".
        [Cancelled]
        public ActionResult OnCancel(CancelRequest<HooksForm> request)
        {
            request.Context.Data.Set<SharedNote>().Add(new SharedNote
            {
                Text = $"cancelled {Mark(request.Context.InstanceId)} {(request.WithParent ? "with parent" : "itself")} by {request.Context.Actor.Id:N}"
            });
            return request.Context.Initiator.Name.StartsWith("Refuser", StringComparison.Ordinal)
                ? ActionResult.Reject("Return the parts first.")
                : ActionResult.Continue();
        }

        // The notes of one process (args: instance - its Id).
        [Command("notes", ReadOnly = true)]
        public object Notes(CommandRequest<HooksForm> request)
        {
            var mark = Mark(request.Arg<Guid>("instance"));
            return request.Context.Data.Query<SharedNote>().Where(n => n.Text.Contains(mark)).Select(n => n.Text).ToList();
        }

        // Writes a note: an ordinary command, for whoever can act now.
        [Command("touch")]
        public object Touch(CommandRequest<HooksForm> request)
        {
            request.Context.Data.Set<SharedNote>().Add(new SharedNote { Text = $"touched {Mark(request.Arg<Guid>("instance"))}" });
            return "touched";
        }

        // Read only, yet tries to write.
        [Command("sneak", ReadOnly = true)]
        public object Sneak(CommandRequest<HooksForm> request)
        {
            request.Context.Data.Set<SharedNote>().Add(new SharedNote { Text = $"sneaked {Mark(request.Arg<Guid>("instance"))}" });
            return "sneaked";
        }

        // The steps these processes wait on (args: instances - their Ids, comma separated).
        [Command("waiting", ReadOnly = true)]
        public object Waiting(CommandRequest<HooksForm> request) =>
            request.Context.WaitingSteps((request.Arg<string>("instances") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries).Select(Guid.Parse))
                .Select(w => new WaitingRow(w.InstanceId, w.RunStepId, w.StepName, w.People.Select(p => p.Id).ToList(), w.Problem))
                .ToList();

        // A list's rows with states in their cells.
        [Command("states", ReadOnly = true)]
        public object States(CommandRequest<HooksForm> request) => new[]
        {
            new
            {
                Name = "Order 1",
                Where = new CellState("Waiting for approval", StateTone.Waiting, "Approval - waits for Priya Nair"),
                Last = new CellState("Received", StateTone.Done)
            }
        };
    }

    /// <summary>A step a process waits on, as the "waiting" command answers it.</summary>
    public sealed record WaitingRow(Guid InstanceId, Guid RunStepId, string StepName, List<Guid> People, string? Problem);

    public sealed class HooksForm
    {
        [Field(HooksProcess.SubjectId)] public string? Subject { get; set; }
    }

    /// <summary>The process HooksProcess's start button starts; only its starter may start it (CodedDesigns.HooksAsync).</summary>
    [Process(TargetProcess.Id)]
    public sealed class TargetProcess : ProcessDefinition<TargetForm>
    {
        public const string Id = "c6982b16-c8e2-44ce-9571-fc6c7a927463";
        public const string TitleId = "83f620d6-894b-443a-918b-626552d95d78";
    }

    public sealed class TargetForm
    {
        [Field(TargetProcess.TitleId)] public string? Title { get; set; }
    }
}
