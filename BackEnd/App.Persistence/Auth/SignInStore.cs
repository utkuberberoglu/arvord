using App.Application.Features.Auth;
using App.Domain.Entities;
using App.Domain.Enums;
using App.Repositories;
using Microsoft.EntityFrameworkCore;
using System.Linq.Expressions;

namespace App.Persistence.Auth
{
    /// <summary>
    /// Sign-in's reads and writes (ISignInStore), through EF (no engine's own SQL). The sign-in columns are written with
    /// ExecuteUpdate - straight to the row, past the save's interceptors: not an administration change for the audit log,
    /// not a change of the person's UpdatedAt.
    /// </summary>
    public sealed class SignInStore(AppDbContext db) : ISignInStore
    {
        private static readonly SignInKind[] Clears = Lockout.Clears;
        private static readonly SignInKind[] Locks = [SignInKind.LockedOut, SignInKind.Stopped, SignInKind.TwoFactorFailed];

        // The events a lockout depends on (Lockout): the clearing ones, the wrong attempts and the lockouts.
        private static readonly Expression<Func<SignInEvent, bool>> Decides = e =>
            Clears.Contains(e.Kind) || Locks.Contains(e.Kind) || e.Kind == SignInKind.Failed && e.Reason == SignInFailure.WrongPassword;

        public Task<SignInAccount?> FindAsync(string email)
        {
            // Lower on both sides: the same answer on any database, whatever its collation (a handful of rows).
            var normal = email.Trim().ToLowerInvariant();
            return Accounts(db.Users.Where(u => u.Email.ToLower() == normal)).FirstOrDefaultAsync();
        }

        public Task<SignInAccount?> GetAsync(Guid userId) => Accounts(db.Users.Where(u => u.Id == userId)).FirstOrDefaultAsync();

        public Task<string?> StampOfActiveAsync(Guid userId) =>
            db.Users.Where(u => u.Id == userId && !u.Isdeleted).Select(u => (string?)u.Securitystamp).FirstOrDefaultAsync();

        public async Task<List<SignInEvent>> SinceLastClearAsync(Guid userId)
        {
            var last = await db.SignInEvents.Where(e => e.Userid == userId && Clears.Contains(e.Kind)).MaxAsync(e => (DateTime?)e.Createdat);
            return await db.SignInEvents.AsNoTracking()
                .Where(e => e.Userid == userId && (last == null || e.Createdat >= last))
                .Where(Decides)
                .OrderBy(e => e.Createdat)
                .ToListAsync();
        }

        public Task<DateTime?> LastSignInAsync(Guid userId) =>
            db.SignInEvents.Where(e => e.Userid == userId && e.Kind == SignInKind.SignedIn).MaxAsync(e => (DateTime?)e.Createdat);

        public async Task RecordAsync(SignInEvent row)
        {
            db.SignInEvents.Add(row);
            await db.SaveChangesAsync();
        }

        public async Task ChangeAsync(Guid userId, AccountChange change, SignInEvent? row)
        {
            await using var transaction = db.Database.CurrentTransaction is null ? await db.Database.BeginTransactionAsync() : null;
            var person = db.Users.Where(u => u.Id == userId);
            if (change.PasswordHash is { } hash)
                await person.ExecuteUpdateAsync(set => set.SetProperty(u => u.Passwordhash, hash));
            if (change.SecurityStamp is { } stamp)
                await person.ExecuteUpdateAsync(set => set.SetProperty(u => u.Securitystamp, stamp));
            if (change.TwoFactor is { } secrets)
                await person.ExecuteUpdateAsync(set => set
                    .SetProperty(u => u.Authenticatorkey, secrets.AuthenticatorKey)
                    .SetProperty(u => u.Recoverycodes, secrets.RecoveryCodes));
            if (row is not null)
            {
                db.SignInEvents.Add(row);
                await db.SaveChangesAsync();
            }
            if (transaction is not null)
                await transaction.CommitAsync();
        }

        public Task<bool> AnyPasswordAsync() =>
            db.Users.AnyAsync(u => u.Passwordhash != null && u.Passwordhash.StartsWith("v1$"));

        public Task<List<SignInAccount>> WithoutPasswordAsync() =>
            Accounts(db.Users.Where(u => !u.Isdeleted && u.Passwordhash == null)).ToListAsync();

        public Task<List<SignInEventRow>> LatestAsync(int take, Guid? userId) =>
            db.SignInEvents.AsNoTracking()
                .Where(e => userId == null || e.Userid == userId)
                .OrderByDescending(e => e.Createdat).ThenByDescending(e => e.Id)
                .Take(take)
                .Select(e => new SignInEventRow(
                    e.Createdat,
                    e.Userid,
                    e.User == null ? null : e.User.Firstname + " " + e.User.Lastname,
                    e.User == null ? e.Email ?? string.Empty : e.User.Email,
                    e.Kind, e.Reason, e.Ipaddress, e.Useragent))
                .ToListAsync();

        public Task<int> DeleteOlderThanAsync(DateTime cutoff) =>
            // An event goes when it is old and either decides nothing, or a clearing event came after it.
            db.SignInEvents
                .Where(e => e.Createdat < cutoff)
                .Where(e => e.Userid == null
                    || !(Clears.Contains(e.Kind) || Locks.Contains(e.Kind) || e.Kind == SignInKind.Failed && e.Reason == SignInFailure.WrongPassword)
                    || db.SignInEvents.Any(c => c.Userid == e.Userid && Clears.Contains(c.Kind) && c.Createdat > e.Createdat))
                .ExecuteDeleteAsync();

        private static IQueryable<SignInAccount> Accounts(IQueryable<User> users) =>
            users.AsNoTracking().Select(u => new SignInAccount(u.Id, u.Email, u.Firstname, u.Lastname,
                u.Passwordhash, u.Securitystamp, u.Authenticatorkey, u.Recoverycodes, u.Isdeleted));
    }
}
