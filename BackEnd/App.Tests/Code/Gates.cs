using App.Sdk;

namespace App.Tests.Code.Gates
{
    /// <summary>
    /// The tests' process whose paths decide by their conditions (BackEnd/CLAUDE.md "A step's life cycle", 2026-12-01): an
    /// action whose paths' conditions all fail ends its branch, as an action without a path does; a path back to its own
    /// step opens that step again. Its design is made once per test API with these Ids (CodedDesigns.GatesAsync):
    /// Start ("Send") -> Review (the initiator): "Again" leads back to Review while Review was not reached by "Again",
    /// "Done" leads to Archive never, "Later" leads to Archive always; Archive ("Close").
    /// </summary>
    [Process(GatesProcess.Id)]
    public sealed class GatesProcess : ProcessDefinition<GatesForm>
    {
        public const string Id = "21dff26d-f7cd-49e8-951a-f18586197cc2";
        /// <summary>Review --Again--> Review.</summary>
        public const string AgainPathId = "f8d5b78e-1ebc-400b-9beb-32982360d7fd";
        /// <summary>Review --Done--> Archive.</summary>
        public const string ClosedPathId = "39247ca5-e3d1-4d3e-9232-32ee21d9866d";

        /// <summary>Round once more only the first time: a Review reached by "Again" does not go round again.</summary>
        [Transition(AgainPathId)]
        public bool OnceMore(TransitionRequest<GatesForm> request) => request.Context.ArrivedBy?.ActionName != "Again";

        /// <summary>Never followed.</summary>
        [Transition(ClosedPathId)]
        public bool Closed(TransitionRequest<GatesForm> request) => false;
    }

    public sealed class GatesForm
    {
    }
}
