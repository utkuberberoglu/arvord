using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;
using System.Text;
using System.Text.RegularExpressions;

namespace CleanApp.API.Extensions
{
    /// <summary>
    /// Where the process code names properties of one [DataModel] class (the Data panel's "Edit table…", 2026-12-02: a column
    /// renamed or removed breaks the code that names it). Every C# file of the process code is compiled together, as a
    /// development machine's API compiles it (LiveProcessCode), and a name counts only when the compiler binds it to that
    /// class's property - another class's Note, a form's Note or a word in a comment never does; so does a condition of
    /// Set&lt;Model&gt;().Where("Note = @x") naming it, which the compiler cannot see. The class's own attributes are not
    /// uses (ModelCode changes them with the property). Nothing is written.
    /// </summary>
    public static class ModelUses
    {
        /// <summary>Each use of the properties (by name) of the class declared in classFile: its file and line (1-based).</summary>
        public static IReadOnlyList<(string Path, int Line)> Find(IReadOnlyList<string> files, string classFile, string model, IReadOnlyCollection<string> properties)
        {
            if (properties.Count == 0)
                return [];
            var parse = CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion.Latest);
            var trees = files.Select(f => CSharpSyntaxTree.ParseText(SourceText.From(File.ReadAllText(f), Encoding.UTF8), parse, f)).ToList();
            var usings = CSharpSyntaxTree.ParseText(LiveProcessCode.ImplicitUsings, parse);
            var compilation = CSharpCompilation.Create("Uses", trees.Append(usings), LiveProcessCode.References(),
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
            var declared = trees.FirstOrDefault(t => string.Equals(t.FilePath, classFile, StringComparison.OrdinalIgnoreCase));
            var declaration = declared?.GetRoot().DescendantNodes().OfType<ClassDeclarationSyntax>().FirstOrDefault(c => c.Identifier.ValueText == model);
            if (declaration is null || compilation.GetSemanticModel(declared!).GetDeclaredSymbol(declaration) is not { } type)
                return [];
            var wanted = properties.Select(p => type.GetMembers(p).OfType<IPropertySymbol>().FirstOrDefault()).OfType<IPropertySymbol>().ToList();
            var names = wanted.Select(p => p.Name).ToHashSet(StringComparer.Ordinal);
            var word = new Regex($@"\b({string.Join("|", names.Select(Regex.Escape))})\b");
            var found = new List<(string Path, int Line)>();
            foreach (var tree in trees)
            {
                var root = tree.GetRoot();
                if (!names.Any(n => root.ToFullString().Contains(n, StringComparison.Ordinal)))
                    continue;
                var semantic = compilation.GetSemanticModel(tree);
                int LineOf(SyntaxNode node) => node.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                foreach (var name in root.DescendantNodes().OfType<IdentifierNameSyntax>().Where(n => names.Contains(n.Identifier.ValueText)))
                {
                    if (tree == declared && name.Ancestors().OfType<AttributeListSyntax>().Any(l => l.Parent == declaration || l.Parent?.Parent == declaration))
                        continue; // the class's own attributes: changed with the property
                    var info = semantic.GetSymbolInfo(name);
                    var symbol = info.Symbol ?? info.CandidateSymbols.FirstOrDefault();
                    if (symbol is IPropertySymbol property && wanted.Any(w => SymbolEqualityComparer.Default.Equals(w, property.OriginalDefinition)))
                        found.Add((tree.FilePath, LineOf(name)));
                }
                // A condition of the model's DataSet (Set<Model>().Where("Note = @x", ...)): a column named in its text.
                foreach (var call in root.DescendantNodes().OfType<InvocationExpressionSyntax>())
                {
                    if (call.Expression is not MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Where" } || call.ArgumentList.Arguments.FirstOrDefault()?.Expression is not { } first
                        || first is not (LiteralExpressionSyntax or InterpolatedStringExpressionSyntax) || !word.IsMatch(first.ToString()))
                        continue;
                    if (semantic.GetSymbolInfo(call).Symbol is IMethodSymbol { ContainingType: { Name: "IDataSet", TypeArguments: [var row] } }
                        && SymbolEqualityComparer.Default.Equals(row, type))
                        found.Add((tree.FilePath, LineOf(first)));
                }
            }
            return found.Distinct().OrderBy(f => f.Path, StringComparer.OrdinalIgnoreCase).ThenBy(f => f.Line).ToList();
        }

        /// <summary>
        /// Which of these classes of the namespace space a file's code names as a type (2026-12-06: the tables another process uses,
        /// IProcessCodeWriter.TableUsers): by its full name - from global:: too - or a part of it ending in the class
        /// (App.Processes.Leaves.Kind, Leaves.Kind), or by the bare name in a file with "using space;". Read by the C# parser alone,
        /// so a comment, a string or a member of that name (request.Form.Kind) never counts.
        /// </summary>
        public static IReadOnlyCollection<string> Named(string text, string space, IReadOnlyCollection<string> classes)
        {
            var root = CSharpSyntaxTree.ParseText(text).GetRoot();
            var imported = root.DescendantNodes().OfType<UsingDirectiveSyntax>()
                .Any(u => u.Alias is null && u.StaticKeyword.IsKind(SyntaxKind.None) && Plain(u.Name) == space);
            var found = new HashSet<string>(StringComparer.Ordinal);
            foreach (var name in root.DescendantNodes().OfType<NameSyntax>())
            {
                // The whole name (not a part of a longer one), where a type or a namespace is written.
                if (name.Parent is QualifiedNameSyntax or AliasQualifiedNameSyntax || !SyntaxFacts.IsInNamespaceOrTypeContext(name))
                    continue;
                var parts = Plain(name).Split('.');
                if (!classes.Contains(parts[^1]))
                    continue;
                var qualifier = string.Join(".", parts[..^1]);
                if (qualifier.Length == 0 ? imported : qualifier == space || space.EndsWith("." + qualifier, StringComparison.Ordinal))
                    found.Add(parts[^1]);
            }
            return found;
        }

        // A name as written, without white space and without global::.
        private static string Plain(NameSyntax? name)
        {
            var text = Regex.Replace(name?.ToString() ?? "", @"\s+", "");
            return text.StartsWith("global::", StringComparison.Ordinal) ? text["global::".Length..] : text;
        }
    }
}
