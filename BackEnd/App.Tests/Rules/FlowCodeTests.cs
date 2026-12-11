using App.Application.Features.Designer;
using App.Application.Features.PageDesigner;
using CleanApp.API.Extensions;

namespace App.Tests.Rules
{
    /// <summary>
    /// What the Flow designer writes (owner's decision 2026-12-02; docs/processes/actions.md "Where code goes"): what a button does
    /// goes in the button's code; what every button of a step shares goes in the step's Post-work; an If only says whether to go
    /// down that path. A path's condition skeleton says so in one line, naming the action's code as the place for what the action
    /// does. "Remove condition" deletes a condition file only while it is a skeleton the designer wrote - in any wording it ever
    /// wrote, whatever the names in it - and nothing else, for that path. An action's own code comes ready to write this process's
    /// row when the process has a record file: opened, a line for the developer under a hint, and - one row per press (owner's
    /// decision 2026-12-02) - where the step's Post-work saves the row a line saying so, else saved here, refused in a sentence, in
    /// the record's shape. A save the designer wrote there before is left to the Post-work once it saves the row; one changed by
    /// hand stays.
    /// </summary>
    public sealed class FlowCodeTests
    {
        private static readonly Guid Path = Guid.Parse("744efd50-43e0-4155-80b4-37ebc06b1250");
        private static readonly Guid Accept = Guid.Parse("5d1e0c7a-2b3f-4a6e-9c8d-7f6e5d4c3b2a");

        private static ProcessClassNames Names(string file) => new("App.Processes.LeaveRequest2", "LeaveRequest2Process", "LeaveRequest2FormData", file);

        private static List<string> Lines(string text) => text.Split('\n').Select(l => l.Trim()).ToList();

        [Fact]
        public void A_condition_only_decides_and_names_the_actions_code_as_the_place_for_what_the_action_does()
        {
            var text = Lines(FlowCode.Condition(Names("GoToFeedBackAfterRequestCheckAccept"), Path, "Request Check", "Accept", "FeedBack"));

            Assert.Contains($"[Transition(\"{Path}\")] // the path's Id", text);
            Assert.Contains("public bool GoToFeedBackAfterRequestCheckAccept(TransitionRequest<LeaveRequest2FormData> request)", text);
            Assert.Contains("// Only decide here: true = follow this path. What \"Accept\" does goes in the action's code (click the action).", text);
            Assert.Contains("return true;", text);
            // An automatic path has no action to name.
            Assert.Contains("// Only decide here: true = follow this path.", Lines(FlowCode.Condition(Names("GoToCheckAfterStartAuto"), Path, "Start", null, "Check")));
        }

        [Fact]
        public void Every_condition_skeleton_the_designer_ever_wrote_is_told_apart_and_nothing_else()
        {
            // Today's, for an action's path and an automatic one - saved by an editor with Windows line ends and a byte order mark.
            Assert.True(FlowCode.IsUntouchedCondition(FlowCode.Condition(Names("GoToFeedBackAfterRequestCheckAccept"), Path, "Request Check", "Accept", "FeedBack"), Path));
            Assert.True(FlowCode.IsUntouchedCondition("﻿" + FlowCode.Condition(Names("GoToCheckAfterStartAuto"), Path, "Start", null, "Check").Replace("\n", "\r\n"), Path));
            // The plain one of 2026-12-01, before its "Only decide here" line - a step renamed since does not matter.
            Assert.True(FlowCode.IsUntouchedCondition(PlainShape, Path));
            // The first one (until 2026-12-01), as the owner's LeaveRequest2 has it: byte order mark, "\n" line ends.
            Assert.True(FlowCode.IsUntouchedCondition(TodoShape, Path));
            Assert.True(FlowCode.IsUntouchedCondition(TodoShape.Replace(Path.ToString(), Path.ToString().ToUpperInvariant()), Path)); // an Id in capitals

            // Not the designer's any more: another path's Id, a decision written, a line added, a comment taken out.
            Assert.False(FlowCode.IsUntouchedCondition(TodoShape, Guid.NewGuid()));
            Assert.False(FlowCode.IsUntouchedCondition(TodoShape.Replace("return true;", "return request.Form.DayCount > 10;"), Path));
            Assert.False(FlowCode.IsUntouchedCondition(PlainShape.Replace("return true;", "var days = request.Form.DayCount;\n            return true;"), Path));
            Assert.False(FlowCode.IsUntouchedCondition(PlainShape.Replace("// Decide from request.Form (the fields) and request.Context (who started, who acts).", ""), Path));
            Assert.False(FlowCode.IsUntouchedCondition(PlainShape + "\n// mine\n", Path));
            Assert.False(FlowCode.IsUntouchedCondition("", Path));
        }

