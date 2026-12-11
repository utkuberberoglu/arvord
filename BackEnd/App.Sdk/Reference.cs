namespace App.Sdk
{
    /// <summary>
    /// The value of a record-picking field (SDK 1.4, data type Reference): which record was chosen (its
    /// Id) and how it read at that moment (Text, kept as it was even if the record is renamed later).
    /// A [Lookup] of such a field answers LookupItem values of this type.
    /// </summary>
    public sealed record Reference(Guid Id, string Text);
}
