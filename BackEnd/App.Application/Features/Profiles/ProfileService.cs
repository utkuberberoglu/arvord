using App.Application.Contracts.Persistence;
using App.Application.Features.Access;
using App.Application.Features.Files;
using App.Application.Features.Realtime;
using App.Application.Texts;
using App.Domain.Entities;
using App.Domain.Options;
using Microsoft.Extensions.Options;
using System.Net;

namespace App.Application.Features.Profiles
{
    /// <summary>The picture a person chose on their Profile: a file they uploaded (POST api/Files).</summary>
    public record SetPhotoRequest
    {
        public Guid FileId { get; set; }
    }

    /// <summary>
    /// Everyone's picture (user decision 2026-10-29) - the one list every screen, web and phone, draws avatars from: the
    /// people who have one, each with its lasting link; the others show their initials.
    /// </summary>
    public record PeoplePhotosDto
    {
        public List<PersonPhotoDto> Photos { get; set; } = new();
    }

    public record PersonPhotoDto
    {
        public Guid UserId { get; set; }
        public string Url { get; set; } = string.Empty;
    }

    public interface IProfileService
    {
        Task<ServiceResult<PeoplePhotosDto>> PhotosAsync();

        /// <summary>The caller's own picture; the answer is everyone's, with the new one.</summary>
        Task<ServiceResult<PeoplePhotosDto>> SetPhotoAsync(SetPhotoRequest request);

        Task<ServiceResult<PeoplePhotosDto>> RemovePhotoAsync();
    }

    /// <summary>
    /// A person's own profile (user decision 2026-10-29): their picture - set and removed only by them; their password and
    /// two-step sign-in are the Auth service's, the name, e-mail and position the organization's. A new picture is told to
    /// everyone ("person.photo" { userId }: screens fetch the list again); the one it replaced goes (IFileCleanup).
    /// </summary>
    public sealed class ProfileService(
        ICurrentUser currentUser,
        IUserRepository users,
        IGenericRepository<UploadedFile> files,
        IFileLinks links,
        IFileCleanup cleanup,
        IRealtime realtime,
        IOptions<FileOption> options,
        IUnitOfWork unitOfWork) : IProfileService
    {
        public const string PhotoNews = "person.photo";

        public async Task<ServiceResult<PeoplePhotosDto>> PhotosAsync() => ServiceResult<PeoplePhotosDto>.Success(await EveryoneAsync());

        public async Task<ServiceResult<PeoplePhotosDto>> SetPhotoAsync(SetPhotoRequest request)
        {
            if (await MeAsync() is not { } user)
                return ServiceResult<PeoplePhotosDto>.Fail(Text.Of("common.signIn"), HttpStatusCode.Forbidden);
            var file = await files.GetByIdAsync(request.FileId);
            if (file is null || file.Actorid != user.Id)
                return ServiceResult<PeoplePhotosDto>.Fail(Text.Of("profiles.uploadFirst"));
            if (!FileTypes.IsImage(file.Contenttype))
                return ServiceResult<PeoplePhotosDto>.Fail(Text.Of("profiles.pictureType"));
            var max = options.Value.PhotoMaxBytes;
            if (file.Size > max)
                return ServiceResult<PeoplePhotosDto>.Fail(Text.Of("profiles.pictureTooLarge", new { size = $"{max / 1024 / 1024.0:0.#}" }));
            return await ChangeAsync(user, file.Id);
        }

        public async Task<ServiceResult<PeoplePhotosDto>> RemovePhotoAsync() =>
            await MeAsync() is { } user
                ? await ChangeAsync(user, null)
                : ServiceResult<PeoplePhotosDto>.Fail(Text.Of("common.signIn"), HttpStatusCode.Forbidden);

        private async Task<User?> MeAsync() =>
            currentUser.UserId is Guid id && await users.GetByIdAsync(id) is { Isdeleted: false } user ? user : null;

        private async Task<ServiceResult<PeoplePhotosDto>> ChangeAsync(User user, Guid? photo)
        {
            var replaced = user.Photofileid;
            if (replaced != photo)
            {
                user.Photofileid = photo;
                users.Update(user);
                await unitOfWork.SaveChangesAsync();
                if (replaced is Guid old)
                    await cleanup.ForgetAsync([old]);
                realtime.Send(users.Where(u => !u.Isdeleted).Select(u => u.Id).ToList(), new RealtimeEvent(PhotoNews, new { userId = user.Id }));
            }
            return ServiceResult<PeoplePhotosDto>.Success(await EveryoneAsync());
        }

        private async Task<PeoplePhotosDto> EveryoneAsync() => new()
        {
            Photos =
            [
                .. (await users.PhotosAsync()).Select(p => new PersonPhotoDto { UserId = p.Key, Url = links.PhotoUrlOf(p.Value) }),
                new PersonPhotoDto { UserId = Actor.AssistantId, Url = AssistantPicture }
            ]
        };

        // The assistant's picture: a drawing of the product's, beside its pages. A PNG: the phone's images draw no SVG.
        private const string AssistantPicture = "/assistant.png";
    }
}
