namespace App.Domain.Options
{
    /// <summary>
    /// The assistant's settings ("Assistant" in appsettings; the defaults apply without it). Whether it is on is not a
    /// setting: it is on while an administrator has a computer for it switched on (Administration → Assistant,
    /// AssistantMachines). Its model runs on that computer (the Arvord AI app with Ollama), which connects out to this server.
    /// </summary>
    public class AssistantOption
    {
        public const string Key = "Assistant";
        /// <summary>What people see it called: the conversation's title, and the name the model gives itself.</summary>
        public string Name { get; set; } = "AIAsistan";
        /// <summary>How long one answer may take: a model on a processor writes slowly.</summary>
        public int TimeoutSeconds { get; set; } = 300;
        public int MaxQuestionLength { get; set; } = 500;
        public int MaxAnswerTokens { get; set; } = 400;
        /// <summary>How much text the model reads at once (its context, in tokens): the instructions, the question and its facts.</summary>
        public int ContextTokens { get; set; } = 8192;
        /// <summary>How many of a person's tasks, and of their tickets, the model is given.</summary>
        public int MaxListRows { get; set; } = 10;
        /// <summary>How long a code that connects a computer works.</summary>
        public int PairingMinutes { get; set; } = 15;
    }
}