        [Fact]
        public void An_actions_code_comes_ready_to_write_this_processs_row_and_leaves_the_save_to_a_post_work_that_saves_it()
        {
            // The step's Post-work saves the row (one row per press, owner's decision 2026-12-02): the action only sets what its
            // button changes - the row opened, the hint - and says where it is saved; no save of its own.
            var text = Lines(FlowCode.Action(Names("OnStartSend"), Accept, "Start", "Send",
                new FlowCode.ActionRow("Leave", false, "IsAccepted", "Steps/OnStartExit.cs")));

            Assert.Contains("/// <summary>Runs when \"Send\" is taken on \"Start\", before the step's Post-work.</summary>", text);
            Assert.Contains($"[Action(\"{Accept}\")] // the action's Id: \"Start\" -> \"Send\"", text);
            var open = text.IndexOf(DataCode.OpenLine("Leave", "leave"));
            Assert.Equal("// request.Form holds the fields; what you set on it is saved.", text[open - 1]);
            Assert.Equal(new[]
            {
                "// e.g. leave.IsAccepted = true;",
                "",
                "// The step's Post-work (Steps/OnStartExit.cs) saves the Leave row after this code, with the step's fields.",
                "// To stop the action, return ActionResult.Reject(\"your sentence\"): the person sees the sentence and nothing is saved.",
                "return ActionResult.Continue();"
            }, text.Skip(open + 1).Take(5));
            Assert.DoesNotContain(text, l => l.Contains("Save(", StringComparison.Ordinal) || l == FlowCode.RowNotThereYet);

            // No Post-work of the step saves the row: the action's code saves it, refused in a sentence when it cannot be.
            var saves = Lines(FlowCode.Action(Names("OnRequestCheckAccept"), Accept, "Request Check", "Accept", new FlowCode.ActionRow("Leave", false, "IsAccepted")));
            open = saves.IndexOf(DataCode.OpenLine("Leave", "leave"));
            Assert.Equal(new[] { "// e.g. leave.IsAccepted = true;", "", DataCode.ActionSaveLine("Leave", "leave") }, saves.Skip(open + 1).Take(3));
            Assert.Equal("if (LeaveRecord.Save(request.Context, leave) is StepResult notSaved) return ActionResult.Reject(notSaved.Message!);", saves[open + 3]);
            Assert.Equal("return ActionResult.Continue();", saves[open + 5]);
            // A record of the first shape: Save answers the sentence; no yes/no column: a neutral hint.
            var first = Lines(FlowCode.Action(Names("OnRequestCheckAccept"), Accept, "Request Check", "Accept", new FlowCode.ActionRow("Leave", true, null)));
            Assert.Contains("if (LeaveRecord.Save(request.Context, leave) is string notSaved) return ActionResult.Reject(notSaved);", first);
            Assert.Contains("// Set its columns here.", first);
            // No record file: the plain skeleton with its how-to.
            var plain = Lines(FlowCode.Action(Names("OnRequestCheckAccept"), Accept, "Request Check", "Accept", null));
            Assert.Contains("// To write this process's row of a table (Saves/<Table>Record.cs):", plain);
            Assert.DoesNotContain(plain, l => l.StartsWith("var ", StringComparison.Ordinal));

            // The hint's column: the table class's first yes/no property, never the delete flag; the record file told by its class.
            const string leave = "public sealed class Leave { public Guid Id { get; set; } public bool IsDeleted { get; set; } public bool? IsAccepted { get; set; } }";
            Assert.Equal("IsAccepted", FlowCode.FlagColumn(leave, "Leave"));
            Assert.Null(FlowCode.FlagColumn("public sealed class Leave { public Guid Id { get; set; } }", "Leave"));
            Assert.Equal("Leave", DataCode.RecordTableOf("LeaveRecord", ["public static class LeaveRecord", "public static StepResult? Save(IFlowContext context, Leave leave)"]));
            Assert.Null(DataCode.RecordTableOf("OnRequestCheckAccept", ["public static class OnRequestCheckAccept"]));
        }

