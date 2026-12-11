namespace App.Sdk
{
    /// <summary>
    /// A state shown in a list cell (SDK 1.17): a word, its tone and an optional second line, e.g.
    /// new CellState("Waiting for approval", StateTone.Waiting, "Approval · waits for Priya Nair"). A [Command] or a
    /// [DataList] returns it as a row's property; the list draws a pill (its colour is the page's CSS, by the tone), a
    /// download writes its text.
    /// </summary>
    public sealed record CellState(string Text, StateTone Tone, string? Detail = null);

    /// <summary>
    /// What a state means, one of a small fixed set (SDK 1.17). The colour is design, never code: each tone has its own
    /// style in CSS. Values are never renumbered; a new tone is added at the end.
    /// </summary>
    public enum StateTone
    {
        /// <summary>Prices asked or given, nothing ordered yet (a quote).</summary>
        Draft = 0,
        /// <summary>A person must decide before it goes on.</summary>
        Waiting = 1,
        /// <summary>Under way, nothing of it done.</summary>
        Open = 2,
        /// <summary>Under way, some of it done.</summary>
        Part = 3,
        /// <summary>Finished as wanted.</summary>
        Done = 4,
        /// <summary>Ended without effect (rejected, cancelled, expired).</summary>
        Stopped = 5,
        /// <summary>Work is stopped until someone acts.</summary>
        Problem = 6,
        /// <summary>Look soon; nothing is stopped yet.</summary>
        Warning = 7
    }
}
