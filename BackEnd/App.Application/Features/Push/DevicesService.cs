using App.Application.Contracts.Persistence;
using App.Application.Features.Access;
using App.Application.Features.Assignments;
using App.Application.Features.Chat;
using App.Application.Features.Notifications;
using App.Application.Texts;
using App.Domain.Entities;
using App.Domain.Enums;
using System.Net;

namespace App.Application.Features.Push
{
    /// <summary>A phone's push token, as its app writes it after every sign-in and start (PUT api/Me/Devices).</summary>
    public record RegisterDeviceRequest(string? Platform, string? Token, string? AppVersion);

    /// <summary>The number on the app's icon: the menu's Chat badge + unread notifications + tasks waiting for the person.</summary>
    public record AppBadgeDto
    {
        public int Count { get; set; }
        public int Chat { get; set; }
        public int Notifications { get; set; }
        public int Tasks { get; set; }
    }

    /// <summary>
    /// The person's own phones (user decision 2026-10-28): the app writes its push token after every sign-in and start,
    /// and removes it when it signs out; a test push says whether pushes reach this phone. Which rows count is
    /// PushTargets'.
    /// </summary>
    public interface IDevicesService
    {
        Task<ServiceResult> RegisterAsync(RegisterDeviceRequest request);
        Task<ServiceResult> RemoveAsync(string token);
        Task<ServiceResult> TestAsync();
    }

    public sealed class DevicesService(
        ICurrentUser currentUser,
        IUserRepository userRepository,
        IGenericRepository<UserDevice> deviceRepository,
        IPush push,
        IUnitOfWork unitOfWork) : IDevicesService
    {
        private const int MaxTokenLength = 400;
        private const int MaxVersionLength = 40;

        public async Task<ServiceResult> RegisterAsync(RegisterDeviceRequest request)
        {
            if (await CallerAsync() is not { } user)
                return ServiceResult.Fail(Text.Of("common.signIn"), HttpStatusCode.Unauthorized);
            if (!Enum.TryParse<DevicePlatform>(request.Platform, ignoreCase: true, out var platform) || !Enum.IsDefined(platform))
                return ServiceResult.Fail(Text.Of("push.platform"));
            var token = request.Token?.Trim();
            if (string.IsNullOrEmpty(token) || token.Length > MaxTokenLength)
                return ServiceResult.Fail(Text.Of("push.tokenMissing"));
            var version = request.AppVersion?.Trim() is { Length: > 0 } given ? given[..Math.Min(given.Length, MaxVersionLength)] : null;

            // One row per token: a phone signed in as someone else now is theirs.
            var device = deviceRepository.Where(d => d.Token == token).FirstOrDefault();
            var stamp = PushTargets.StampHashOf(user.Securitystamp);
            if (device is null)
                await deviceRepository.AddAsync(new UserDevice
                {
                    Id = Guid.NewGuid(),
                    Userid = user.Id,
                    Platform = platform,
                    Token = token,
                    Stamphash = stamp,
                    Appversion = version
                });
            else
            {
                device.Userid = user.Id;
                device.Platform = platform;
                device.Stamphash = stamp;
                device.Appversion = version;
                // The whole row is written, so UpdatedAt says when the app last wrote it (PushTargets).
                deviceRepository.Update(device);
            }
            await unitOfWork.SaveChangesAsync();
            return ServiceResult.Success(HttpStatusCode.NoContent);
        }

        public async Task<ServiceResult> RemoveAsync(string token)
        {
            if (await CallerAsync() is not { } user)
                return ServiceResult.Fail(Text.Of("common.signIn"), HttpStatusCode.Unauthorized);
            if (deviceRepository.Where(d => d.Token == token && d.Userid == user.Id).FirstOrDefault() is { } device)
            {
                deviceRepository.Delete(device);
                await unitOfWork.SaveChangesAsync();
            }
            return ServiceResult.Success(HttpStatusCode.NoContent);
        }

        public async Task<ServiceResult> TestAsync()
        {
            if (await CallerAsync() is not { } user)
                return ServiceResult.Fail(Text.Of("common.signIn"), HttpStatusCode.Unauthorized);
            if (!push.IsOn)
                return ServiceResult.Fail(Text.Of("push.notSending"), HttpStatusCode.Conflict);
            if (!deviceRepository.Where(d => d.Userid == user.Id).Any())
                return ServiceResult.Fail(Text.Of("push.noPhone"), HttpStatusCode.Conflict);
            push.Tell([user.Id], PushNotes.TestNote());
            return ServiceResult.Success(HttpStatusCode.NoContent);
        }

        private async Task<User?> CallerAsync() =>
            currentUser.UserId is Guid id && await userRepository.GetByIdAsync(id) is { Isdeleted: false } user ? user : null;
    }

    public interface IAppBadgeService
    {
        Task<ServiceResult<AppBadgeDto>> GetAsync();
    }

    /// <summary>The app's badge, from the same rules as the screens' badges (one place each; this only adds them up).</summary>
    public sealed class AppBadgeService(
        ICurrentUser currentUser,
        IChatService chat,
        INotificationService notifications,
        ITaskPeople taskPeople) : IAppBadgeService
    {
        public async Task<ServiceResult<AppBadgeDto>> GetAsync()
        {
            if (currentUser.UserId is not Guid id)
                return ServiceResult<AppBadgeDto>.Fail(Text.Of("common.signIn"), HttpStatusCode.Unauthorized);
            var chatBadge = await chat.BadgeAsync();
            var noticeBadge = await notifications.BadgeAsync();
            var badge = new AppBadgeDto
            {
                Chat = chatBadge.Issuccess ? chatBadge.Data.Count : 0,
                Notifications = noticeBadge.Issuccess ? noticeBadge.Data.Count : 0,
                Tasks = await taskPeople.WaitingForAsync(id, DateTime.UtcNow)
            };
            badge.Count = badge.Chat + badge.Notifications + badge.Tasks;
            return ServiceResult<AppBadgeDto>.Success(badge);
        }
    }
}
