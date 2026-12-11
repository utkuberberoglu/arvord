using System.ComponentModel.DataAnnotations;

namespace App.Domain.Entities
{
    /// <summary>
    /// A computer that runs the assistant's model (user decision 2026-11-07): the customer's own Windows PC, where the
    /// Arvord AI app (AssistantPC/) runs Ollama and connects out to this server - nothing reaches the PC from outside.
    /// Paired with a one-time code an administrator makes (its Id comes from the code, so a code works once); its key is
    /// given to the app once and only its SHA-256 is kept (Keyhash, hex). Model: the Ollama model an administrator chose
    /// (null: none yet). Ison: the administrator's switch - the assistant is on while a computer is switched on. What the
    /// computer is now (connected, its memory and graphics cards, the models on it, a download's progress, when it was last
    /// seen) is told by its app and kept in this server's memory, not here.
    /// </summary>
    public class AssistantMachine
    {
        [Key]
        public Guid Id { get; set; }
        /// <summary>The computer's name, as Windows calls it.</summary>
        public string Name { get; set; } = string.Empty;
        public string Keyhash { get; set; } = string.Empty;
        public string? Model { get; set; }
        public bool Ison { get; set; }
        public DateTime Createdat { get; set; }
        /// <summary>When the row was last changed (null: never). Kept when it is saved (TimestampInterceptor); services do not set it.</summary>
        public DateTime? Updatedat { get; set; }
    }
}
