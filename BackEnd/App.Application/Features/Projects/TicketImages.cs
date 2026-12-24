using App.Application.Contracts.Persistence;
using App.Application.Features.Files;
using App.Domain.Entities;

namespace App.Application.Features.Projects
{
    /// <summary>
    /// The images a ticket's texts may show (RichText's image block): the ticket's own attachments that are pictures. The one
    /// place both writers ask it - TicketBook for the description, TicketService for the comments.
    /// </summary>
    public static class TicketImages
    {
        public static IReadOnlySet<Guid> Of(IGenericRepository<ProjectTicketFile> files, Guid ticketId) =>
            files.Where(f => f.Projectticketid == ticketId).Select(f => new { f.Fileid, f.File!.Contenttype }).ToList()
                .Where(f => FileTypes.IsImage(f.Contenttype)).Select(f => f.Fileid).ToHashSet();
    }
}
