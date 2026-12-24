using App.Application.Texts;
using App.Application.Features.Processes;
using System.Reflection;

namespace App.Application.Features.PageDesigner
{
    /// <summary>
    /// A ready value (owner's decision 2026-12-01): what a column of this process's row gets in the Post-work of the steps ticked
    /// without any form field - the person who started the process (Initiator: their Id, into an Id column that points to the
    /// User table or to no table) or now (Now: the moment, UTC, into a date-time column). Not the person acting: a timer or a
    /// schedule acts too, and their Id is not a person's - the row would be refused. The one place for what each is: its C#
    /// (Expression, what the SDK's context offers), its words and the columns it fits. The line in a step's block is
    /// DataCode.ValueLine, read back by DataCode.ValueOf.
    /// </summary>
    public static class ReadyValues
    {
        public const string Initiator = "Initiator";
        public const string Now = "Now";
        public static readonly IReadOnlyList<string> All = [Initiator, Now];

        /// <summary>The C# a ready value is in a step's Post-work: request.Context.Initiator.Id, request.Context.UtcNow.</summary>
        public static string Expression(string value) => value switch
        {
            Initiator => "request.Context.Initiator.Id",
            Now => "request.Context.UtcNow",
            _ => throw new ArgumentOutOfRangeException(nameof(value), value, "Not a ready value.")
        };

        /// <summary>The ready value an expression is, as the designer writes it; null: another expression (the developer's).</summary>
        public static string? Of(string expression) => All.FirstOrDefault(v => Expression(v) == expression);

        /// <summary>A ready value in words, for a sentence: "the person who started", "now".</summary>
        public static string Words(string value) => value == Initiator ? Text.Of("pageDesigner.wordsInitiator") : Text.Of("pageDesigner.wordsNow");

        /// <summary>
        /// Whether a column of a process table takes the ready value: the person who started into an Id column (Guid) that
        /// points to the User table or to no table; now into a date-time column. Never the table's own Id.
        /// </summary>
        public static bool Fits(string value, DataModelInfo model, PropertyInfo column)
        {
            if (column.Name == model.Key.Name)
                return false;
            var type = Nullable.GetUnderlyingType(column.PropertyType) ?? column.PropertyType;
            var points = model.References.FirstOrDefault(r => r.Property.Name == column.Name)?.Target;
            return value switch
            {
                Initiator => type == typeof(Guid) && (points is null || points == typeof(App.Sdk.Tables.User)),
                Now => type == typeof(DateTime),
                _ => false
            };
        }

        /// <summary>The ready values a column takes (Fits), for the Data panel.</summary>
        public static List<string> Fitting(DataModelInfo model, PropertyInfo column) => All.Where(v => Fits(v, model, column)).ToList();

        /// <summary>Why a column does not take the ready value, in one plain sentence.</summary>
        public static string Misfit(string value, DataModelInfo model, PropertyInfo column) => value == Initiator
            ? Text.Of("pageDesigner.misfitInitiator", new { column = $"{model.Type.Name}.{column.Name}" })
            : Text.Of("pageDesigner.misfitNow", new { column = $"{model.Type.Name}.{column.Name}" });
    }
}
