using App.Application.Features.Designer;
using App.Application.Features.Engine;
using App.Application.Features.PageDesigner;
using App.Application.Features.TemplateWorkflowStepActions.Create;
using App.Application.Features.TemplateWorkflowSteps.Create;
using App.Application.Features.TemplateWorkflowTransitions.Create;
using App.Domain.Entities;
using App.Repositories;
using App.Testing;
using App.Tests.Code.Arrivals;
using App.Tests.Code.Crews;
using App.Tests.Code.Decisions;
using App.Tests.Code.Gates;
using App.Tests.Code.Hooks;
using App.Tests.Code.Leaves;
using App.Tests.Code.Lines;
using App.Tests.Code.RowReports;
using App.Tests.Code.Signoffs;
using App.Tests.Code.Trips;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using System.Collections.Concurrent;
using System.Text.Json;

namespace App.Tests.Code
{
    /// <summary>The Hooks process's design and its people: who acts on its Review, and who alone may start the Target process.</summary>
    public sealed record HooksSetup(ProcessDesign Process, Person Reviewer, ProcessDesign Target, Person Starter);

    /// <summary>The Items report and the Item history report its rows open (a background report: opened only from a row).</summary>
    public sealed record RowReportsSetup(ProcessDesign Items, ProcessDesign History);

    /// <summary>The Signoffs process's design and the person who acts on its Check.</summary>
    public sealed record SignoffsSetup(ProcessDesign Process, Person Approver);

    /// <summary>The process that changes a record of the shared AbsenceKind table, and the one that picks from it in a Dropdown.</summary>
    public sealed record KindsSetup(ProcessDesign Edit, ProcessDesign Use);

    /// <summary>The list of AbsenceKind records with a row button and a start button, the process they start, and who alone may start it.</summary>
    public sealed record KindListsSetup(ProcessDesign List, ProcessDesign Card, Person Starter);

    /// <summary>
    /// The designs the tests' own process code is bound to, made once per test API (their Ids are the code's): the tests
    /// share them and make their own processes on them.
    /// </summary>
    public static class CodedDesigns
    {
        private static readonly ConcurrentDictionary<ApiHost, Lazy<Task<HooksSetup>>> HooksMade = new();
        private static readonly ConcurrentDictionary<ApiHost, Lazy<Task<ProcessDesign>>> LinesMade = new();
        private static readonly ConcurrentDictionary<ApiHost, Lazy<Task<RowReportsSetup>>> RowReportsMade = new();
        private static readonly ConcurrentDictionary<ApiHost, Lazy<Task<ProcessDesign>>> ArrivalsMade = new();
        private static readonly ConcurrentDictionary<ApiHost, Lazy<Task<ProcessDesign>>> LeavesMade = new();
        private static readonly ConcurrentDictionary<ApiHost, Lazy<Task<ProcessDesign>>> DecisionsMade = new();
        private static readonly ConcurrentDictionary<ApiHost, Lazy<Task<ProcessDesign>>> GatesMade = new();
        private static readonly ConcurrentDictionary<ApiHost, Lazy<Task<ProcessDesign>>> TripsMade = new();
        private static readonly ConcurrentDictionary<ApiHost, Lazy<Task<ProcessDesign>>> CrewsMade = new();
        private static readonly ConcurrentDictionary<ApiHost, Lazy<Task<SignoffsSetup>>> SignoffsMade = new();
        private static readonly ConcurrentDictionary<ApiHost, Lazy<Task<KindsSetup>>> KindsMade = new();
        private static readonly ConcurrentDictionary<ApiHost, Lazy<Task<KindListsSetup>>> KindListsMade = new();
        private static readonly ConcurrentDictionary<ApiHost, Lazy<Task<ProcessDesign>>> OtherTablesMade = new();

        /// <summary>
        /// Kind card: Start ("Save") with the fields Kind (a Dropdown), Name and Days, only its starter may start it; Kind list: a report open
        /// to everyone. Both live.
        /// </summary>
        public static Task<KindListsSetup> KindListsAsync(ApiHost host) =>
            KindListsMade.GetOrAdd(host, h => new Lazy<Task<KindListsSetup>>(() => MakeKindListsAsync(h))).Value;

