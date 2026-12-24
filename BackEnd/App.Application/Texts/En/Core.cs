namespace App.Application.Texts.En
{
    /// <summary>
    /// The server's sentences in English that many areas say (2026-12-06): use these keys - "common.*" - rather than a second key for
    /// the same sentence. Tr/Core.cs has the same keys.
    /// </summary>
    internal static class Core
    {
        public static readonly IReadOnlyDictionary<string, string> Words = new Dictionary<string, string>
        {
            ["common.signIn"] = "Sign in to go on.",
            ["common.notAllowed"] = "You are not allowed to do this. Ask an administrator.",
            ["common.processNotFound"] = "Process not found.",
            ["common.stepNotFound"] = "Step not found.",
            ["common.taskNotFound"] = "Task not found.",
            ["common.actionNotFound"] = "Action not found.",
            ["common.pathNotFound"] = "Path not found.",
            ["common.fieldNotFound"] = "Field not found.",
            ["common.personNotFound"] = "Person not found.",
            ["common.subProcessNotFound"] = "Sub-process not found.",
            ["common.scheduleNotFound"] = "Schedule not found.",
            ["common.projectNotFound"] = "Project not found.",
            ["common.cannotSeeProcess"] = "You cannot see this process.",
            ["common.cannotStartProcess"] = "You are not allowed to start this process.",
            ["common.cannotSeeProject"] = "You cannot see this project. Ask its lead or an administrator.",
            ["common.chooseEditor"] = "Choose an editor installed on this machine.",
            ["common.chooseFileFormat"] = "Choose a file format.",
            ["common.devOnlyData"] = "Data can be bound only on a development machine.",
            ["common.devOnlyButtons"] = "Buttons can be added only on a development machine.",
            ["common.devOnlyCode"] = "Code can be written only on a development machine.",
            ["common.chooseLanguage"] = "Choose one of the languages there are.",
            ["common.settingsNotMade"] = "The company's settings are not made yet: start the server again.",
        };
    }
}
