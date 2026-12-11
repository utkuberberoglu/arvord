using App.Sdk;
using System.ComponentModel.DataAnnotations.Schema;

namespace App.Tests.Code.Leaves
{
    /// <summary>
    /// The tests' process whose data models relate as in Entity Framework (SDK 1.17, user decision 2026-11-27): an absence
    /// points to its kind through a navigation, a kind lists its absences. Its commands write and read through the
    /// navigations. Its design is made once per test API with this Id (CodedDesigns.LeavesAsync): Start ("Send").
    /// </summary>
    [Process(LeavesProcess.Id)]
    public sealed class LeavesProcess : ProcessDefinition<LeavesForm>
    {
        public const string Id = "7cfdc7ae-bd86-4d9d-897a-9bc5c043a881";

        // A kind and one absence of it, written through the navigations (args: kind, who, reason; how: "known" - the kind is
        // added first and the absence points to it, "new" - the kind comes with the absence, "list" - the absence comes in
        // the kind's list). Answers the kind's Id as the absence holds it.
        [Command("add")]
        public object Add(CommandRequest<LeavesForm> request)
        {
            var data = request.Context.Data;
            var name = request.Arg<string>("kind")!;
            var absence = new Absence { Who = request.Arg<string>("who")!, Reason = request.Arg<string>("reason") == "Illness" ? Reason.Illness : Reason.Rest, ById = request.Context.Actor.Id };
            switch (request.Arg<string>("how"))
            {
                case "known":
                    absence.Kind = data.Set<LeaveKind>().Add(new LeaveKind { Name = name });
                    data.Set<Absence>().Add(absence);
                    break;
                case "new":
                    absence.Kind = new LeaveKind { Name = name };
                    data.Set<Absence>().Add(absence);
                    break;
                default:
                    data.Set<LeaveKind>().Add(new LeaveKind { Name = name, Absences = [absence] });
                    break;
            }
            return absence.KindId;
        }

        // What the navigations read of one kind (args: kind).
        [Command("read", ReadOnly = true)]
        public object Read(CommandRequest<LeavesForm> request)
        {
            var data = request.Context.Data;
            var name = request.Arg<string>("kind")!;
            var kind = data.Query<LeaveKind>().Include("Absences").SingleOrDefault(k => k.Name == name);
            var first = kind is null ? null : data.Query<Absence>().FirstOrDefault(a => a.KindId == kind.Id);
            return new KindRead(
                data.Query<LeaveKind>().Count(k => k.Name == name),
                data.Query<Absence>().Where(a => a.Kind.Name == name).OrderBy(a => a.Who).Select(a => a.Who).ToList(),
                data.Query<Absence>().Include(a => a.Kind).Where(a => a.Kind.Name == name).ToList().Select(a => a.Kind.Name).Distinct().ToList(),
                kind?.Absences.Select(a => a.Who).OrderBy(w => w).ToList() ?? [],
                data.Query<Absence>().Where(a => a.Kind.Name == name && a.Reason == Reason.Illness).Select(a => a.Who).ToList(),
                first is not null && first.Kind is null);
        }

        // A list as the page designer writes one with columns of the tables its rows point to (DataCode.ListBody, 2026-12-06): each
        // absence of a kind with its kind's Name (a process table) and the Email of the person who added it (a product table), each read
        // in the query by the row's Id column (args: kind).
        [Command("absences", ReadOnly = true)]
        public object Absences(CommandRequest<LeavesForm> request)
        {
            var kind = request.Arg<string>("kind");
            return request.Context.Data.Query<Absence>()
                .Where(r => r.Kind.Name == kind)
                .Select(r => new { r.Id, r.Who, r.KindId, r.ById, KindName = request.Context.Data.Query<LeaveKind>().Where(x => x.Id == r.KindId).Select(x => x.Name).FirstOrDefault(), ByEmail = request.Context.Query<App.Sdk.Tables.User>().Where(x => x.Id == r.ById).Select(x => x.Email).FirstOrDefault() })
                .ToList();
        }

        // Removes a kind (args: kind); a kind absences point to stays, and the code tells the person why.
        [Command("remove")]
        public object Remove(CommandRequest<LeavesForm> request)
        {
            var data = request.Context.Data;
            var name = request.Arg<string>("kind")!;
            var kind = data.Query<LeaveKind>().Single(k => k.Name == name);
            try
            {
                data.Set<LeaveKind>().Remove(kind.Id);
                return CommandResult.Ok("removed");
            }
            catch (InvalidOperationException refused)
            {
                return CommandResult.Fail(refused.Message);
            }
        }

        // Removes a kind's absences, then the kind (args: kind).
        [Command("clear")]
        public object Clear(CommandRequest<LeavesForm> request)
        {
            var data = request.Context.Data;
            var name = request.Arg<string>("kind")!;
            var kind = data.Query<LeaveKind>().Single(k => k.Name == name);
            foreach (var absence in data.Query<Absence>().Where(a => a.KindId == kind.Id).Select(a => a.Id).ToList())
                data.Set<Absence>().Remove(absence);
            data.Set<LeaveKind>().Remove(kind.Id);
            return "cleared";
        }
    }

    /// <summary>
    /// One kind as "read" answers it: how many kinds have the name, its absences found by a navigation in the query, the kind's
    /// name as Include loaded it into the absences, its list as Include loaded it, the absences of Illness (an enum stored by
    /// its name, compared in the query), and whether an absence read without Include has its navigation empty.
    /// </summary>
    public sealed record KindRead(int Kinds, List<string> ByNavigation, List<string> Included, List<string> Listed, List<string> Ill, bool WithoutIncludeEmpty);

    public sealed class LeavesForm
    {
    }

    public enum Reason
    {
        Rest,
        Illness
    }

    /// <summary>A kind of leave; its absences are the rows pointing to it (a list: never a column).</summary>
    [DataModel("35520ebb-b23e-4da3-84aa-555c2e90c25d")]
    public sealed class LeaveKind
    {
        public Guid Id { get; set; }
        [MaxLength(100)] public string Name { get; set; } = "";
        public List<Absence> Absences { get; set; } = [];
        [NotMapped] public string Note { get; set; } = "";
    }

    /// <summary>An absence of one kind: KindId is its navigation's key column (found by its name, &lt;Navigation&gt;Id).</summary>
    [DataModel("84bf1373-3a91-4a52-88aa-34cce7b958de")]
    public sealed class Absence
    {
        public Guid Id { get; set; }
        public Guid KindId { get; set; }
        public LeaveKind Kind { get; set; } = null!;
        [MaxLength(100)] public string Who { get; set; } = "";
        public Reason Reason { get; set; }
        /// <summary>The person who added it (a product table: no navigation, a reference).</summary>
        [References(typeof(App.Sdk.Tables.User))] public Guid? ById { get; set; }
    }

    /// <summary>A row of "absences": the absence's own columns and the related tables' columns read in the query.</summary>
    public sealed record AbsenceRow(Guid Id, string Who, Guid KindId, Guid? ById, string? KindName, string? ByEmail);
}