        private static async Task<KindListsSetup> MakeKindListsAsync(ApiHost host)
        {
            var admin = await host.Admin();
            var starter = await host.NewPersonAsync(null, "Starter");
            var card = await (await ProcessDesign.CreateWithIdAsync(admin, Guid.Parse(KindLists.KindCardProcess.Id), "Kind card")).AddActionAsync("Start", "Save");
            await card.AddFieldWithIdAsync(host, Guid.Parse(KindLists.KindCardProcess.KindId), "Kind", "Kind", FieldDataTypes.Reference);
            await card.AddFieldWithIdAsync(host, Guid.Parse(KindLists.KindCardProcess.NameId), "Name", "Name", FieldDataTypes.Text);
            await card.AddFieldWithIdAsync(host, Guid.Parse(KindLists.KindCardProcess.DaysId), "Days", "Days", FieldDataTypes.Number);
            await card.AssignAsync("Start", Who.Person(starter.Id));
            await card.GoLiveAsync();
            var list = await ProcessDesign.CreateWithIdAsync(admin, Guid.Parse(KindLists.KindListReport.Id), "Kind list");
            await KindAsync(host, list, isReport: true, isBackground: false);
            await list.GoLiveAsync();
            return new KindListsSetup(await list.ReloadAsync(), await card.ReloadAsync(), starter);
        }

        /// <summary>
        /// Other tables: Start ("Send", no path) with the code's Start Id, the fields Kind (a Dropdown of the Leaves process's LeaveKind)
        /// and Name editable on it; live. The Leaves design is made too (its commands put the kinds in).
        /// </summary>
        public static Task<ProcessDesign> OtherTablesAsync(ApiHost host) =>
            OtherTablesMade.GetOrAdd(host, h => new Lazy<Task<ProcessDesign>>(() => MakeOtherTablesAsync(h))).Value;

        private static async Task<ProcessDesign> MakeOtherTablesAsync(ApiHost host)
        {
            await LeavesAsync(host);
            var admin = await host.Admin();
            var other = await (await ProcessDesign.CreateWithIdAsync(admin, Guid.Parse(OtherTables.OtherTablesProcess.Id), "Other tables",
                Guid.Parse(OtherTables.OtherTablesProcess.StartId))).AddActionAsync("Start", "Send");
            await other.AddFieldWithIdAsync(host, Guid.Parse(OtherTables.OtherTablesProcess.KindId), "Kind", "Kind", FieldDataTypes.Reference);
            await other.AddFieldWithIdAsync(host, Guid.Parse(OtherTables.OtherTablesProcess.NameId), "Name", "Name", FieldDataTypes.Text);
            await other.GoLiveAsync();
            return other;
        }

        /// <summary>
        /// Kind edit: Start ("Send", no path) with the code's Start Id, the fields Kind (a Dropdown), Name, Days and Removed editable
        /// on it; Kind use: Start ("Send"), its Dropdown Kind. Both live.
        /// </summary>
        public static Task<KindsSetup> KindsAsync(ApiHost host) =>
            KindsMade.GetOrAdd(host, h => new Lazy<Task<KindsSetup>>(() => MakeKindsAsync(h))).Value;

        private static async Task<KindsSetup> MakeKindsAsync(ApiHost host)
        {
            var admin = await host.Admin();
            var edit = await (await ProcessDesign.CreateWithIdAsync(admin, Guid.Parse(Kinds.KindEditProcess.Id), "Kind edit", Guid.Parse(Kinds.KindEditProcess.StartId)))
                .AddActionAsync("Start", "Send");
            await edit.AddFieldWithIdAsync(host, Guid.Parse(Kinds.KindEditProcess.KindId), "Kind", "Kind", FieldDataTypes.Reference);
            await edit.AddFieldWithIdAsync(host, Guid.Parse(Kinds.KindEditProcess.NameId), "Name", "Name", FieldDataTypes.Text);
            await edit.AddFieldWithIdAsync(host, Guid.Parse(Kinds.KindEditProcess.DaysId), "Days", "Days", FieldDataTypes.Number);
            await edit.AddFieldWithIdAsync(host, Guid.Parse(Kinds.KindEditProcess.RemovedId), "Removed", "Removed", FieldDataTypes.Bool);
            await edit.GoLiveAsync();
            var use = await (await ProcessDesign.CreateWithIdAsync(admin, Guid.Parse(Kinds.KindUseProcess.Id), "Kind use")).AddActionAsync("Start", "Send");
            await use.AddFieldWithIdAsync(host, Guid.Parse(Kinds.KindUseProcess.KindId), "Kind", "Kind", FieldDataTypes.Reference);
            await use.GoLiveAsync();
            return new KindsSetup(edit, use);
        }

