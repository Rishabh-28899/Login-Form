
using Writepad.Model;

namespace WritePad.Services
{
    public interface IAttachmentService
    {
        Task<NoteAttachment?> UploadAsync(
            int noteId,
            int userId,
            IFormFile file,
            CancellationToken cancellationToken = default);

        Task<List<NoteAttachment>?> GetByNoteIdAsync(
            int noteId,
            int userId,
            CancellationToken cancellationToken = default);

        Task<(NoteAttachment Attachment, string FilePath)?>
            GetForDownloadAsync(
                int attachmentId,
                int userId,
                CancellationToken cancellationToken = default);

        Task<bool> DeleteAsync(
            int attachmentId,
            int userId,
            CancellationToken cancellationToken = default);
    }
}
