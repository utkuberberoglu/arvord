using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CleanApp.API.Extensions
{
    /// <summary>
    /// A process's [Lookup] methods as the page designer reads them (owner's rule 2026-12-01: a Dropdown is written only into a
    /// column that points to the table it picks from): the table each one's choices come from - the T of its Query&lt;T&gt;()
    /// calls (request.Context.Query&lt;User&gt;(), request.Context.Data.Query&lt;LeaveType&gt;(), a shared module's by its full
    /// name), when they all read one table. Found by the C# parser, so a comment or a string never counts; code that reads no
    /// table or several is not read as one. Also the person pieces' [FieldDefault] methods (People: whose person they give).
    /// </summary>
    public static class LookupCode
    {
        /// <summary>The text's [Lookup("&lt;field Id&gt;")] methods that read one table: field Id → the table's class name.</summary>
        public static IReadOnlyDictionary<Guid, string> Tables(string text)
        {
            var found = new Dictionary<Guid, string>();
            foreach (var method in CSharpSyntaxTree.ParseText(text).GetRoot().DescendantNodes().OfType<MethodDeclarationSyntax>())
            {
                if (FieldOf(method, "Lookup") is not Guid field)
                    continue;
                var tables = method.DescendantNodes().OfType<GenericNameSyntax>()
                    .Where(g => g.Identifier.ValueText == "Query" && g.TypeArgumentList.Arguments.Count == 1)
                    .Select(g => StepCode.LastName(g.TypeArgumentList.Arguments[0]))
                    .Distinct()
                    .ToList();
                if (tables.Count == 1)
                    found[field] = tables[0];
            }
            return found;
        }

        /// <summary>The fields the text's [Lookup("&lt;field Id&gt;")] methods give choices to, whatever they read: the Dropdowns.</summary>
        public static IReadOnlyCollection<Guid> Fields(string text) =>
            CSharpSyntaxTree.ParseText(text).GetRoot().DescendantNodes().OfType<MethodDeclarationSyntax>()
                .Select(m => FieldOf(m, "Lookup")).OfType<Guid>().ToHashSet();

        /// <summary>
        /// The text's [FieldDefault("&lt;field Id&gt;")] methods whose value is a person, as the page designer writes the person pieces
        /// (DataCode.PersonPiece): "new Reference(person.Id, person.Name)" where person is declared from who acts (Actor - the
        /// person found for request.Context.Actor) or who started (Initiator - request.Context.Initiator): field Id → "Actor" or
        /// "Initiator" (DataCatalog.People). A Dropdown of people's read-only value reads the same way (the caller leaves the
        /// fields with a [Lookup] out).
        /// </summary>
        public static IReadOnlyDictionary<Guid, string> People(string text)
        {
            var found = new Dictionary<Guid, string>();
            foreach (var method in CSharpSyntaxTree.ParseText(text).GetRoot().DescendantNodes().OfType<MethodDeclarationSyntax>())
            {
                if (FieldOf(method, "FieldDefault") is not Guid field)
                    continue;
                foreach (var made in method.DescendantNodes().OfType<BaseObjectCreationExpressionSyntax>())
                {
                    if (made is ObjectCreationExpressionSyntax created && StepCode.LastName(created.Type) != "Reference"
                        || made.ArgumentList?.Arguments is not { Count: 2 } given
                        || PersonOf(given[0].Expression, "Id") is not string person || PersonOf(given[1].Expression, "Name") != person)
                        continue;
                    // Where the person comes from: its declaration in the method (who acts is found through the organization).
                    var from = method.DescendantNodes().OfType<VariableDeclaratorSyntax>()
                        .FirstOrDefault(v => v.Identifier.ValueText == person)?.Initializer?.Value;
                    var names = from?.DescendantNodesAndSelf().OfType<IdentifierNameSyntax>().Select(i => i.Identifier.ValueText).ToHashSet() ?? [];
                    var who = names.Contains("Actor") ? "Actor" : names.Contains("Initiator") ? "Initiator" : null;
                    if (who is not null)
                    {
                        found[field] = who;
                        break;
                    }
                }
            }
            return found;
        }

        // "person.Id" (member Id of a plain name): that name; null: another expression.
        private static string? PersonOf(ExpressionSyntax expression, string member) =>
            expression is MemberAccessExpressionSyntax { Expression: IdentifierNameSyntax name } access && access.Name.Identifier.ValueText == member
                ? name.Identifier.ValueText
                : null;

        // The field a method is bound to by the attribute of this name: [Lookup("<guid>")], [FieldDefault("<guid>", ...)] (the way
        // the designer writes them).
        private static Guid? FieldOf(MethodDeclarationSyntax method, string attributeName)
        {
            foreach (var attribute in method.AttributeLists.SelectMany(l => l.Attributes))
                if ((StepCode.LastName(attribute.Name) == attributeName || StepCode.LastName(attribute.Name) == attributeName + "Attribute")
                    && attribute.ArgumentList?.Arguments.FirstOrDefault()?.Expression is LiteralExpressionSyntax literal
                    && Guid.TryParse(literal.Token.ValueText, out var id))
                    return id;
            return null;
        }
    }
}
