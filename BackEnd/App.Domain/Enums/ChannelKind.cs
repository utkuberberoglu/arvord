namespace App.Domain.Enums
{
    /// <summary>
    /// What a chat channel is (user decision 2026-10-15). Public: everyone sees it; whoever joins has it in their sidebar.
    /// Private: only the people of its list. Direct: a fixed set of people (a direct message), without a name. Assistant:
    /// one person's conversation with the assistant (2026-10-31), without a name; the person is its one member. Stored by
    /// name (CK_Channels_Kind).
    /// </summary>
    public enum ChannelKind
    {
        Public,
        Private,
        Direct,
        Assistant
    }
}
