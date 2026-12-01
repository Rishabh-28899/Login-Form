
using WritePad.Model;
using Writepad.Model;
using WritePad.DTOs;

namespace WritePad.Services
{
    public interface INotesService
    {
        Task<Note> CreateNoteAsync(
            CreateNoteRequest request,
            int userId,
            CancellationToken cancellationToken = default);

        Task<List<Note>> GetMyNotesAsync(
            int userId,
            CancellationToken cancellationToken = default);

        // Recycle Bin
        Task<List<Note>> GetRecycleBinNotesAsync(
            int userId,
            CancellationToken cancellationToken = default);

        Task<bool> RestoreNoteAsync(
            int id,
            int userId,
            CancellationToken cancellationToken = default);

        Task<bool> PermanentDeleteNoteAsync(
            int id,
            int userId,
            CancellationToken cancellationToken = default);

        // Pagination
        Task<PagedResponse<NoteResponseDto>> GetMyNotesPagedAsync(
            int userId,
            int pageNumber,
            int pageSize,
            CancellationToken cancellationToken = default);

        // Search, Filter and Pagination
        Task<PagedResponse<NoteResponseDto>> SearchMyNotesPagedAsync(
            int userId,
            string? searchTerm,
            string? topic,
            int pageNumber,
            int pageSize,
            CancellationToken cancellationToken = default);

        // Get Note
        Task<Note?> GetNoteAsync(
            int id,
            int userId,
            CancellationToken cancellationToken = default);

        // Update Note
        Task<bool> UpdateNoteAsync(
            int id,
            UpdateNoteRequest request,
            int userId,
            CancellationToken cancellationToken = default);

        // Pin and Favourite
        Task<bool> TogglePinAsync(
            int id,
            int userId,
            CancellationToken cancellationToken = default);

        Task<bool> ToggleFavouriteAsync(
            int id,
            int userId,
            CancellationToken cancellationToken = default);

        // Soft Delete
        Task<bool> DeleteNoteAsync(
            int id,
            int userId,
            CancellationToken cancellationToken = default);

        // Audit Logs
        Task<List<AuditLogDto>> GetMyAuditLogsAsync(
            int userId,
            CancellationToken cancellationToken = default);
    }
}
