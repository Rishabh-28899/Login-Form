
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Writepad.Model;

namespace WritePad.Services
{
    public class AttachmentService : IAttachmentService
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly IWebHostEnvironment _environment;
        private readonly ILogger<AttachmentService> _logger;

        private const long MaxFileSize = 10 * 1024 * 1024; // 10 MB

        private static readonly HashSet<string> AllowedExtensions =
            new(StringComparer.OrdinalIgnoreCase)
            {
                ".pdf",
                ".png",
                ".jpg",
                ".jpeg",
                ".gif",
                ".txt",
                ".doc",
                ".docx",
                ".xls",
                ".xlsx",
                ".ppt",
                ".pptx",
                ".csv"
            };

        private string StoragePath =>
            Path.Combine(
                _environment.ContentRootPath,
                "App_Data",
                "Attachments");

        public AttachmentService(
            IUnitOfWork unitOfWork,
            IWebHostEnvironment environment,
            ILogger<AttachmentService> logger)
        {
            _unitOfWork = unitOfWork;
            _environment = environment;
            _logger = logger;
        }

        // UPLOAD ATTACHMENT
        public async Task<NoteAttachment?> UploadAsync(
            int noteId,
            int userId,
            IFormFile file,
            CancellationToken cancellationToken = default)
        {
            // Validate file
            if (file == null || file.Length == 0)
            {
                throw new ArgumentException(
                    "Please select a valid file.");
            }

            if (file.Length > MaxFileSize)
            {
                throw new ArgumentException(
                    "File size cannot exceed 10 MB.");
            }

            var extension =
                Path.GetExtension(file.FileName).ToLowerInvariant();

            if (string.IsNullOrWhiteSpace(extension) ||
                !AllowedExtensions.Contains(extension))
            {
                throw new ArgumentException(
                    "This file type is not allowed.");
            }

            // Verify note ownership and ensure note is active
            var note = await _unitOfWork.Notes
                .GetByIdAndUserIdAsync(
                    noteId,
                    userId,
                    cancellationToken);

            if (note == null)
            {
                _logger.LogWarning(
                    "Attachment upload failed. NoteId: {NoteId}, UserId: {UserId}",
                    noteId,
                    userId);

                return null;
            }

            // Generate unique physical file name
            var storedFileName =
                $"{Guid.NewGuid():N}{extension}";

            Directory.CreateDirectory(StoragePath);

            var filePath = Path.Combine(
                StoragePath,
                storedFileName);

            try
            {
                // Save physical file
                await using (var fileStream = new FileStream(
                    filePath,
                    FileMode.CreateNew,
                    FileAccess.Write,
                    FileShare.None,
                    bufferSize: 81920,
                    useAsync: true))
                {
                    await file.CopyToAsync(
                        fileStream,
                        cancellationToken);
                }

                // Create attachment metadata
                var attachment = new NoteAttachment
                {
                    NoteId = noteId,
                    FileName = Path.GetFileName(file.FileName),
                    StoredFileName = storedFileName,

                    // Determine MIME type from extension.
                    // Do not trust the MIME type sent by Postman/client.
                    ContentType = GetSafeContentType(extension),

                    FileSize = file.Length,
                    UploadedAt = DateTime.UtcNow
                };

                await _unitOfWork.Attachments.AddAsync(
                    attachment,
                    cancellationToken);

                await _unitOfWork.SaveChangesAsync(
                    cancellationToken);

                _logger.LogInformation(
                    "Attachment uploaded. AttachmentId: {AttachmentId}, NoteId: {NoteId}, UserId: {UserId}",
                    attachment.Id,
                    noteId,
                    userId);

                return attachment;
            }
            catch
            {
                // Remove physical file if database operation fails
                if (File.Exists(filePath))
                {
                    File.Delete(filePath);
                }

                throw;
            }
        }

        // GET ATTACHMENTS FOR A NOTE
        public async Task<List<NoteAttachment>?> GetByNoteIdAsync(
            int noteId,
            int userId,
            CancellationToken cancellationToken = default)
        {
            // Verify note ownership
            var note = await _unitOfWork.Notes
                .GetByIdAndUserIdAsync(
                    noteId,
                    userId,
                    cancellationToken);

            if (note == null)
            {
                _logger.LogWarning(
                    "Attachment listing failed. NoteId: {NoteId}, UserId: {UserId}",
                    noteId,
                    userId);

                return null;
            }

            return await _unitOfWork.Attachments
                .GetByNoteIdAsync(
                    noteId,
                    cancellationToken);
        }

        // GET ATTACHMENT FOR AUTHORIZED DOWNLOAD
        public async Task<(NoteAttachment Attachment, string FilePath)?>
            GetForDownloadAsync(
                int attachmentId,
                int userId,
                CancellationToken cancellationToken = default)
        {
            var attachment = await _unitOfWork.Attachments
                .GetByIdAndUserIdAsync(
                    attachmentId,
                    userId,
                    cancellationToken);

            if (attachment == null)
            {
                _logger.LogWarning(
                    "Attachment download denied or not found. AttachmentId: {AttachmentId}, UserId: {UserId}",
                    attachmentId,
                    userId);

                return null;
            }

            var filePath = Path.Combine(
                StoragePath,
                attachment.StoredFileName);

            if (!File.Exists(filePath))
            {
                _logger.LogWarning(
                    "Physical attachment file not found. AttachmentId: {AttachmentId}",
                    attachmentId);

                return null;
            }

            return (attachment, filePath);
        }

        // DELETE ATTACHMENT
        public async Task<bool> DeleteAsync(
            int attachmentId,
            int userId,
            CancellationToken cancellationToken = default)
        {
            var attachment = await _unitOfWork.Attachments
                .GetByIdAndUserIdAsync(
                    attachmentId,
                    userId,
                    cancellationToken);

            if (attachment == null)
            {
                _logger.LogWarning(
                    "Attachment deletion failed. AttachmentId: {AttachmentId}, UserId: {UserId}",
                    attachmentId,
                    userId);

                return false;
            }

            var filePath = Path.Combine(
                StoragePath,
                attachment.StoredFileName);

            // Delete metadata from database
            await _unitOfWork.Attachments.DeleteAsync(
                attachment,
                cancellationToken);

            await _unitOfWork.SaveChangesAsync(
                cancellationToken);

            // Delete physical file after database save
            if (File.Exists(filePath))
            {
                File.Delete(filePath);
            }

            _logger.LogInformation(
                "Attachment deleted. AttachmentId: {AttachmentId}, UserId: {UserId}",
                attachmentId,
                userId);

            return true;
        }

        // GET SAFE MIME TYPE
        private static string GetSafeContentType(string extension)
        {
            return extension.ToLowerInvariant() switch
            {
                ".pdf" => "application/pdf",
                ".png" => "image/png",
                ".jpg" or ".jpeg" => "image/jpeg",
                ".gif" => "image/gif",
                ".txt" => "text/plain",
                ".doc" => "application/msword",
                ".docx" => "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
                ".xls" => "application/vnd.ms-excel",
                ".xlsx" => "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                ".ppt" => "application/vnd.ms-powerpoint",
                ".pptx" => "application/vnd.openxmlformats-officedocument.presentationml.presentation",
                ".csv" => "text/csv",
                _ => "application/octet-stream"
            };
        }
    }
}
