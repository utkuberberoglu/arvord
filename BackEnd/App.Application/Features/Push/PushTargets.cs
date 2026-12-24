using App.Application.Contracts.Persistence;
using App.Domain.Entities;
using App.Domain.Enums;
using App.Domain.Options;
using Microsoft.Extensions.Options;
using System.Security.Cryptography;
using System.Text;

namespace App.Application.Features.Push
{
    /// <summary>A phone to push to: whose, which service, its token.</summary>
    public sealed record PushTarget(Guid UserId, DevicePlatform Platform, string Token);

    /// <summary>
    /// Which phones count (the one place for it): the person is not deleted, the row was written under their current
    /// security stamp (not before a "sign out everywhere" or a password change), and the app wrote it within
    /// Auth:RefreshDays (after that its session has ended). A row that no longer counts is deleted on the way.
    /// </summary>
    public interface IPushTargets
    {
        Task<List<PushTarget>> OfAsync(IReadOnlyCollection<Guid> userIds, DateTime now);

        /// <summary>Apple or Google said the token is no longer an app's: its row goes.</summary>
        Task ForgetAsync(string token);
    }

    public sealed class PushTargets(
        IGenericRepository<UserDevice> deviceRepository,
        IUserRepository userRepository,
        IOptions<AuthOption> options,
        IUnitOfWork unitOfWork) : IPushTargets
    {
        /// <summary>What a device row keeps of the person's stamp: its SHA-256, so the stamp itself is in one place only.</summary>
        public static string StampHashOf(string stamp) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(stamp)));

        public async Task<List<PushTarget>> OfAsync(IReadOnlyCollection<Guid> userIds, DateTime now)
        {
            if (userIds.Count == 0)
                return [];
            var devices = deviceRepository.Where(d => userIds.Contains(d.Userid)).ToList();
            if (devices.Count == 0)
                return [];
            var owners = devices.Select(d => d.Userid).Distinct().ToList();
            var people = userRepository.Where(u => owners.Contains(u.Id)).ToDictionary(u => u.Id);
            var since = now.AddDays(-options.Value.RefreshDays);
            var counting = new List<PushTarget>();
            foreach (var device in devices)
            {
                if (people.TryGetValue(device.Userid, out var person) && !person.Isdeleted
                    && device.Stamphash == StampHashOf(person.Securitystamp) && (device.Updatedat ?? device.Createdat) >= since)
                    counting.Add(new PushTarget(device.Userid, device.Platform, device.Token));
                else
                    deviceRepository.Delete(device);
            }
            if (counting.Count < devices.Count)
                await unitOfWork.SaveChangesAsync();
            return counting;
        }

        public async Task ForgetAsync(string token)
        {
            if (deviceRepository.Where(d => d.Token == token).FirstOrDefault() is { } device)
            {
                deviceRepository.Delete(device);
                await unitOfWork.SaveChangesAsync();
            }
        }
    }
}