        [Fact]
        public void A_save_the_designer_wrote_in_an_actions_code_is_left_to_the_post_work_that_saves_the_row()
        {
            var send = Guid.Parse("e41f612f-4492-4734-96f6-aebded973f42");
            // The owner's Saves/OnStartSend.cs, untouched (LeaveRequest2, 2026-12-02): Start's Post-work makes the row.
            var untouched = OwnersAction("OnStartSend", send, "Start", "Send", "// e.g. leave.IsAccepted = true;");

            var left = FlowCode.SavedByPostWork(untouched, [send], "Leave", "Steps/OnStartExit.cs");

            // It reads as the designer writes it now, the file's line ends kept.
            Assert.Equal(FlowCode.Action(Names("OnStartSend"), send, "Start", "Send", new FlowCode.ActionRow("Leave", false, "IsAccepted", "Steps/OnStartExit.cs"))
                .Replace("\r\n", "\n"), left);
            Assert.Null(FlowCode.SavedByPostWork(left!, [send], "Leave", "Steps/OnStartExit.cs")); // nothing more to leave

            // The owner's Saves/OnRequestCheckAccept.cs, his line in it: its save as written goes the same way, his line stays.
            var accept = OwnersAction("OnRequestCheckAccept", Accept, "Request Check", "Accept", "leave.IsAccepted = true;");
            var acceptLeft = Lines(FlowCode.SavedByPostWork(accept, [Accept], "Leave", "Steps/OnRequestCheckExit.cs")!);
            Assert.Contains("leave.IsAccepted = true;", acceptLeft);
            Assert.Contains(DataCode.PostWorkSaves("Leave", "Steps/OnRequestCheckExit.cs"), acceptLeft);
            Assert.DoesNotContain(acceptLeft, l => l.Contains("LeaveRecord.Save", StringComparison.Ordinal));

            // Not this step's action, or a save changed by hand: nothing changes.
            Assert.Null(FlowCode.SavedByPostWork(untouched, [Accept], "Leave", "Steps/OnStartExit.cs"));
            Assert.Null(FlowCode.SavedByPostWork(untouched.Replace("return ActionResult.Reject(notSaved.Message!);", "return ActionResult.Reject(\"No.\");",
                StringComparison.Ordinal), [send], "Leave", "Steps/OnStartExit.cs"));
        }

        // An action's code as the Flow designer wrote it until 2026-12-02 (the owner's LeaveRequest2 files, "\n" line ends), with
        // line under the open line.
        private static string OwnersAction(string method, Guid action, string step, string name, string line) => string.Join("\n",
            "using App.Sdk;",
            "",
            "namespace App.Processes.LeaveRequest2",
            "{",
            "    public sealed partial class LeaveRequest2Process",
            "    {",
            $"        /// <summary>Runs when \"{name}\" is taken on \"{step}\", before the step's Post-work.</summary>",
            $"        [Action(\"{action}\")] // the action's Id: \"{step}\" -> \"{name}\"",
            $"        public ActionResult {method}(ActionRequest<LeaveRequest2FormData> request)",
            "        {",
            "            // request.Form holds the fields; what you set on it is saved.",
            "            " + FlowCode.RowNotThereYet,
            "            var leave = LeaveRecord.Open(request.Context);",
            "            " + line,
            "",
            "            if (LeaveRecord.Save(request.Context, leave) is StepResult notSaved) return ActionResult.Reject(notSaved.Message!);",
            "            // To stop the action, return ActionResult.Reject(\"your sentence\"): the person sees the sentence and nothing is saved.",
            "            return ActionResult.Continue();",
            "        }",
            "    }",
            "}",
            "");

        // The skeleton of 2026-12-01 before its "Only decide here" line (git a309206), "Request Check" renamed since.
        private static readonly string PlainShape = $$"""
            using App.Sdk;

            namespace App.Processes.LeaveRequest2
            {
                public sealed partial class LeaveRequest2Process
                {
                    /// <summary>Return true to follow the path "Check" --Accept--> "FeedBack"; every path that returns true is followed.</summary>
                    [Transition("{{Path}}")] // the path's Id
                    public bool GoToFeedBackAfterRequestCheckAccept(TransitionRequest<LeaveRequest2FormData> request)
                    {
                        // Decide from request.Form (the fields) and request.Context (who started, who acts).
                        return true;
                    }
                }
            }

            """;

        // The first skeleton (until 2026-12-01), byte for byte as BackEnd/App.Processes/LeaveRequest2/Paths/GoToFeedBackAfterRequestCheckAccept.cs.
        private static readonly string TodoShape = "﻿" + string.Join("\n",
            "using App.Sdk;",
            "",
            "namespace App.Processes.LeaveRequest2",
            "{",
            "    public sealed partial class LeaveRequest2Process",
            "    {",
            "        /// <summary>\"Request Check\" --Accept--> \"FeedBack\". Return true to follow this path.</summary>",
            $"        [Transition(\"{Path}\")] // this path's Id (TemplateWorkflowTransitions.Id): \"Request Check\" --Accept--> \"FeedBack\"; the method's name does not bind it",
            "        public bool GoToFeedBackAfterRequestCheckAccept(TransitionRequest<LeaveRequest2FormData> request)",
            "        {",
            "            // TODO: decide from request.Form (the process fields) and request.Context",
            "            // (who started it, who acts, the organization). Every path that returns true is followed.",
            "            return true;",
            "        }",
            "    }",
            "}",
            "");
    }
}
