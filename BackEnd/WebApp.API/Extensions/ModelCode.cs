using App.Application.Features.Designer;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CleanApp.API.Extensions
{
    /// <summary>
    /// A [DataModel] class's text as the Data panel's "Edit table…" changes it (2026-11-27 "Add column…", 2026-12-02 "Edit table…").
    /// The class and its properties are found by the C# parser, not by searching text, so comments, strings and other classes in
    /// the file never mislead it. New property lines go above its closing brace with its members' indentation and the file's own
    /// line ends; a property is renamed (with the nameof() and names in the class's attributes), changed (its type, "?", its
    /// [MaxLength], [References], [Required]) or removed (with the comment above it) in place - one small change at a time, each
    /// read again. Nothing else in the text changes.
    /// </summary>
    public static class ModelCode
    {
        public static (string? Text, string? Error) AddProperties(string text, string model, IReadOnlyList<(string Name, string Line)> properties)
        {
            if (properties.Count == 0)
                return (text, null);
            var (type, error) = ClassOf(text, model);
            if (type is null)
                return (null, error);
            // A column is a member: two of one name do not compile, and the database compares names without case.
            var members = type.Members.Select(NameOf).OfType<string>().Append("Id").ToHashSet(StringComparer.OrdinalIgnoreCase);
            if (properties.FirstOrDefault(p => members.Contains(p.Name)) is { Name: not null } taken)
                return (null, App.Application.Texts.Text.Of("processCode.alreadyHas", new { model, name = taken.Name }));

            var newLine = NewLine(text);
            var close = type.CloseBraceToken.SpanStart;
            var lineStart = text.LastIndexOf('\n', Math.Max(close - 1, 0)) + 1;
            var indent = type.Members.LastOrDefault() is { } last ? IndentAt(text, last.SpanStart) : IndentAt(text, type.SpanStart) + "    ";
            // The brace on a line of its own: the lines go before that line; else (a one-line class) before the brace itself.
            var braceAlone = string.IsNullOrWhiteSpace(text[lineStart..close]);
            var lines = string.Concat(properties.Select(p => indent + p.Line + newLine));
            return (braceAlone ? text.Insert(lineStart, lines) : text.Insert(close, newLine + lines + IndentAt(text, type.SpanStart)), null);
        }

        /// <summary>
        /// The text with the properties changed as given (ModelPropertyEdit; by the name each has now). Error, and no text: the class
        /// or a property is not in the file as its code compiled (it changed since), a new name is taken, or a property is not one
        /// it can change safely (not a { get; set; } property on its own).
        /// </summary>
        public static (string? Text, string? Error) Edit(string text, string model, IReadOnlyList<ModelPropertyEdit> edits)
        {
            foreach (var edit in edits)
            {
                var (property, error) = PropertyOf(text, model, edit.Name);
                if (property is null)
                    return (null, error);
                if (edit.Remove)
                {
                    text = Removed(text, property);
                    continue;
                }
                if (edit.SetsLength)
                    text = WithAttribute(text, model, edit.Name, "MaxLength", edit.Length is int length ? $"({length})" : null);
                if (edit.SetsReferences)
                    text = WithAttribute(text, model, edit.Name, "References", edit.References is string target ? $"(typeof({target}))" : null);
                if (edit.Nullable == true)
                    text = WithAttribute(text, model, edit.Name, "Required", null);
                if (edit.ElementType is not null || edit.Nullable is not null)
                    text = WithType(text, model, edit.Name, edit.ElementType, edit.Nullable);
                if (edit.NewName is string newName)
                {
                    var (renamed, renameError) = Renamed(text, model, edit.Name, newName);
                    if (renamed is null)
                        return (null, renameError);
                    text = renamed;
                }
            }
            return (text, null);
        }

        // ---- One change at a time --------------------------------------------------------------------------------------

        // The property's lines go - with the comments right above it - when it stands alone on them; else only the property.
        private static string Removed(string text, PropertyDeclarationSyntax property)
        {
            var first = property.GetLeadingTrivia().FirstOrDefault(t => !t.IsKind(SyntaxKind.WhitespaceTrivia) && !t.IsKind(SyntaxKind.EndOfLineTrivia));
            var start = first == default ? property.SpanStart : first.SpanStart;
            var lineStart = text.LastIndexOf('\n', Math.Max(start - 1, 0)) + 1;
            var end = property.Span.End;
            var lineEnd = text.IndexOf('\n', end);
            lineEnd = lineEnd < 0 ? text.Length : lineEnd + 1;
            var trailing = text[end..lineEnd].Trim();
            var alone = string.IsNullOrWhiteSpace(text[lineStart..start]) && (trailing.Length == 0 || trailing.StartsWith("//", StringComparison.Ordinal));
            return alone ? text.Remove(lineStart, lineEnd - lineStart) : text.Remove(property.SpanStart, property.Span.Length);
        }

        // An attribute of the property given its arguments ("(500)"), or taken off (null) - with its list when it was the only one.
        private static string WithAttribute(string text, string model, string name, string attribute, string? arguments)
        {
            var (property, _) = PropertyOf(text, model, name);
            var found = property!.AttributeLists.SelectMany(l => l.Attributes).FirstOrDefault(a => AttributeName(a) == attribute);
            if (found is null)
            {
                if (arguments is null)
                    return text;
                var added = attribute + arguments;
                // Into its first list ("[References(...), MaxLength(50)]", as TableCode writes it), or a list of its own before it.
                return property.AttributeLists.FirstOrDefault() is { } list
                    ? text.Insert(list.CloseBracketToken.SpanStart, ", " + added)
                    : text.Insert(property.Modifiers.Count > 0 ? property.Modifiers[0].SpanStart : property.Type.SpanStart, $"[{added}] ");
            }
            if (arguments is not null)
                return found.ArgumentList is { } given
                    ? text.Remove(given.SpanStart, given.Span.Length).Insert(given.SpanStart, arguments)
                    : text.Insert(found.Span.End, arguments);
            var owner = (AttributeListSyntax)found.Parent!;
            if (owner.Attributes.Count > 1)
            {
                // With the comma between it and its neighbour.
                var index = owner.Attributes.IndexOf(found);
                var from = index > 0 ? owner.Attributes.GetSeparator(index - 1).SpanStart : found.SpanStart;
                var to = index > 0 ? found.Span.End : owner.Attributes[1].SpanStart;
                return text.Remove(from, to - from);
            }
            // The whole list, and the spaces after it on its line (or its line, when it stands alone there).
            var end = owner.Span.End;
            while (end < text.Length && text[end] is ' ' or '\t')
                end++;
            var lineStart = text.LastIndexOf('\n', Math.Max(owner.SpanStart - 1, 0)) + 1;
            if (string.IsNullOrWhiteSpace(text[lineStart..owner.SpanStart]) && end < text.Length && text[end] is '\r' or '\n')
            {
                var lineEnd = text.IndexOf('\n', end);
                return text.Remove(lineStart, (lineEnd < 0 ? text.Length : lineEnd + 1) - lineStart);
            }
            return text.Remove(owner.SpanStart, end - owner.SpanStart);
        }

        // Its type: the element type given (or as it is) with "?" or without; a text made required gets = "" (as TableCode writes
        // it), a text made optional loses that = "".
        private static string WithType(string text, string model, string name, string? elementType, bool? nullable)
        {
            var (property, _) = PropertyOf(text, model, name);
            var element = elementType ?? (property!.Type is NullableTypeSyntax n ? n.ElementType.ToString() : property!.Type.ToString());
            var optional = nullable ?? property.Type is NullableTypeSyntax;
            var type = element + (optional ? "?" : "");
            var isText = element is "string" or "String" or "System.String";
            // The initializer first (it lies after the type).
            if (isText && !optional && property.Initializer is null && property.AccessorList is { } accessors)
                text = text.Insert(accessors.Span.End, " = \"\";");
            else if (isText && optional && property.Initializer is { Value: LiteralExpressionSyntax { Token.ValueText: "" } } initial)
                text = text.Remove(property.AccessorList!.Span.End, property.SemicolonToken.Span.End - property.AccessorList.Span.End);
            return type == property.Type.ToString() ? text : text.Remove(property.Type.SpanStart, property.Type.Span.Length).Insert(property.Type.SpanStart, type);
        }

        // The new name, and the nameof() and names in the class's attributes ([Unique(nameof(A), nameof(B))], [ForeignKey("A")]).
        private static (string? Text, string? Error) Renamed(string text, string model, string name, string newName)
        {
            var (type, _) = ClassOf(text, model);
            if (type!.Members.Select(NameOf).OfType<string>().Append("Id").FirstOrDefault(m => m.Equals(newName, StringComparison.OrdinalIgnoreCase)) is string taken)
                return (null, App.Application.Texts.Text.Of("processCode.alreadyHas", new { model, name = taken }));
            var property = type.Members.OfType<PropertyDeclarationSyntax>().Single(p => p.Identifier.ValueText == name);
            var spans = new List<(int Start, int Length, string Text)> { (property.Identifier.SpanStart, property.Identifier.Span.Length, newName) };
            var attributes = type.AttributeLists.Concat(type.Members.SelectMany(m => m.AttributeLists)).SelectMany(l => l.Attributes);
            foreach (var argument in attributes.SelectMany(a => a.ArgumentList?.Arguments ?? []))
                switch (argument.Expression)
                {
                    case InvocationExpressionSyntax { Expression: IdentifierNameSyntax { Identifier.ValueText: "nameof" } } nameOf
                        when nameOf.ArgumentList.Arguments.Count == 1:
                        var named = nameOf.ArgumentList.Arguments[0].Expression switch
                        {
                            IdentifierNameSyntax id => id,
                            MemberAccessExpressionSyntax { Name: IdentifierNameSyntax last } => last,
                            _ => null
                        };
                        if (named?.Identifier.ValueText == name)
                            spans.Add((named.SpanStart, named.Span.Length, newName));
                        break;
                    case LiteralExpressionSyntax literal when literal.IsKind(SyntaxKind.StringLiteralExpression) && literal.Token.ValueText == name:
                        spans.Add((literal.SpanStart, literal.Span.Length, "\"" + newName + "\""));
                        break;
                }
            foreach (var (start, length, replacement) in spans.OrderByDescending(s => s.Start))
                text = text.Remove(start, length).Insert(start, replacement);
            return (text, null);
        }

        // ---- Finding ----------------------------------------------------------------------------------------------------

        private static (ClassDeclarationSyntax? Type, string? Error) ClassOf(string text, string model)
        {
            var root = CSharpSyntaxTree.ParseText(text).GetRoot();
            var found = root.DescendantNodes().OfType<ClassDeclarationSyntax>().Where(c => c.Identifier.Text == model).ToList();
            if (found.Count != 1)
                return (null, found.Count == 0 ? App.Application.Texts.Text.Of("processCode.classGoneFromFile", new { name = model }) : App.Application.Texts.Text.Of("processCode.classesNamed", new { count = found.Count, name = model }));
            return found[0].CloseBraceToken.IsMissing ? (null, App.Application.Texts.Text.Of("processCode.classNotClosed", new { name = model })) : (found[0], null);
        }

        // A column's property as "+ New table" writes it, or as a developer might: { get; set; } (an initializer may follow).
        private static (PropertyDeclarationSyntax? Property, string? Error) PropertyOf(string text, string model, string name)
        {
            var (type, error) = ClassOf(text, model);
            if (type is null)
                return (null, error);
            var found = type.Members.OfType<PropertyDeclarationSyntax>().Where(p => p.Identifier.ValueText == name).ToList();
            if (found.Count != 1)
                return (null, App.Application.Texts.Text.Of("processCode.noPropertyCompiled", new { model, name }));
            var property = found[0];
            if (property.AccessorList is null || property.ExpressionBody is not null || property.AccessorList.Accessors.Any(a => a.Body is not null || a.ExpressionBody is not null))
                return (null, App.Application.Texts.Text.Of("processCode.notPlainProperty", new { property = $"{model}.{name}" }));
            return (property, null);
        }

        // An attribute's name as written, without "Attribute" or a namespace ([App.Sdk.MaxLengthAttribute] is MaxLength).
        private static string AttributeName(AttributeSyntax attribute)
        {
            var name = attribute.Name switch
            {
                QualifiedNameSyntax qualified => qualified.Right.Identifier.ValueText,
                AliasQualifiedNameSyntax alias => alias.Name.Identifier.ValueText,
                SimpleNameSyntax simple => simple.Identifier.ValueText,
                _ => attribute.Name.ToString()
            };
            return name.EndsWith("Attribute", StringComparison.Ordinal) ? name[..^"Attribute".Length] : name;
        }

        private static string? NameOf(MemberDeclarationSyntax member) => member switch
        {
            PropertyDeclarationSyntax property => property.Identifier.Text,
            MethodDeclarationSyntax method => method.Identifier.Text,
            FieldDeclarationSyntax field => field.Declaration.Variables.FirstOrDefault()?.Identifier.Text,
            BaseTypeDeclarationSyntax nested => nested.Identifier.Text,
            _ => null
        };

        private static string NewLine(string text) => text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";

        // The white space a line starts with, up to the given place in it.
        private static string IndentAt(string text, int position)
        {
            var start = text.LastIndexOf('\n', Math.Max(position - 1, 0)) + 1;
            return new string(text[start..position].TakeWhile(c => c is ' ' or '\t').ToArray());
        }
    }
}
