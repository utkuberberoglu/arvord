namespace App.Domain.Enums
{
    /// <summary>
    /// What an actor is (Actors.ActorType; stored as its name, CHECK in AppDbContextSchema.cs): a person (User; the actor's Id
    /// is their Users.Id), the step timer (Timer, one actor) or a scheduled start (Schedule; the actor's Id is its
    /// TemplateWorkflowSchedules.Id) (user decision 2026-10-07), or the assistant (Assistant, one actor: Actor.AssistantId;
    /// it writes only in the chat), or a step's sub-processes (SubProcesses, one actor: Actor.SubProcessesId - the action a
    /// step takes by itself when its sub-processes have all finished, 2026-11-15). A new kind of actor (a schedule, another system) is a new value here plus the CHECK; how
    /// an action reached us (web, mobile, API) is not who took it.
    /// </summary>
    public enum ActorType
    {
        User,
        Timer,
        Schedule,
        Assistant,
        SubProcesses
    }
}
