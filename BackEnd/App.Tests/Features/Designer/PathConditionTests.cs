using App.Application.Features.Designer;
using App.Testing;
using System.Net;

namespace App.Tests.Features.Designer
{
    /// <summary>
    /// A path's condition in the Flow designer (owner's decision 2026-12-02; docs/processes/steps-and-paths.md "Path conditions"):
    /// its skeleton only decides and names the action's own code as the place for what the action does; "Remove condition" is
    /// offered and deletes the file only while it is a skeleton the designer wrote - in today's words or an older one - and
    /// nothing else; a condition changed by hand is refused, its file kept. On a host whose designers write code (CodeWritingHosts).
    /// </summary>
    public sealed class PathConditionTests(CodeWritingHosts hosts) : IClassFixture<CodeWritingHosts>
    {
        [Theory, ClassData(typeof(Engines))]
        public async Task A_condition_only_decides_and_is_removed_only_while_it_is_the_designers_skeleton(string engine)
        {
            var host = await hosts.For(engine);
            var admin = await host.Admin();
            var process = await (await ProcessDesign.CreateAsync(admin, "Conditions")).AddActionAsync("Start", "Send");
            await process.AddPathToNewStepAsync("Start", "Send", "Check", Who.Initiator);
            var path = Assert.Single(process.Design.Edges).TransitionId;
            async Task<App.Application.Features.InstanceFlow.Dto.FlowEdgeDto> EdgeAsync() => (await process.ReloadAsync()).Design.Edges.Single(e => e.TransitionId == path);

            // The path's If: the skeleton says where the action's work goes, and the panel offers Remove condition.
            var written = (await admin.Api.Post<ConditionFileDto>($"api/Design/Paths/{path}/Condition")).Ok();

            var text = File.ReadAllText(written.Path);
            Assert.Contains("// Only decide here: true = follow this path. What \"Send\" does goes in the action's code (click the action).",
                File.ReadAllLines(written.Path).Select(l => l.Trim()));
            Assert.True(written.Design.Edges.Single(e => e.TransitionId == path).CanRemoveCondition);

            // Changed by hand: not offered, refused in a sentence, the file kept as it is.
            var mine = text.Replace("return true;", "return request.Form is not null;", StringComparison.Ordinal);
            File.WriteAllText(written.Path, mine);
            Assert.False((await EdgeAsync()).CanRemoveCondition);
            Assert.Contains("The condition was changed by hand - remove it in the editor.",
                (await admin.Api.Delete<DesignDto>($"api/Design/Paths/{path}/Condition")).Refused(HttpStatusCode.BadRequest));
            Assert.Equal(mine, File.ReadAllText(written.Path));

            // The skeleton of before 2026-12-01 (its "TODO: decide from request.Form ..." words), as the owner's processes have it:
            // removed - that file only -, and the path has no condition file any more.
            var other = Path.Combine(Path.GetDirectoryName(written.Path)!, "Mine.cs");
            File.WriteAllText(other, "namespace Mine { public static class Kept { } }\n");
            File.WriteAllText(written.Path, "﻿" + string.Join("\n",
                "using App.Sdk;", "", $"namespace {Space(text)}", "{", $"    public sealed partial class {Owner(text)}", "    {",
                "        /// <summary>\"Start\" --Send--> \"Check\". Return true to follow this path.</summary>",
                $"        [Transition(\"{path}\")] // this path's Id (TemplateWorkflowTransitions.Id): \"Start\" --Send--> \"Check\"; the method's name does not bind it",
                $"        public bool GoToCheckAfterStartSend(TransitionRequest<{Form(text)}> request)", "        {",
                "            // TODO: decide from request.Form (the process fields) and request.Context",
                "            // (who started it, who acts, the organization). Every path that returns true is followed.",
                "            return true;", "        }", "    }", "}", ""));
            Assert.True((await EdgeAsync()).CanRemoveCondition);

            var design = (await admin.Api.Delete<DesignDto>($"api/Design/Paths/{path}/Condition")).Ok();

            Assert.False(File.Exists(written.Path));
            Assert.True(File.Exists(other), "only the condition's file goes");
            var edge = design.Edges.Single(e => e.TransitionId == path);
            Assert.Null(edge.ConditionFile);
            Assert.False(edge.CanRemoveCondition);
            // Nothing left to remove.
            Assert.Contains("This path has no condition file.",
                (await admin.Api.Delete<DesignDto>($"api/Design/Paths/{path}/Condition")).Refused(HttpStatusCode.BadRequest));
        }

        // The names in the file the designer wrote: its namespace, its process class, its form class.
        private static string Space(string text) => Between(text, "namespace ", "\n");
        private static string Owner(string text) => Between(text, "public sealed partial class ", "\n");
        private static string Form(string text) => Between(text, "TransitionRequest<", ">");

        private static string Between(string text, string start, string end)
        {
            var at = text.IndexOf(start, StringComparison.Ordinal) + start.Length;
            return text[at..text.IndexOf(end, at, StringComparison.Ordinal)].Trim();
        }
    }
}
