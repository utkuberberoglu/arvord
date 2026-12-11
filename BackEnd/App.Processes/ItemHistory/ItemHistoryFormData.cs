using App.Sdk;

namespace App.Processes.ItemHistory
{
    /// <summary>
    /// The "Item history" process data (WorkflowInstances.FormData), typed: what request.Form gives the process code. Yours to
    /// edit (helpers, computed values). The fields are in the block below, written by the page designer.
    /// </summary>
    public sealed partial class ItemHistoryFormData
    {
        // bpm:form-fields begin - rewritten by the page designer when the fields change; your own members go outside this block
        /// <summary>"Item" (Text).</summary>
        [Field("1c3f1923-43c7-49a7-af83-53dc3f8bb321")]
        public string? Item { get; set; }

        /// <summary>"Period" (Text).</summary>
        [Field("0d383288-45c0-468a-8e5b-3ad5dc910919")]
        public string? Period { get; set; }

        /// <summary>"From" (Date).</summary>
        [Field("397e205e-9c7a-4b14-8718-21bd8cd6de70")]
        public DateTime? From { get; set; }

        /// <summary>"To" (Date).</summary>
        [Field("1f034f03-7654-4152-9702-f2ba66915623")]
        public DateTime? To { get; set; }

        /// <summary>"Show" (Text).</summary>
        [Field("acfcf1ed-03a1-4ceb-98b0-460234e3d3bd")]
        public string? Show { get; set; }
        // bpm:form-fields end
    }
}