        /// <summary>Hooks: Start ("Send") -> Review (the reviewer: "Approve"), live; Target: only the starter may start it ("Create"), live.</summary>
        public static Task<HooksSetup> HooksAsync(ApiHost host) =>
            HooksMade.GetOrAdd(host, h => new Lazy<Task<HooksSetup>>(() => MakeHooksAsync(h))).Value;

        /// <summary>Lines: Start ("Send") -> Check (the initiator: "Done"); the table Lines (item code, name, quantity, total, supplier), live.</summary>
        public static Task<ProcessDesign> LinesAsync(ApiHost host) =>
            LinesMade.GetOrAdd(host, h => new Lazy<Task<ProcessDesign>>(() => MakeLinesAsync(h))).Value;

        /// <summary>Items: a report, open to everyone, live; Item history: a report and a background process, its field Code, live.</summary>
        public static Task<RowReportsSetup> RowReportsAsync(ApiHost host) =>
            RowReportsMade.GetOrAdd(host, h => new Lazy<Task<RowReportsSetup>>(() => MakeRowReportsAsync(h))).Value;

        /// <summary>Arrivals: Start ("Send") -> Check (the initiator: "Done"); Note (editable on Check) and Came by, live.</summary>
        public static Task<ProcessDesign> ArrivalsAsync(ApiHost host) =>
            ArrivalsMade.GetOrAdd(host, h => new Lazy<Task<ProcessDesign>>(() => MakeArrivalsAsync(h))).Value;

        /// <summary>Leaves: Start ("Send"), live; its code's commands write and read its models through navigations.</summary>
        public static Task<ProcessDesign> LeavesAsync(ApiHost host) =>
            LeavesMade.GetOrAdd(host, h => new Lazy<Task<ProcessDesign>>(() => MakeLeavesAsync(h))).Value;

        private static async Task<ProcessDesign> MakeLeavesAsync(ApiHost host)
        {
            var admin = await host.Admin();
            var leaves = await (await ProcessDesign.CreateWithIdAsync(admin, Guid.Parse(LeavesProcess.Id), "Leaves")).AddActionAsync("Start", "Send");
            await leaves.GoLiveAsync();
            return leaves;
        }

        /// <summary>
        /// Decisions: Start ("Send") -> Check ("Done") -> Review ("Done") -> Archive ("Close"), each step the initiator's, on
        /// design; its tables Decision (holds its process) and Remark (does not).
        /// </summary>
        public static Task<ProcessDesign> DecisionsAsync(ApiHost host) =>
            DecisionsMade.GetOrAdd(host, h => new Lazy<Task<ProcessDesign>>(() => MakeDecisionsAsync(h))).Value;

        private static async Task<ProcessDesign> MakeDecisionsAsync(ApiHost host)
        {
            var admin = await host.Admin();
            var decisions = await (await ProcessDesign.CreateWithIdAsync(admin, Guid.Parse(DecisionsProcess.Id), "Decisions")).AddActionAsync("Start", "Send");
            await decisions.AddPathToNewStepAsync("Start", "Send", "Check", Who.Initiator);
            await decisions.AddActionAsync("Check", "Done");
            await decisions.AddPathToNewStepAsync("Check", "Done", "Review", Who.Initiator);
            await decisions.AddActionAsync("Review", "Done");
            await decisions.AddPathToNewStepAsync("Review", "Done", "Archive", Who.Initiator);
            return await decisions.AddActionAsync("Archive", "Close");
        }

