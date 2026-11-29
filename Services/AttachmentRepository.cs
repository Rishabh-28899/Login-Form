
using Microsoft.EntityFrameworkCore;
using Token2Core.Data;
using Writepad.Model;

namespace WritePad.Services
{
    public class AttachmentRepository : IAttachmentRepository
    {
        private readonly TokenDbContext _context;

        public AttachmentRepository(TokenDbContext context)
        {
            _context = context;
        }

        public async Task AddAsync(
            NoteAttachment attachment,
            CancellationToken cancellationToken = default)
        {
            await _context.NoteAttachments.AddAsync(
                attachment,
                cancellationToken);
        }

        public async Task<List<NoteAttachment>> GetByNoteIdAsync(
            int noteId,
            CancellationToken cancellationToken = default)
        {
            return await _context.NoteAttachments
                .AsNoTracking()
                .Where(a => a.NoteId == noteId)
                .OrderByDescending(a => a.UploadedAt)
                .ToListAsync(cancellationToken);
        }

        public async Task<NoteAttachment?> GetByIdAndUserIdAsync(
            int attachmentId,
            int userId,
            CancellationToken cancellationToken = default)
        {
            return await _context.NoteAttachments
                .Include(a => a.Note)
                .FirstOrDefaultAsync(
                    a => a.Id == attachmentId
                         && a.Note.UserId == userId
                         && !a.Note.IsDeleted,
                    cancellationToken);
        }

        public async Task DeleteAsync(
            NoteAttachment attachment,
            CancellationToken cancellationToken = default)
        {
            _context.NoteAttachments.Remove(attachment);

            await Task.CompletedTask;
        }
    }
}
