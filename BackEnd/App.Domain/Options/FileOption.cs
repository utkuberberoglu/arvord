namespace App.Domain.Options
{
    /// <summary>
    /// Where uploaded files are kept and their limits - the customer's settings ("Files" in appsettings.json). Path: a folder
    /// on the server (several servers: a shared folder); empty: App_Data/Files under the API. Back it up with the database.
    /// </summary>
    public class FileOption
    {
        public const string Key = "Files";
        public string? Path { get; set; }
        /// <summary>The largest file accepted, in bytes.</summary>
        public long MaxBytes { get; set; } = 10 * 1024 * 1024;
        /// <summary>The most files one Files field of a form may hold.</summary>
        public int MaxPerField { get; set; } = 20;
        /// <summary>How long a link to a file, given with a screen that shows it, keeps working.</summary>
        public int LinkMinutes { get; set; } = 60;
        /// <summary>The largest picture a person may put on their profile, in bytes (the apps make it small before sending).</summary>
        public long PhotoMaxBytes { get; set; } = 2 * 1024 * 1024;
    }
}
