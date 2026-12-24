using App.Application.Features.Processes;

namespace App.Tests.Rules
{
    /// <summary>
    /// How a process's data models relate (SDK 1.17, user decision 2026-11-27; App.Sdk/Data.cs, README decision 8), written as
    /// in Entity Framework: a navigation - another model, or a list of one - is never a column; a navigation's key column is
    /// the one [ForeignKey] names, else &lt;Navigation&gt;Id, else &lt;Model&gt;Id, else the one column marked [References] to
    /// that model; a list's other side is the one relation pointing back, or the navigation [InverseProperty] names, and with
    /// none a Guid column &lt;Model&gt;Id of the listed model; [NotMapped] leaves a property out; [References] alone is a
    /// relation too. Every relation's column gets an index. A navigation to a product table, a navigation without a Guid key
    /// column, a list nothing points back from and a type that is neither a column nor a navigation are mistakes, each named.
    /// </summary>
    public sealed class DataRelationRuleTests
    {
        private static (List<DataModelInfo> Models, List<string> Problems) Find(Type owner)
        {
            var problems = new List<string>();
            return (DataModels.Find(owner, problems), problems);
        }

        private static DataModelInfo Model<T>(List<DataModelInfo> models) => models.Single(m => m.Type == typeof(T));

        [Fact]
        public void A_navigation_finds_its_key_column_by_the_navigations_name_and_a_list_its_other_side()
        {
            var (models, problems) = Find(typeof(Relations.ByName.ByNameProcess));

            Assert.Empty(problems);
            var leave = Model<Relations.ByName.Leave>(models);
            var relation = Assert.Single(leave.References);
            Assert.Equal("KindId", relation.Property.Name);
            Assert.Equal(typeof(Relations.ByName.Kind), relation.Target);
            Assert.Equal("Kind", relation.Navigation?.Name);
            Assert.Equal("Leaves", relation.Inverse?.Name);
            Assert.Contains(leave.Indexes, i => i.Columns.SequenceEqual(new[] { "KindId" }) && !i.Unique);
            Assert.DoesNotContain(leave.Schema, c => c.Name == "Kind");
            var kind = Model<Relations.ByName.Kind>(models);
            Assert.Equal(new[] { "Name" }, kind.Schema.Select(c => c.Name));
            Assert.Equal(new[] { "Leaves" }, kind.Navigations.Select(n => n.Name));
        }

        [Fact]
        public void A_navigation_finds_its_key_column_by_its_models_name()
        {
            var (models, problems) = Find(typeof(Relations.ByModelName.ByModelNameProcess));

            Assert.Empty(problems);
            var relation = Assert.Single(Model<Relations.ByModelName.Leave>(models).References);
            Assert.Equal("LeaveTypesId", relation.Property.Name);
            Assert.Equal(typeof(Relations.ByModelName.LeaveTypes), relation.Target);
            Assert.Equal("leaveType", relation.Navigation?.Name);
            Assert.Equal("leaves", relation.Inverse?.Name);
        }

        [Fact]
        public void ForeignKey_and_InverseProperty_name_the_column_and_the_other_side()
        {
            var (models, problems) = Find(typeof(Relations.Named.NamedProcess));

            Assert.Empty(problems);
            var leave = Model<Relations.Named.Leave>(models);
            Assert.Equal(typeof(Relations.Named.Kind), leave.References.Single(r => r.Property.Name == "KindRef").Target);
            var approver = leave.References.Single(r => r.Property.Name == "ApproverId");
            Assert.Equal("Approver", approver.Navigation?.Name);
            Assert.Equal("Approving", approver.Inverse?.Name);
            var deputy = leave.References.Single(r => r.Property.Name == "DeputyId");
            Assert.Equal("Deputy", deputy.Navigation?.Name);
            Assert.Null(deputy.Inverse);
        }

