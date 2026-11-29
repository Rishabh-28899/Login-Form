
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using Writepad.Model;
using WritePad.DTOs;
using WritePad.Services;

namespace Token2Core.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class AttachmentsController : ControllerBase
    {
        private readonly IAttachmentService _attachmentService;
        private readonly ILogger<AttachmentsController> _logger;

        public AttachmentsController(
            IAttachmentService attachmentService,
            ILogger<AttachmentsController> logger)
        {
            _attachmentService = attachmentService;
            _logger = logger;
        }

        // GET USER ID FROM JWT
        private bool TryGetUserId(out int userId)
        {
            userId = 0;

            var userIdValue =
                User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

            var isValid = int.TryParse(userIdValue, out userId)
                          && userId > 0;

            if (!isValid)
            {
                _logger.LogWarning(
                    "Invalid or missing UserId in authentication token.");
            }

            return isValid;
        }

        // ==========================================
        // UPLOAD ATTACHMENT
        // POST: api/Attachments/{noteId}/upload
        // ==========================================
        [HttpPost("{noteId:int}/upload")]
        [RequestSizeLimit(11 * 1024 * 1024)]
        public async Task<IActionResult> Upload(
            int noteId,
            [FromForm] IFormFile file)
        {
            var cancellationToken = HttpContext.RequestAborted;

            if (!TryGetUserId(out int userId))
            {
                return Unauthorized(
                    ApiResponse<object>.FailureResponse(
                        "Invalid or missing user ID in token."));
            }

            try
            {
                var attachment =
                    await _attachmentService.UploadAsync(
                        noteId,
                        userId,
                        file,
                        cancellationToken);

                if (attachment == null)
                {
                    return NotFound(
                        ApiResponse<object>.FailureResponse(
                            "Note not found."));
                }

                var responseData = new
                {
                    attachment.Id,
                    attachment.NoteId,
                    attachment.FileName,
                    attachment.ContentType,
                    attachment.FileSize,
                    attachment.UploadedAt
                };

                return Ok(
                    ApiResponse<object>.SuccessResponse(
                        responseData,
                        "Attachment uploaded successfully."));
            }
            catch (ArgumentException ex)
            {
                _logger.LogWarning(
                    ex,
                    "Attachment upload validation failed. NoteId: {NoteId}, UserId: {UserId}",
                    noteId,
                    userId);

                return BadRequest(
                    ApiResponse<object>.FailureResponse(
                        ex.Message));
            }
        }

        // ==========================================
        // GET ATTACHMENTS FOR A NOTE
        // GET: api/Attachments/note/{noteId}
        // ==========================================
        [HttpGet("note/{noteId:int}")]
        public async Task<IActionResult> GetByNoteId(int noteId)
        {
            var cancellationToken = HttpContext.RequestAborted;

            if (!TryGetUserId(out int userId))
            {
                return Unauthorized(
                    ApiResponse<object>.FailureResponse(
                        "Invalid or missing user ID in token."));
            }

            var attachments =
                await _attachmentService.GetByNoteIdAsync(
                    noteId,
                    userId,
                    cancellationToken);

            if (attachments == null)
            {
                return NotFound(
                    ApiResponse<object>.FailureResponse(
                        "Note not found."));
            }

            var responseData = attachments.Select(attachment => new
            {
                attachment.Id,
                attachment.NoteId,
                attachment.FileName,
                attachment.ContentType,
                attachment.FileSize,
                attachment.UploadedAt
            }).ToList();

            return Ok(
                ApiResponse<object>.SuccessResponse(
                    responseData,
                    "Attachments retrieved successfully."));
        }

        // ==========================================
        // DOWNLOAD ATTACHMENT
        // GET: api/Attachments/{attachmentId}/download
        // ==========================================
        [HttpGet("{attachmentId:int}/download")]
        public async Task<IActionResult> Download(int attachmentId)
        {
            var cancellationToken = HttpContext.RequestAborted;

            if (!TryGetUserId(out int userId))
            {
                return Unauthorized(
                    ApiResponse<object>.FailureResponse(
                        "Invalid or missing user ID in token."));
            }

            var result =
                await _attachmentService.GetForDownloadAsync(
                    attachmentId,
                    userId,
                    cancellationToken);

            if (result == null)
            {
                return NotFound(
                    ApiResponse<object>.FailureResponse(
                        "Attachment not found."));
            }

            var attachment = result.Value.Attachment;
            var filePath = result.Value.FilePath;

            return PhysicalFile(
                filePath,
                attachment.ContentType,
                attachment.FileName,
                enableRangeProcessing: true);
        }

        // ==========================================
        // DELETE ATTACHMENT
        // DELETE: api/Attachments/{attachmentId}
        // ==========================================
        [HttpDelete("{attachmentId:int}")]
        public async Task<IActionResult> Delete(int attachmentId)
        {
            var cancellationToken = HttpContext.RequestAborted;

            if (!TryGetUserId(out int userId))
            {
                return Unauthorized(
                    ApiResponse<object>.FailureResponse(
                        "Invalid or missing user ID in token."));
            }

            var deleted =
                await _attachmentService.DeleteAsync(
                    attachmentId,
                    userId,
                    cancellationToken);

            if (!deleted)
            {
                return NotFound(
                    ApiResponse<object>.FailureResponse(
                        "Attachment not found."));
            }

            return Ok(
                ApiResponse<object>.SuccessResponse(
                    null,
                    "Attachment deleted successfully."));
        }
    }
}
