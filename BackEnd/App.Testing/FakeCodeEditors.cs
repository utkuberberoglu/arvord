using App.Application.Features.Designer;

namespace App.Testing
{
    /// <summary>
    /// The code editors of a development machine in the tests (ApiHost started with writesCode): one editor, Name, that starts
    /// nothing and keeps each file it was asked to open, with its line - what the designer would have opened in Visual Studio
    /// or VS Code.
    /// </summary>
    public sealed class FakeCodeEditors : ICodeEditors
    {
        public const string Name = "Test editor";

        private readonly List<(string Editor, string File, int? Line)> opened = [];

        public IReadOnlyList<string> Available => [Name];

        /// <summary>Every file opened so far, in order.</summary>
        public IReadOnlyList<(string Editor, string File, int? Line)> Opened
        {
            get { lock (opened) return opened.ToList(); }
        }

        public string? Open(string editor, string file, int? line = null)
        {
            if (editor != Name)
                return $"{editor} was not found on this machine.";
            lock (opened)
                opened.Add((editor, file, line));
            return null;
        }
    }
}
