namespace App.Application.Features.Auth
{
    /// <summary>A password key (pepper): its id goes into every hash made with it ("k1"), so a later key can replace it.</summary>
    public sealed record AuthKey(string Id, byte[] Bytes);

    /// <summary>
    /// The installation's password key, kept outside the database (App_Data/auth.key, or Auth:Pepper): a stolen database
    /// alone gives no password away. The passwords' hashes, the two-step keys and the recovery codes are all bound to it.
    /// Infrastructure: WebApp.API reads the file (AuthKeyFile).
    /// </summary>
    public interface IAuthKeys
    {
        /// <summary>The key new hashes are made with; null when it is missing (Problem says why) - then nobody signs in.</summary>
        AuthKey? Current { get; }

        /// <summary>A key by the id a hash names; null: not this installation's.</summary>
        AuthKey? Find(string id);

        /// <summary>Why there is no key ("the password key file is missing..."); null when there is one.</summary>
        string? Problem { get; }
    }
}
