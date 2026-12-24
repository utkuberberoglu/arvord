using App.Application.Features.Assistant;

namespace App.Tests.Rules
{
    /// <summary>
    /// The assistant's model names (BackEnd/CLAUDE.md "The assistant's computers", AssistantMachineRules): two names are one
    /// model by Ollama's own rule - a name without a tag is its "latest", and case does not count - as the app and the page
    /// read them; nothing is the same as no name.
    /// </summary>
    public sealed class AssistantModelNameTests
    {
        [Theory]
        [InlineData("gemma3", "gemma3:latest")]
        [InlineData("gemma3:latest", "gemma3")]
        [InlineData("qwen3.5:9b", "Qwen3.5:9B")]
        [InlineData(" gemma3 ", "gemma3")]
        public void Names_of_one_model_are_the_same(string a, string b) =>
            Assert.True(AssistantMachineRules.SameModel(a, b));

        [Theory]
        [InlineData("qwen3.5", "qwen3.5:9b")]
        [InlineData("qwen3.5:4b", "qwen3.5:9b")]
        [InlineData("gemma3", "gemma3n")]
        [InlineData(null, "gemma3")]
        [InlineData("gemma3", null)]
        [InlineData(null, null)]
        public void Other_models_and_no_name_are_not(string? a, string? b) =>
            Assert.False(AssistantMachineRules.SameModel(a, b));
    }
}