        [Fact]
        public void A_column_marked_References_is_a_navigations_key_and_a_relation_without_one()
        {
            var (models, problems) = Find(typeof(Relations.Marked.MarkedProcess));

            Assert.Empty(problems);
            var leave = Model<Relations.Marked.Leave>(models);
            var category = leave.References.Single(r => r.Property.Name == "Category");
            Assert.Equal("Kind", category.Navigation?.Name);
            var other = leave.References.Single(r => r.Property.Name == "OtherRef");
            Assert.Equal(typeof(Relations.Marked.Other), other.Target);
            Assert.Null(other.Navigation);
        }

        [Fact]
        public void A_list_alone_takes_the_listed_models_Guid_column_named_after_it()
        {
            var (models, problems) = Find(typeof(Relations.ListOnly.ListOnlyProcess));

            Assert.Empty(problems);
            var relation = Assert.Single(Model<Relations.ListOnly.Leave>(models).References);
            Assert.Equal("KindId", relation.Property.Name);
            Assert.Null(relation.Navigation);
            Assert.Equal("Leaves", relation.Inverse?.Name);
        }

        [Fact]
        public void A_property_NotMapped_is_left_out()
        {
            var (models, problems) = Find(typeof(Relations.ByName.ByNameProcess));

            Assert.Empty(problems);
            var kind = Model<Relations.ByName.Kind>(models);
            Assert.DoesNotContain(kind.Columns, c => c.Name == "Label");
            Assert.DoesNotContain(kind.Navigations, n => n.Name == "Label");
        }

        [Fact]
        public void Each_mistake_is_named_with_what_to_do()
        {
            var (_, problems) = Find(typeof(Relations.Mistakes.MistakesProcess));

            Assert.Contains(problems, p => p.StartsWith("NoKey.Kind: no column holds the Id of its Kind - add public Guid KindId", StringComparison.Ordinal));
            Assert.Contains(problems, p => p.StartsWith("NotGuid.KindId: it holds the Id of Kind - make it Guid", StringComparison.Ordinal));
            Assert.Contains(problems, p => p.StartsWith("Employee.Person: a product table (User) is reached by its Id", StringComparison.Ordinal));
            Assert.Contains(problems, p => p.StartsWith("Kind.Orphans: Orphan has no relation to Kind", StringComparison.Ordinal));
            Assert.Contains(problems, p => p.StartsWith("Anything.Value: Object cannot be stored", StringComparison.Ordinal));
        }
    }
}

// The models the rules are checked on: each namespace is one owner's (a class that is not a [Process], so the tests' API
// never loads them).

namespace App.Tests.Rules.Relations.ByName
{
    using App.Sdk;
    using System.ComponentModel.DataAnnotations.Schema;

    public sealed class ByNameProcess;

    [DataModel("aa674c6f-0c07-4d74-9736-ebaf7e5134ab")]
    public sealed class Kind
    {
        public Guid Id { get; set; }
        [MaxLength(50)] public string Name { get; set; } = "";
        public List<Leave> Leaves { get; set; } = [];
        [NotMapped] public string Label { get; set; } = "";
    }

    [DataModel("1a836c2d-3c61-4a6d-bba6-2cc07dcf3610")]
    public sealed class Leave
    {
        public Guid Id { get; set; }
        public Guid KindId { get; set; }
        public Kind Kind { get; set; } = null!;
    }
}

namespace App.Tests.Rules.Relations.ByModelName
{
    using App.Sdk;

    public sealed class ByModelNameProcess;

    [DataModel("b3f0e660-b69a-44bc-90d9-dabb873ba783")]
    public sealed class LeaveTypes
    {
        public Guid Id { get; set; }
        public string LeaveType { get; set; } = "";
        public List<Leave> leaves { get; set; } = [];
    }

    [DataModel("f273ca1d-c9b4-480f-8626-e60967ca08b3")]
    public sealed class Leave
    {
        public Guid Id { get; set; }
        public DateTime LeaveStart { get; set; }
        public DateTime LeaveEnd { get; set; }
        public Guid LeaveTypesId { get; set; }
        public LeaveTypes leaveType { get; set; } = null!;
    }
}

