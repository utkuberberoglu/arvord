namespace App.Domain.Enums
{
    /// <summary>
    /// Which phone a device row is (UserDevices.Platform; stored as its name, CHECK in AppDbContextSchema.cs) - and so which
    /// service carries its pushes: iOS Apple's (APNs), Android Google's (FCM).
    /// </summary>
    public enum DevicePlatform
    {
        iOS,
        Android
    }
}
