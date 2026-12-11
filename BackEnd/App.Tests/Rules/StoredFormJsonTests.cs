using App.Application.Features.Engine;
using App.Domain.Entities;
using System.Text.Json;

namespace App.Tests.Rules
{
    /// <summary>
    /// The stored form JSON (WorkflowInstances.FormData, WorkflowSteps.FieldValues) keeps letters as they are (owner,
    /// 2026-12-02): "Berberoğlu", never "Berberoğlu" - people and SQL read it. A row written before, with its escapes,
    /// reads as the same value and is written back plain.
    /// </summary>
    public sealed class StoredFormJsonTests
    {
        private static readonly TemplateWorkflowField Name = new() { Id = Guid.NewGuid(), Label = "Name", Datatype = FieldDataTypes.Text };

        [Fact]
        public void Letters_are_stored_as_they_are()
        {
            var values = FormValues.Parse(null);
            Assert.True(values.TrySet(Name, "Utku Berberoğlu - Çağrı's İş"));

            var stored = values.ToJson();

            Assert.Contains("Utku Berberoğlu - Çağrı's İş", stored);
            Assert.DoesNotContain("\\u", stored);
        }

        [Fact]
        public void A_value_stored_with_escapes_is_the_same_value_and_is_written_back_plain()
        {
            var before = $"{{\"{Name.Id:D}\":{{\"id\":\"{Guid.Empty:D}\",\"text\":\"Utku Berbero\\u011Flu\"}}}}";

            var values = FormValues.Parse(before);

            Assert.Equal("Utku Berberoğlu", values.Get(Name.Id)!.Value.GetProperty("text").GetString());
            Assert.Contains("Utku Berberoğlu", values.ToJson());
            Assert.Equal(JsonValueKind.Object, FormValues.Parse(values.ToJson()).Get(Name.Id)!.Value.ValueKind);
        }
    }
}
