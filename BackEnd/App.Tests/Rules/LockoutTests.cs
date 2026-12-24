using App.Application.Features.Auth;
using App.Domain.Entities;
using App.Domain.Enums;
using App.Domain.Options;

namespace App.Tests.Rules
{
    /// <summary>
    /// Sign-in lockout (user decision 2026-10-27; BackEnd/CLAUDE.md "Sign-in", release note): 4 wrong passwords in a row lock
    /// for 15 minutes, every time the same - no lockout lasts until an administrator unlocks (owner, 2026-12-23); a wrong
    /// two-step code counts like a wrong password; counting starts again after a sign-in, an unlock or a password set.
    /// </summary>
    public sealed class LockoutTests
    {
        private static readonly DateTime T = new(2026, 11, 3, 10, 0, 0, DateTimeKind.Utc);
        private static readonly AuthOption Defaults = new();

        private static SignInEvent Wrong(DateTime at) => new() { Kind = SignInKind.Failed, Reason = SignInFailure.WrongPassword, Createdat = at };

        private static SignInEvent Event(SignInKind kind, DateTime at, SignInFailure? reason = null) => new() { Kind = kind, Reason = reason, Createdat = at };

        private static List<SignInEvent> WrongTimes(int count, DateTime from) =>
            Enumerable.Range(0, count).Select(i => Wrong(from.AddSeconds(i))).ToList();

        [Fact]
        public void The_documented_defaults_are_four_attempts_fifteen_minutes()
        {
            Assert.Equal(4, Defaults.LockoutAttempts);
            Assert.Equal(15, Defaults.LockoutMinutes);
        }

        [Fact]
        public void Three_wrong_passwords_do_not_lock() =>
            Assert.False(Lockout.Locks(WrongTimes(3, T), Defaults));

        [Fact]
        public void The_fourth_wrong_password_in_a_row_locks() =>
            Assert.True(Lockout.Locks(WrongTimes(4, T), Defaults));

        [Fact]
        public void A_lock_lasts_fifteen_minutes_then_the_person_may_try_again()
        {
            var events = WrongTimes(4, T);
            events.Add(Event(SignInKind.LockedOut, T.AddSeconds(4)));
            Assert.Equal(T.AddSeconds(4).AddMinutes(15), Lockout.Until(events, Defaults, T.AddMinutes(14)));
            Assert.Null(Lockout.Until(events, Defaults, T.AddMinutes(16)));
        }

        [Fact]
        public void Counting_starts_again_after_a_lockout()
        {
            var events = WrongTimes(4, T);
            events.Add(Event(SignInKind.LockedOut, T.AddSeconds(4)));
            events.AddRange(WrongTimes(3, T.AddMinutes(20)));
            Assert.False(Lockout.Locks(events, Defaults));
        }

        [Fact]
        public void Every_lockout_ends_after_fifteen_minutes_however_many_came_before()
        {
            var events = new List<SignInEvent>();
            for (var round = 0; round < 20; round++)
            {
                var from = T.AddHours(round);
                events.AddRange(WrongTimes(3, from));
                Assert.False(Lockout.Locks(events, Defaults));
                events.Add(Wrong(from.AddSeconds(3)));
                Assert.True(Lockout.Locks(events, Defaults));
                events.Add(Event(SignInKind.LockedOut, from.AddSeconds(4)));
                Assert.Equal(from.AddSeconds(4).AddMinutes(15), Lockout.Until(events, Defaults, from.AddMinutes(1)));
                Assert.Null(Lockout.Until(events, Defaults, from.AddMinutes(16)));
            }
        }

        [Fact]
        public void A_person_stopped_before_2026_12_23_may_try_again_like_after_any_lockout()
        {
            var events = WrongTimes(4, T);
            events.Add(Event(SignInKind.Stopped, T.AddSeconds(4)));
            Assert.Equal(T.AddSeconds(4).AddMinutes(15), Lockout.Until(events, Defaults, T.AddMinutes(1)));
            Assert.Null(Lockout.Until(events, Defaults, T.AddMinutes(16)));
            events.AddRange(WrongTimes(3, T.AddDays(1)));
            Assert.False(Lockout.Locks(events, Defaults));
        }

        [Fact]
        public void A_wrong_two_step_code_counts_like_a_wrong_password()
        {
            var events = WrongTimes(2, T);
            events.Add(Event(SignInKind.TwoFactorFailed, T.AddSeconds(5)));
            events.Add(Event(SignInKind.TwoFactorFailed, T.AddSeconds(6)));
            Assert.True(Lockout.Locks(events, Defaults));
        }

        [Theory]
        [InlineData(SignInFailure.UnknownEmail)]
        [InlineData(SignInFailure.NoPassword)]
        [InlineData(SignInFailure.Removed)]
        [InlineData(SignInFailure.TooMany)]
        public void A_refusal_for_another_reason_does_not_count(SignInFailure reason)
        {
            var events = Enumerable.Range(0, 10).Select(i => Event(SignInKind.Failed, T.AddSeconds(i), reason)).ToList();
            Assert.False(Lockout.Locks(events, Defaults));
        }

        [Theory]
        [InlineData(SignInKind.SignedIn)]
        [InlineData(SignInKind.Unlocked)]
        [InlineData(SignInKind.PasswordSet)]
        [InlineData(SignInKind.PasswordReset)]
        [InlineData(SignInKind.PasswordChanged)]
        public void Counting_starts_again_after_a_sign_in_an_unlock_or_a_new_password(SignInKind kind) =>
            Assert.Contains(kind, Lockout.Clears);

        [Fact]
        public void A_wrong_password_does_not_clear_the_count() =>
            Assert.DoesNotContain(SignInKind.Failed, Lockout.Clears);
    }
}
