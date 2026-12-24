using App.Sdk;

namespace App.Processes.StockCount
{
    /// <summary>
    /// "Count" (inventory and trade package) process code, tied to the design by GUID: a count sheet of one warehouse
    /// (EXPERIENCE.md "Count"; a background process, opened from a Warehouses row - every item kept there - or a Stock report
    /// row - one item). Count (the start): the counter writes what is on the shelf (Ready); Book - what the records say now -
    /// and the difference are worked out; a line left empty is not counted; a reason on a line is optional. Approve: someone
    /// other than the counter (the step's list leaves the initiator out) approves - the stock is corrected by the
    /// differences against the sheet's book (StockBook.CountFrom), so what moved between sending and approving stays counted
    /// once - or sends it back for a recount with a reason (required), which becomes the counter's sentence.
    /// Fields/ the choices and the worked-out columns, Saves/ the actions, Commands/ what the page reads beside the fields,
    /// CountSheets the counts as other pages read them (Warehouses, Item history).
    /// </summary>
    [Process("48c99cbc-f5c5-5c90-878d-f375c6f2c6ce")]
    public sealed partial class StockCountProcess : ProcessDefinition<StockCountFormData>
    {
        /// <summary>The Count step (the start) and the Approve step (TemplateWorkflowSteps.Id).</summary>
        public const string CountStep = "a58d351f-690a-52b5-b93c-cfd19aaf7cc6";
        public const string ApproveStep = "85967a59-ea60-5c12-bc21-35b6b83ab197";

        /// <summary>The actions (TemplateWorkflowStepActions.Id): Send (Count), Approve and Send back for recount (Approve).</summary>
        public const string SendAction = "9be8fa7e-3a85-5a18-9af8-b8c245dd81cf";
        public const string ApproveAction = "33ebef62-c00c-5014-b741-5b1d08781e41";
        public const string SendBackAction = "08b2dc06-d7c3-4a20-811b-72f915533986";

        /// <summary>
        /// Approve's "Reject" of the first design (2026-10-29; Send back for recount replaced it): a design action cannot be
        /// removed from use, only deleted while nothing points to it, so a database whose counts took it keeps it and a version
        /// saved there offers it again (db/package-inventory.sql). It ends the count and changes nothing on the shelf.
        /// </summary>
        public const string RejectAction = "253973ee-5ddb-580c-a27a-6bf6bfd9aecc";

        public static readonly Guid CountStepId = Guid.Parse(CountStep);
        public static readonly Guid ApproveStepId = Guid.Parse(ApproveStep);
        public static readonly Guid ApproveActionId = Guid.Parse(ApproveAction);
        public static readonly Guid SendBackActionId = Guid.Parse(SendBackAction);
    }
}