        /// <summary>
        /// Trips: Start ("Send"; "Close", which has no path) -> Check (the initiator: "Done"), with the code's Ids for the steps and
        /// the actions its code names; the fields Destination and Note editable on both steps, Phone on Start; live.
        /// </summary>
        public static Task<ProcessDesign> TripsAsync(ApiHost host) =>
            TripsMade.GetOrAdd(host, h => new Lazy<Task<ProcessDesign>>(() => MakeTripsAsync(h))).Value;

        private static async Task<ProcessDesign> MakeTripsAsync(ApiHost host)
        {
            var admin = await host.Admin();
            var now = DateTime.UtcNow;
            var (start, check) = (Guid.Parse(TripsProcess.StartId), Guid.Parse(TripsProcess.CheckId));
            var send = Guid.Parse(TripsProcess.SendId);
            // The steps and actions the code is bound to, with its Ids (the designer gives each an Id of its own).
            var trips = await ProcessDesign.CreateWithIdAsync(admin, Guid.Parse(TripsProcess.Id), "Trips", start);
            (await admin.Api.Post<JsonElement>("api/TemplateWorkflowStepActions", new CreateTemplateWorkflowStepActionRequest(send, start, "Send", 1, now))).Ok();
            (await admin.Api.Post<JsonElement>("api/TemplateWorkflowStepActions",
                new CreateTemplateWorkflowStepActionRequest(Guid.Parse(TripsProcess.CloseId), start, "Close", 2, now))).Ok();
            (await admin.Api.Post<JsonElement>("api/TemplateWorkflowSteps",
                new CreateTemplateWorkflowStepRequest(check, trips.Id, "Check", WorkflowStepTypes.Task, 1, now))).Ok();
            (await admin.Api.Post<JsonElement>("api/TemplateWorkflowStepActions",
                new CreateTemplateWorkflowStepActionRequest(Guid.Parse(TripsProcess.DoneId), check, "Done", 1, now))).Ok();
            (await admin.Api.Post<JsonElement>("api/TemplateWorkflowTransitions",
                new CreateTemplateWorkflowTransitionRequest(Guid.NewGuid(), start, check, now, send))).Ok();
            await trips.ReloadAsync();
            await trips.AssignAsync("Check", Who.Initiator);
            var destination = Guid.Parse(TripsProcess.DestinationId);
            var note = Guid.Parse(TripsProcess.NoteId);
            await trips.AddFieldWithIdAsync(host, destination, "Destination", "Destination", FieldDataTypes.Text);
            await trips.AddFieldWithIdAsync(host, Guid.Parse(TripsProcess.PhoneId), "Phone", "Phone", FieldDataTypes.Text);
            await trips.AddFieldWithIdAsync(host, note, "Note", "Note", FieldDataTypes.Text);
            // A new field is read-only on a task: Destination and Note are typed on Check too (the page designer's step mode).
            (await admin.Api.Put<PageDesignDto>($"api/PageDesign/{trips.Id}/Modes", new SetModesRequest([
                new FieldModeChange(check, destination, FieldModes.Editable),
                new FieldModeChange(check, note, FieldModes.Editable)]))).Ok();
            await trips.GoLiveAsync();
            return trips;
        }

        /// <summary>
        /// Crews: Start ("Send") -> Check (the initiator: "Done", "Approve"), with the code's Ids; the grid Members (Name, Days)
        /// editable on both steps; live.
        /// </summary>
        public static Task<ProcessDesign> CrewsAsync(ApiHost host) =>
            CrewsMade.GetOrAdd(host, h => new Lazy<Task<ProcessDesign>>(() => MakeCrewsAsync(h))).Value;

