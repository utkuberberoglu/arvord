using App.Application;
using App.Application.Features.Chat;
using App.Application.Features.Projects;
using CleanApp.API.Controllers;
using Microsoft.AspNetCore.Mvc;

namespace App.API.Controllers
{
    /// <summary>
    /// A ticket of the work tracker, named by its key (ERP-12): its page, changing a field, taking a transition, its
    /// comments and attachments, removing it. Every change answers with the ticket as it is afterwards. Who may see
    /// and do what is decided by the service (ProjectAccess); the ticket itself is written through TicketBook.
    /// </summary>
    public class TicketsController(ITicketService tickets) : CustomBaseController
    {
        [HttpGet("{key}")]
        [ProducesResponseType(typeof(ServiceResult<TicketDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Get(string key) => CreateActionResult(await tickets.GetAsync(key));

        [HttpPut("{key}")]
        [ProducesResponseType(typeof(ServiceResult<TicketDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Set(string key, SetTicketFieldRequest request) => CreateActionResult(await tickets.SetAsync(key, request));

        [HttpPost("{key}/Transitions/{transitionId:guid}")]
        [ProducesResponseType(typeof(ServiceResult<TicketDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Move(string key, Guid transitionId) => CreateActionResult(await tickets.MoveAsync(key, transitionId));

        [HttpPost("{key}/Comments")]
        [ProducesResponseType(typeof(ServiceResult<TicketDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> AddComment(string key, SaveCommentRequest request) => CreateActionResult(await tickets.AddCommentAsync(key, request));

        [HttpPut("Comments/{commentId:guid}")]
        [ProducesResponseType(typeof(ServiceResult<TicketDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> EditComment(Guid commentId, SaveCommentRequest request) => CreateActionResult(await tickets.EditCommentAsync(commentId, request));

        [HttpDelete("Comments/{commentId:guid}")]
        [ProducesResponseType(typeof(ServiceResult<TicketDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> DeleteComment(Guid commentId) => CreateActionResult(await tickets.DeleteCommentAsync(commentId));

        [HttpPost("{key}/Files")]
        [ProducesResponseType(typeof(ServiceResult<TicketDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> AddFiles(string key, AddTicketFilesRequest request) => CreateActionResult(await tickets.AddFilesAsync(key, request));

        [HttpDelete("{key}/Files/{fileId:guid}")]
        [ProducesResponseType(typeof(ServiceResult<TicketDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> RemoveFile(string key, Guid fileId) => CreateActionResult(await tickets.RemoveFileAsync(key, fileId));

        [HttpPut("{key}/Labels")]
        [ProducesResponseType(typeof(ServiceResult<TicketDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> SetLabels(string key, SetLabelsRequest request) => CreateActionResult(await tickets.SetLabelsAsync(key, request));

        [HttpPost("{key}/Links")]
        [ProducesResponseType(typeof(ServiceResult<TicketDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> AddLink(string key, AddLinkRequest request) => CreateActionResult(await tickets.AddLinkAsync(key, request));

        [HttpDelete("{key}/Links/{linkId:guid}")]
        [ProducesResponseType(typeof(ServiceResult<TicketDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> RemoveLink(string key, Guid linkId) => CreateActionResult(await tickets.RemoveLinkAsync(key, linkId));

        [HttpPut("{key}/Watchers")]
        [ProducesResponseType(typeof(ServiceResult<TicketDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> SetWatchers(string key, SetWatchersRequest request) => CreateActionResult(await tickets.SetWatchersAsync(key, request));

        [HttpPost("{key}/Worklogs")]
        [ProducesResponseType(typeof(ServiceResult<TicketDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> LogWork(string key, LogWorkRequest request) => CreateActionResult(await tickets.LogWorkAsync(key, request));

        [HttpDelete("{key}/Worklogs/{worklogId:guid}")]
        [ProducesResponseType(typeof(ServiceResult<TicketDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> RemoveWorklog(string key, Guid worklogId) => CreateActionResult(await tickets.RemoveWorklogAsync(key, worklogId));

        [HttpPost("{key}/Copies")]
        [ProducesResponseType(typeof(ServiceResult<TicketCreatedDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Copy(string key) => CreateActionResult(await tickets.CopyAsync(key));

        [HttpPut("{key}/Versions")]
        [ProducesResponseType(typeof(ServiceResult<TicketDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> SetVersions(string key, SetTicketVersionsRequest request) => CreateActionResult(await tickets.SetVersionsAsync(key, request));

        [HttpPut("{key}/Components")]
        [ProducesResponseType(typeof(ServiceResult<TicketDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> SetComponents(string key, SetTicketIdsRequest request) => CreateActionResult(await tickets.SetComponentsAsync(key, request));

        [HttpPut("{key}/Vote")]
        [ProducesResponseType(typeof(ServiceResult<TicketDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Vote(string key, VoteRequest request) => CreateActionResult(await tickets.VoteAsync(key, request));

        [HttpPost("{key}/WebLinks")]
        [ProducesResponseType(typeof(ServiceResult<TicketDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> AddWebLink(string key, AddWebLinkRequest request) => CreateActionResult(await tickets.AddWebLinkAsync(key, request));

        [HttpDelete("{key}/WebLinks/{linkId:guid}")]
        [ProducesResponseType(typeof(ServiceResult<TicketDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> RemoveWebLink(string key, Guid linkId) => CreateActionResult(await tickets.RemoveWebLinkAsync(key, linkId));

        [HttpPost("Comments/{commentId:guid}/Reactions")]
        [ProducesResponseType(typeof(ServiceResult<TicketDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> React(Guid commentId, ReactRequest request) => CreateActionResult(await tickets.ReactAsync(commentId, request));

        [HttpGet("{key}/MoveForm")]
        [ProducesResponseType(typeof(ServiceResult<TicketMoveFormDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> MoveForm(string key) => CreateActionResult(await tickets.GetMoveFormAsync(key));

        [HttpPost("{key}/Move")]
        [ProducesResponseType(typeof(ServiceResult<TicketDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> MoveToProject(string key, MoveTicketRequest request) => CreateActionResult(await tickets.MoveToProjectAsync(key, request));

        [HttpDelete("{key}")]
        [ProducesResponseType(typeof(ServiceResult<TicketDeletedDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Delete(string key) => CreateActionResult(await tickets.DeleteAsync(key));
    }
}
