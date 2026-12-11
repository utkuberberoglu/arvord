using App.Application.Features.Auth;
using App.Domain.Entities;
using App.Domain.Enums;
using App.Domain.Options;

namespace App.Tests.Rules
{
    /// <summary>
    /// Sign-in lockout (user decision 2026-10-27; BackEnd/CLAUDE.md "Sign-in", release note): 4 wrong passwords in a row lock
    /// for 15 minutes; after 3 lockouts the next lockout stops the person until an administrator unlocks; a wrong two-step
    /// code counts like a wrong password; counting starts again after a sign-in, an unlock or a password set.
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
        public void The_documented_defaults_are_four_attempts_fifteen_minutes_three_lockouts()
        {
            Assert.Equal(4, Defaults.LockoutAttempts);
            Assert.Equal(15, Defaults.LockoutMinutes);
            Assert.Equal(3, Defaults.LockoutsBeforeStop);
        }

        [Fact]
        public void Three_wrong_passwords_do_not_lock() =>
            Assert.Null(Lockout.After(WrongTimes(3, T), Defaults));

        [Fact]
        public void The_fourth_wrong_password_in_a_row_locks() =>
            Assert.Equal(SignInKind.LockedOut, Lockout.After(WrongTimes(4, T), Defaults));

        [Fact]
        public void A_lock_lasts_fifteen_minutes_then_the_person_may_try_again()
        {
            var events = WrongTimes(4, T);
            events.Add(Event(SignInKind.LockedOut, T.AddSeconds(4)));
            var during = Lockout.Of(events, Defaults, T.AddMinutes(14));
            Assert.Equal(LockState.Locked, during.State);
            Assert.Equal(T.AddSeconds(4).AddMinutes(15), during.Until);
            Assert.Equal(LockState.Open, Lockout.Of(events, Defaults, T.AddMinutes(16)).State);
        }

        [Fact]
        public void Counting_starts_again_after_a_lockout()
        {
            var events = WrongTimes(4, T);
            events.Add(Event(SignInKind.LockedOut, T.AddSeconds(4)));
            events.AddRange(WrongTimes(3, T.AddMinutes(20)));
            Assert.Null(Lockout.After(events, Defaults));
        }

        [Fact]
        public void After_three_lockouts_the_next_lockout_stops_the_person()
        {
            var events = new List<SignInEvent>();
            for (var round = 0; round < 3; round++)
            {
                events.AddRange(WrongTimes(4, T.AddHours(round)));
                events.Add(Event(SignInKind.LockedOut, T.AddHours(round).AddMinutes(1)));
            }
            Assert.Null(Lockout.After(events.Concat(WrongTimes(3, T.AddHours(5))).ToList(), Defaults));
            Assert.Equal(SignInKind.Stopped, Lockout.After(events.Concat(WrongTimes(4, T.AddHours(5))).ToList(), Defaults));
        }

        [Fact]
        public void A_stopped_person_stays_stopped_however_long_it_has_been()
        {
            var events = new List<SignInEvent> { Event(SignInKind.Stopped, T) };
            var status = Lockout.Of(events, Defaults, T.AddYears(1));
            Assert.Equal(LockState.Stopped, status.State);
            Assert.Null(status.Until);
        }

        [Fact]
        public void A_wrong_two_step_code_counts_like_a_wrong_password()
        {
            var events = WrongTimes(2, T);
            events.Add(Event(SignInKind.TwoFactorFailed, T.AddSeconds(5)));
            events.Add(Event(SignInKind.TwoFactorFailed, T.AddSeconds(6)));
            Assert.Equal(SignInKind.LockedOut, Lockout.After(events, Defaults));
        }

        [Theory]
        [InlineData(SignInFailure.UnknownEmail)]
        [InlineData(SignInFailure.NoPassword)]
        [InlineData(SignInFailure.Removed)]
        [InlineData(SignInFailure.TooMany)]
        public void A_refusal_for_another_reason_does_not_count(SignInFailure reason)
        {
            var events = Enumerable.Range(0, 10).Select(i => Event(SignInKind.Failed, T.AddSeconds(i), reason)).ToList();
            Assert.Null(Lockout.After(events, Defaults));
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
