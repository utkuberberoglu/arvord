using App.Domain.Enums;
using System.ComponentModel.DataAnnotations;
namespace App.Domain.Entities
{
    /// <summary>
    /// Whatever can take an action (user decision 2026-10-07): a person or the step timer (later another system, a
    /// schedule). An action points here and always names one. A person's actor has their Users.Id; what an actor is
    /// called lives in its own table (the person's name in Users). Grows with actors, never with actions.
    /// </summary>
    public class Actor
    {
        [Key]
        public Guid Id { get; set; }
        public ActorType Actortype { get; set; }
        public DateTime Createdat { get; set; }
        /// <summary>The person, when the actor is one.</summary>
        public virtual User? User { get; set; }

        /// <summary>The assistant's one actor (its row comes with the database's first migration, Engines/BaselineSql.cs): the writer of its answers in the chat.</summary>
        public static readonly Guid AssistantId = new("c0a1e5d2-4b7f-4e36-9a18-2f6d3b7c8e01");

        /// <summary>
        /// A step's sub-processes, as the one who takes the action a step takes by itself once they have all finished (its row
        /// comes with migration SubProcessesDone, 2026-11-15); history shows it as "Sub-processes".
        /// </summary>
        public static readonly Guid SubProcessesId = new("5f3a9c71-2e84-4b6d-a0c5-8d17e4b2f9a6");

        /// <summary>A new person's actor (their Users.Id comes from it).</summary>
        public static Actor Person(DateTime utcNow) => new() { Actortype = ActorType.User, Createdat = utcNow };

        /// <summary>A new scheduled start's actor (its Id comes from it).</summary>
        public static Actor ForSchedule(DateTime utcNow) => new() { Actortype = ActorType.Schedule, Createdat = utcNow };
    }
}
