
using Writepad.Model;

namespace WritePad.Services
{
    public interface IAttachmentRepository
    {
        Task AddAsync(
            NoteAttachment attachment,
            CancellationToken cancellationToken = default);

        Task<List<NoteAttachment>> GetByNoteIdAsync(
            int noteId,
            CancellationToken cancellationToken = default);

        Task<NoteAttachment?> GetByIdAndUserIdAsync(
            int attachmentId,
            int userId,
            CancellationToken cancellationToken = default);

        Task DeleteAsync(
            NoteAttachment attachment,
            CancellationToken cancellationToken = default);
    }
}