namespace App.Tests.Rules.Relations.Named
{
    using App.Sdk;
    using System.ComponentModel.DataAnnotations.Schema;

    public sealed class NamedProcess;

    [DataModel("e20f62e2-6dcb-403a-abef-67acaaa5d03c")]
    public sealed class Kind
    {
        public Guid Id { get; set; }
    }

    [DataModel("e5d1879e-3592-4aac-8367-38c277bbd2ee")]
    public sealed class Person
    {
        public Guid Id { get; set; }
        [InverseProperty(nameof(Leave.Approver))] public List<Leave> Approving { get; set; } = [];
    }

    [DataModel("8615578f-83b0-484b-aa66-c6a897dfdb72")]
    public sealed class Leave
    {
        public Guid Id { get; set; }
        public Guid KindRef { get; set; }
        [ForeignKey(nameof(KindRef))] public Kind Kind { get; set; } = null!;
        public Guid ApproverId { get; set; }
        public Person Approver { get; set; } = null!;
        public Guid DeputyId { get; set; }
        public Person Deputy { get; set; } = null!;
    }
}

namespace App.Tests.Rules.Relations.Marked
{
    using App.Sdk;

    public sealed class MarkedProcess;

    [DataModel("31811b3a-6ffe-4c54-af5f-be362da3dc7f")]
    public sealed class Kind
    {
        public Guid Id { get; set; }
    }

    [DataModel("6ae00875-a149-494c-a2e3-c2a9b4e3265d")]
    public sealed class Other
    {
        public Guid Id { get; set; }
    }

    [DataModel("a28a9e2d-5407-4f69-931c-db37b4470fb4")]
    public sealed class Leave
    {
        public Guid Id { get; set; }
        [References(typeof(Kind))] public Guid Category { get; set; }
        public Kind Kind { get; set; } = null!;
        [References(typeof(Other))] public Guid? OtherRef { get; set; }
    }
}

namespace App.Tests.Rules.Relations.ListOnly
{
    using App.Sdk;

    public sealed class ListOnlyProcess;

    [DataModel("bc9b2521-6f0d-423f-b327-8223ea936954")]
    public sealed class Kind
    {
        public Guid Id { get; set; }
        public List<Leave> Leaves { get; set; } = [];
    }

    [DataModel("51cf046f-b9ec-4f6c-a52a-28657a3a2a5a")]
    public sealed class Leave
    {
        public Guid Id { get; set; }
        public Guid KindId { get; set; }
    }
}

namespace App.Tests.Rules.Relations.Mistakes
{
    using App.Sdk;

    public sealed class MistakesProcess;

    [DataModel("32434d90-f86b-41ce-bb35-82cbc744146e")]
    public sealed class Kind
    {
        public Guid Id { get; set; }
        public List<Orphan> Orphans { get; set; } = [];
    }

    [DataModel("f9e32400-0b14-4ca6-8b4c-d4b60114f62d")]
    public sealed class NoKey
    {
        public Guid Id { get; set; }
        public Kind Kind { get; set; } = null!;
    }

    [DataModel("f477516a-adc3-4650-b3b6-f6cb7a8554f1")]
    public sealed class NotGuid
    {
        public Guid Id { get; set; }
        public int KindId { get; set; }
        public Kind Kind { get; set; } = null!;
    }

    [DataModel("3f34580a-e245-457f-8142-670a8a164994")]
    public sealed class Employee
    {
        public Guid Id { get; set; }
        public App.Sdk.Tables.User Person { get; set; } = null!;
    }

    [DataModel("4a5862f3-6f37-40ce-a923-4ac5d38e7dc6")]
    public sealed class Orphan
    {
        public Guid Id { get; set; }
    }

    [DataModel("be463469-a1cc-4554-a394-e0bb1d7e4cb7")]
    public sealed class Anything
    {
        public Guid Id { get; set; }
        public object Value { get; set; } = new();
    }
}
