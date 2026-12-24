namespace App.Sdk
{
    /// <summary>
    /// A file the product keeps (SDK 1.14): its Id and the name it was uploaded with. A form field of type Files holds a
    /// list of them (request.Form.Images); process code may also return them in lists, commands and lookups. Whoever is
    /// shown one gets a short-lived link to it with the answer - a file is never served to anyone the screen did not show
    /// it to. Store its Id (a [References(typeof(Tables.UploadedFile))] column) to keep it with a record.
    /// </summary>
    public sealed class FileRef(Guid id, string name)
    {
        public Guid Id { get; } = id;
        public string Name { get; } = name;
    }
}