        private static async Task<ProcessDesign> MakeCrewsAsync(ApiHost host)
        {
            var admin = await host.Admin();
            var now = DateTime.UtcNow;
            var (start, check) = (Guid.Parse(CrewsProcess.StartId), Guid.Parse(CrewsProcess.CheckId));
            var send = Guid.Parse(CrewsProcess.SendId);
            // The steps and actions the code is bound to, with its Ids.
            var crews = await ProcessDesign.CreateWithIdAsync(admin, Guid.Parse(CrewsProcess.Id), "Crews", start);
            (await admin.Api.Post<JsonElement>("api/TemplateWorkflowStepActions", new CreateTemplateWorkflowStepActionRequest(send, start, "Send", 1, now))).Ok();
            (await admin.Api.Post<JsonElement>("api/TemplateWorkflowSteps",
                new CreateTemplateWorkflowStepRequest(check, crews.Id, "Check", WorkflowStepTypes.Task, 1, now))).Ok();
            (await admin.Api.Post<JsonElement>("api/TemplateWorkflowStepActions",
                new CreateTemplateWorkflowStepActionRequest(Guid.Parse(CrewsProcess.DoneId), check, "Done", 1, now))).Ok();
            (await admin.Api.Post<JsonElement>("api/TemplateWorkflowStepActions",
                new CreateTemplateWorkflowStepActionRequest(Guid.Parse(CrewsProcess.ApproveId), check, "Approve", 2, now))).Ok();
            (await admin.Api.Post<JsonElement>("api/TemplateWorkflowTransitions",
                new CreateTemplateWorkflowTransitionRequest(Guid.NewGuid(), start, check, now, send))).Ok();
            await crews.ReloadAsync();
            await crews.AssignAsync("Check", Who.Initiator);
            var members = Guid.Parse(CrewsProcess.MembersId);
            await crews.AddFieldWithIdAsync(host, members, "Members", "Members", FieldDataTypes.Table);
            await crews.AddFieldWithIdAsync(host, Guid.Parse(CrewsProcess.NameId), "Name", "Name", FieldDataTypes.Text, members);
            await crews.AddFieldWithIdAsync(host, Guid.Parse(CrewsProcess.DaysId), "Days", "Days", FieldDataTypes.Number, members);
            // A new field is read-only on a task: the grid is typed on Check too (the page designer's step mode).
            (await admin.Api.Put<PageDesignDto>($"api/PageDesign/{crews.Id}/Modes", new SetModesRequest([new FieldModeChange(check, members, FieldModes.Editable)]))).Ok();
            await crews.GoLiveAsync();
            return crews;
        }

        /// <summary>
        /// Signoffs: Start ("Send") -> Check (the approver: "Approve"; its timer takes "Approve" after a minute), with the code's
        /// Ids; the person pieces Started by and Acting person read-only on both steps, as the page designer makes them; live.
        /// </summary>
        public static Task<SignoffsSetup> SignoffsAsync(ApiHost host) =>
            SignoffsMade.GetOrAdd(host, h => new Lazy<Task<SignoffsSetup>>(() => MakeSignoffsAsync(h))).Value;

        private static async Task<SignoffsSetup> MakeSignoffsAsync(ApiHost host)
        {
            var admin = await host.Admin();
            var approver = await host.NewPersonAsync(null, "Approver");
            var now = DateTime.UtcNow;
            var (start, check) = (Guid.Parse(SignoffsProcess.StartId), Guid.Parse(SignoffsProcess.CheckId));
            var (send, approve) = (Guid.Parse(SignoffsProcess.SendId), Guid.Parse(SignoffsProcess.ApproveId));
            var signoffs = await ProcessDesign.CreateWithIdAsync(admin, Guid.Parse(SignoffsProcess.Id), "Signoffs", start);
            (await admin.Api.Post<JsonElement>("api/TemplateWorkflowStepActions", new CreateTemplateWorkflowStepActionRequest(send, start, "Send", 1, now))).Ok();
            (await admin.Api.Post<JsonElement>("api/TemplateWorkflowSteps",
                new CreateTemplateWorkflowStepRequest(check, signoffs.Id, "Check", WorkflowStepTypes.Task, 1, now))).Ok();
            (await admin.Api.Post<JsonElement>("api/TemplateWorkflowStepActions", new CreateTemplateWorkflowStepActionRequest(approve, check, "Approve", 1, now))).Ok();
            (await admin.Api.Post<JsonElement>("api/TemplateWorkflowTransitions",
                new CreateTemplateWorkflowTransitionRequest(Guid.NewGuid(), start, check, now, send))).Ok();
            await signoffs.ReloadAsync();
            // The approver acts on Check; after a minute its timer takes "Approve" (the tests take it when they make it due).
            (await admin.Api.Put<DesignDto>($"api/Design/Steps/{check}",
                new SaveStepRequest("Check", [Who.Person(approver.Id)], TimerMinutes: 1, TimerActionId: approve))).Ok();
            var pieces = new[] { Guid.Parse(SignoffsProcess.StartedById), Guid.Parse(SignoffsProcess.ActingPersonId) };
            await signoffs.AddFieldWithIdAsync(host, pieces[0], "StartedBy", "Started by", FieldDataTypes.Reference);
            await signoffs.AddFieldWithIdAsync(host, pieces[1], "ActingPerson", "Acting person", FieldDataTypes.Reference);
            // A person piece is read-only on every step (the page designer makes it so): a new field is editable on Start.
            (await admin.Api.Put<PageDesignDto>($"api/PageDesign/{signoffs.Id}/Modes",
                new SetModesRequest([.. pieces.Select(p => new FieldModeChange(start, p, FieldModes.ReadOnly))]))).Ok();
            await signoffs.GoLiveAsync();
            return new SignoffsSetup(signoffs, approver);
        }

