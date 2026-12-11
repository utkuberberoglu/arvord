using CleanApp.API.Extensions;

namespace App.Tests.Rules
{
    /// <summary>
    /// The setup code of a new installation (BackEnd/CLAUDE.md "Sign-in", owner's decision 2026-12-10): made at a start with
    /// no administrator, twelve letters and digits shown in groups of four, typed with or without the dashes and in any case;
    /// closed once the administrator is made, and then nothing matches and its file is gone.
    /// </summary>
    public sealed class SetupCodeTests
    {
        [Fact]
        public void A_code_is_made_only_when_setup_opens_and_is_new_each_time()
        {
            var setup = new SetupCode(Path.GetTempPath());
            Assert.False(setup.IsOpen);
            Assert.False(setup.Matches("ABCD-EFGH-JKLM"));
            setup.Open();
            var first = setup.Code!;
            Assert.Equal(12, first.Length);
            Assert.All(first, letter => Assert.Contains(letter, "ABCDEFGHJKLMNPQRSTUVWXYZ23456789"));
            setup.Open();
            Assert.NotEqual(first, setup.Code);
        }

        [Fact]
        public void The_code_is_taken_as_shown_without_dashes_or_in_small_letters()
        {
            var setup = new SetupCode(Path.GetTempPath());
            setup.Open();
            var code = setup.Code!;
            var shown = SetupCode.Shown(code);
            Assert.Equal($"{code[..4]}-{code[4..8]}-{code[8..]}", shown);
            Assert.True(setup.Matches(shown));
            Assert.True(setup.Matches(code.ToLowerInvariant()));
            Assert.True(setup.Matches($"  {shown}  "));
            Assert.False(setup.Matches(code[..11]));
            Assert.False(setup.Matches(null));
            Assert.False(setup.Matches(""));
        }

        [Fact]
        public void Closing_ends_the_code_and_deletes_its_file()
        {
            var root = Path.Combine(Path.GetTempPath(), "arvord-setup-" + Guid.NewGuid().ToString("N"));
            try
            {
                var setup = new SetupCode(root);
                setup.Open();
                var code = setup.Code!;
                Directory.CreateDirectory(Path.GetDirectoryName(setup.FilePath)!);
                File.WriteAllText(setup.FilePath, SetupCode.Shown(code));
                setup.Close();
                Assert.False(setup.IsOpen);
                Assert.False(setup.Matches(code));
                Assert.False(File.Exists(setup.FilePath));
            }
            finally
            {
                if (Directory.Exists(root))
                    Directory.Delete(root, recursive: true);
            }
        }
    }
}
