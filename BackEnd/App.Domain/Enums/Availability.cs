namespace App.Domain.Enums
{
    /// <summary>
    /// What a person says of themselves (Users.Availability; stored as its name, CHECK in AppDbContextSchema.cs). Available is not
    /// stored (NULL): only a choice that differs from it.
    /// </summary>
    public enum Availability
    {
        Available,
        /// <summary>Not available ("busy"): shown to the others; notifications still come (user decision 2026-10-28).</summary>
        Busy,
        Away
    }
}