        /// <summary>
        /// Gates: Start ("Send") -> Review (the initiator): "Again" back to Review and "Done" to Archive, each by a path of
        /// the code's Id with its condition, "Later" to Archive; Archive (the initiator: "Close"), live.
        /// </summary>
        public static Task<ProcessDesign> GatesAsync(ApiHost host) =>
            GatesMade.GetOrAdd(host, h => new Lazy<Task<ProcessDesign>>(() => MakeGatesAsync(h))).Value;

        private static async Task<ProcessDesign> MakeGatesAsync(ApiHost host)
        {
            var admin = await host.Admin();
            var gates = await (await ProcessDesign.CreateWithIdAsync(admin, Guid.Parse(GatesProcess.Id), "Gates")).AddActionAsync("Start", "Send");
            await gates.AddPathToNewStepAsync("Start", "Send", "Review", Who.Initiator);
            await gates.AddActionAsync("Review", "Again");
            await gates.AddActionAsync("Review", "Done");
            await gates.AddActionAsync("Review", "Later");
            await gates.AddPathToNewStepAsync("Review", "Later", "Archive", Who.Initiator);
            await gates.AddActionAsync("Archive", "Close");
            // The paths the code's conditions are bound to, with the code's Ids (the designer gives a path an Id of its own).
            var review = gates.Step("Review").TemplateStepId;
            foreach (var (id, action, to) in new[] { (GatesProcess.AgainPathId, "Again", review), (GatesProcess.ClosedPathId, "Done", gates.Step("Archive").TemplateStepId) })
                (await admin.Api.Post<JsonElement>("api/TemplateWorkflowTransitions",
                    new CreateTemplateWorkflowTransitionRequest(Guid.Parse(id), review, to, DateTime.UtcNow, gates.Action("Review", action).ActionId))).Ok();
            await gates.ReloadAsync();
            await gates.GoLiveAsync();
            return gates;
        }

        private static async Task<HooksSetup> MakeHooksAsync(ApiHost host)
        {
            var admin = await host.Admin();
            var reviewer = await host.NewPersonAsync(null, "Reviewer");
            var starter = await host.NewPersonAsync(null, "Starter");

            var target = await (await ProcessDesign.CreateWithIdAsync(admin, Guid.Parse(TargetProcess.Id), "Target")).AddActionAsync("Start", "Create");
            await target.AssignAsync("Start", Who.Person(starter.Id));
            await target.GoLiveAsync();

            var hooks = await (await ProcessDesign.CreateWithIdAsync(admin, Guid.Parse(HooksProcess.Id), "Hooks")).AddActionAsync("Start", "Send");
            await hooks.AddPathToNewStepAsync("Start", "Send", "Review", Who.Person(reviewer.Id));
            await hooks.AddActionAsync("Review", "Approve");
            await hooks.GoLiveAsync();
            return new HooksSetup(hooks, reviewer, target, starter);
        }

        private static async Task<ProcessDesign> MakeLinesAsync(ApiHost host)
        {
            var admin = await host.Admin();
            var lines = await (await ProcessDesign.CreateWithIdAsync(admin, Guid.Parse(LinesProcess.Id), "Lines")).AddActionAsync("Start", "Send");
            await lines.AddPathToNewStepAsync("Start", "Send", "Check", Who.Initiator);
            await lines.AddActionAsync("Check", "Done");
            var table = Guid.Parse(LinesProcess.LinesId);
            await lines.AddFieldWithIdAsync(host, table, "Lines", "Lines", FieldDataTypes.Table);
            await lines.AddFieldWithIdAsync(host, Guid.Parse(LinesProcess.ItemCodeId), "ItemCode", "Item code", FieldDataTypes.Text, table);
            await lines.AddFieldWithIdAsync(host, Guid.Parse(LinesProcess.ItemNameId), "ItemName", "Item name", FieldDataTypes.Text, table);
            await lines.AddFieldWithIdAsync(host, Guid.Parse(LinesProcess.QuantityId), "Quantity", "Quantity", FieldDataTypes.Decimal, table);
            await lines.AddFieldWithIdAsync(host, Guid.Parse(LinesProcess.TotalId), "Total", "Total", FieldDataTypes.Decimal, table);
            await lines.AddFieldWithIdAsync(host, Guid.Parse(LinesProcess.SupplierId), "Supplier", "Supplier", FieldDataTypes.Reference, table);
            await lines.GoLiveAsync();
            return lines;
        }

        private static async Task<ProcessDesign> MakeArrivalsAsync(ApiHost host)
        {
            var admin = await host.Admin();
            var arrivals = await (await ProcessDesign.CreateWithIdAsync(admin, Guid.Parse(ArrivalsProcess.Id), "Arrivals")).AddActionAsync("Start", "Send");
            await arrivals.AddPathToNewStepAsync("Start", "Send", "Check", Who.Initiator);
            await arrivals.AddActionAsync("Check", "Done");
            var note = Guid.Parse(ArrivalsProcess.NoteId);
            await arrivals.AddFieldWithIdAsync(host, note, "Note", "Note", FieldDataTypes.Text);
            await arrivals.AddFieldWithIdAsync(host, Guid.Parse(ArrivalsProcess.CameById), "CameBy", "Came by", FieldDataTypes.Text);
            // A new field is read-only on a task: Note is typed on Check (the page designer's step mode).
            (await admin.Api.Put<PageDesignDto>($"api/PageDesign/{arrivals.Id}/Modes",
                new SetModesRequest([new FieldModeChange(arrivals.Step("Check").TemplateStepId, note, FieldModes.Editable)]))).Ok();
            await arrivals.GoLiveAsync();
            return arrivals;
        }

        private static async Task<RowReportsSetup> MakeRowReportsAsync(ApiHost host)
        {
            var admin = await host.Admin();
            var history = await ProcessDesign.CreateWithIdAsync(admin, Guid.Parse(ItemHistoryReport.Id), "Item history");
            await KindAsync(host, history, isReport: true, isBackground: true);
            await history.AddFieldWithIdAsync(host, Guid.Parse(ItemHistoryReport.CodeId), "Code", "Code", FieldDataTypes.Text);
            await history.GoLiveAsync();

            var items = await ProcessDesign.CreateWithIdAsync(admin, Guid.Parse(ItemsReport.Id), "Items");
            await KindAsync(host, items, isReport: true, isBackground: false);
            await items.GoLiveAsync();
            return new RowReportsSetup(await items.ReloadAsync(), await history.ReloadAsync());
        }

        // A process's kind is chosen when it is made (Design -> New process); the design tables' endpoint that gives a process
        // the Id its code names has no kind, so it is written here, before the process's first version.
        private static async Task KindAsync(ApiHost host, ProcessDesign process, bool isReport, bool isBackground)
        {
            using var scope = host.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var row = await db.Set<TemplateWorkflow>().SingleAsync(t => t.Id == process.Id);
            row.Isreport = isReport;
            row.Isbackground = isBackground;
            await db.SaveChangesAsync();
        }
    }
}
