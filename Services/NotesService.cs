
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Logging;
using WritePad.Model;
using Writepad.Model;
using WritePad.DTOs;

namespace WritePad.Services
{
    public class NotesService : INotesService
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ILogger<NotesService> _logger;
        private readonly IWebHostEnvironment _environment;

        public NotesService(
            IUnitOfWork unitOfWork,
            ILogger<NotesService> logger,
            IWebHostEnvironment environment)
        {
            _unitOfWork = unitOfWork;
            _logger = logger;
            _environment = environment;
        }

        // CREATE NOTE
        public async Task<Note> CreateNoteAsync(
            CreateNoteRequest request,
            int userId,
            CancellationToken cancellationToken = default)
        {
            var note = new Note
            {
                Title = request.Title,
                Content = request.Content,
                Topic = request.Topic,
                CreatedAt = DateTime.UtcNow,
                UserId = userId,
                IsPinned = false,
                IsFavourite = false,
                IsDeleted = false,
                DeletedAt = null
            };

            await _unitOfWork.Notes.CreateAsync(
                note, cancellationToken);

            await _unitOfWork.SaveChangesAsync(cancellationToken);

            _logger.LogInformation(
                "Note created. NoteId: {NoteId}, UserId: {UserId}",
                note.Id, userId);

            return note;
        }

        // GET ALL ACTIVE NOTES FOR CURRENT USER
        public async Task<List<Note>> GetMyNotesAsync(
            int userId,
            CancellationToken cancellationToken = default)
        {
            var notes = await _unitOfWork.Notes
                .GetByUserIdAsync(userId, cancellationToken);

            _logger.LogInformation(
                "Retrieved {Count} notes for UserId: {UserId}",
                notes.Count, userId);

            return notes;
        }

        // GET DELETED NOTES - RECYCLE BIN
        public async Task<List<Note>> GetRecycleBinNotesAsync(
            int userId,
            CancellationToken cancellationToken = default)
        {
            var notes = await _unitOfWork.Notes
                .GetDeletedByUserIdAsync(userId, cancellationToken);

            _logger.LogInformation(
                "Retrieved {Count} deleted notes for UserId: {UserId}",
                notes.Count, userId);

            return notes;
        }

        // RESTORE NOTE FROM RECYCLE BIN
        public async Task<bool> RestoreNoteAsync(
            int id,
            int userId,
            CancellationToken cancellationToken = default)
        {
            var note = await _unitOfWork.Notes
                .GetDeletedByIdAndUserIdAsync(
                    id, userId, cancellationToken);

            if (note == null)
            {
                _logger.LogWarning(
                    "Restore failed. NoteId: {NoteId}, UserId: {UserId}",
                    id, userId);

                return false;
            }

            await _unitOfWork.Notes.RestoreAsync(
                note, cancellationToken);

            await _unitOfWork.SaveChangesAsync(cancellationToken);

            _logger.LogInformation(
                "Note restored. NoteId: {NoteId}, UserId: {UserId}",
                id, userId);

            return true;
        }

        // PERMANENTLY DELETE NOTE AND ITS ATTACHMENT FILES
        public async Task<bool> PermanentDeleteNoteAsync(
            int id,
            int userId,
            CancellationToken cancellationToken = default)
        {
            var note = await _unitOfWork.Notes
                .GetDeletedByIdAndUserIdAsync(
                    id, userId, cancellationToken);

            if (note == null)
            {
                _logger.LogWarning(
                    "Permanent delete failed. NoteId: {NoteId}, UserId: {UserId}",
                    id, userId);

                return false;
            }

            // Get attachment metadata before deleting the note.
            var attachments = await _unitOfWork.Attachments
                .GetByNoteIdAsync(id, cancellationToken);

            // Determine the physical attachment folder.
            var attachmentFolder = Path.Combine(
                _environment.ContentRootPath,
                "App_Data",
                "Attachments");

            // Diagnostic logging.
            _logger.LogInformation(
                "DELETE DIAGNOSTICS: ContentRoot={ContentRoot}, Folder={Folder}, NoteId={NoteId}, AttachmentCount={Count}",
                _environment.ContentRootPath,
                attachmentFolder,
                id,
                attachments.Count);

            // Delete note and attachment metadata from database.
            await _unitOfWork.Notes.PermanentDeleteAsync(
                note, cancellationToken);

            await _unitOfWork.SaveChangesAsync(cancellationToken);

            // Delete physical attachment files.
            foreach (var attachment in attachments)
            {
                var safeFileName = Path.GetFileName(
                    attachment.StoredFileName);

                var filePath = Path.Combine(
                    attachmentFolder,
                    safeFileName);

                try
                {
                    var fileExists = File.Exists(filePath);

                    _logger.LogInformation(
                        "Checking attachment. ID={AttachmentId}, FileName={FileName}, Path={Path}, Exists={Exists}",
                        attachment.Id,
                        safeFileName,
                        filePath,
                        fileExists);

                    if (fileExists)
                    {
                        File.Delete(filePath);

                        _logger.LogInformation(
                            "Attachment successfully deleted. ID={AttachmentId}, Path={Path}",
                            attachment.Id,
                            filePath);
                    }
                    else
                    {
                        _logger.LogWarning(
                            "Attachment file not found. ID={AttachmentId}, Path={Path}",
                            attachment.Id,
                            filePath);
                    }
                }
                catch (Exception ex) when (
                    ex is IOException ||
                    ex is UnauthorizedAccessException)
                {
                    _logger.LogError(
                        ex,
                        "Attachment deletion failed. ID={AttachmentId}, Path={Path}",
                        attachment.Id,
                        filePath);
                }
            }

            _logger.LogInformation(
                "Note permanently deleted. NoteId: {NoteId}, UserId: {UserId}",
                id, userId);

            return true;
        }

        // GET PAGINATED NOTES FOR CURRENT USER
        public async Task<PagedResponse<NoteResponseDto>>
            GetMyNotesPagedAsync(
                int userId,
                int pageNumber,
                int pageSize,
                CancellationToken cancellationToken = default)
        {
            var result = await _unitOfWork.Notes
                .GetPagedByUserIdAsync(
                    userId,
                    pageNumber,
                    pageSize,
                    cancellationToken);

            var noteDtos = result.Items.Select(note =>
                new NoteResponseDto
                {
                    NoteId = note.Id,
                    UserId = note.UserId,
                    Title = note.Title,
                    Topic = note.Topic,
                    IsPinned = note.IsPinned,
                    IsFavourite = note.IsFavourite
                }).ToList();

            var response = new PagedResponse<NoteResponseDto>(
                noteDtos,
                pageNumber,
                pageSize,
                result.TotalRecords);

            _logger.LogInformation(
                "Retrieved page {PageNumber} of notes for UserId: {UserId}. Total records: {TotalRecords}",
                pageNumber, userId, result.TotalRecords);

            return response;
        }

        // SEARCH AND FILTER PAGINATED NOTES
        public async Task<PagedResponse<NoteResponseDto>>
            SearchMyNotesPagedAsync(
                int userId,
                string? searchTerm,
                string? topic,
                int pageNumber,
                int pageSize,
                CancellationToken cancellationToken = default)
        {
            var result = await _unitOfWork.Notes
                .SearchPagedByUserIdAsync(
                    userId,
                    searchTerm,
                    topic,
                    pageNumber,
                    pageSize,
                    cancellationToken);

            var noteDtos = result.Items.Select(note =>
                new NoteResponseDto
                {
                    NoteId = note.Id,
                    UserId = note.UserId,
                    Title = note.Title,
                    Topic = note.Topic,
                    IsPinned = note.IsPinned,
                    IsFavourite = note.IsFavourite
                }).ToList();

            var response = new PagedResponse<NoteResponseDto>(
                noteDtos,
                pageNumber,
                pageSize,
                result.TotalRecords);

            _logger.LogInformation(
                "Searched notes for UserId: {UserId}, SearchTerm: {SearchTerm}, Topic: {Topic}, TotalRecords: {TotalRecords}",
                userId, searchTerm, topic, result.TotalRecords);

            return response;
        }

        // GET SINGLE ACTIVE NOTE
        public async Task<Note?> GetNoteAsync(
            int id,
            int userId,
            CancellationToken cancellationToken = default)
        {
            var note = await _unitOfWork.Notes
                .GetByIdAndUserIdAsync(
                    id, userId, cancellationToken);

            if (note == null)
            {
                _logger.LogWarning(
                    "Note not found. NoteId: {NoteId}, UserId: {UserId}",
                    id, userId);
            }

            return note;
        }

        // UPDATE NOTE
        public async Task<bool> UpdateNoteAsync(
            int id,
            UpdateNoteRequest request,
            int userId,
            CancellationToken cancellationToken = default)
        {
            var note = await _unitOfWork.Notes
                .GetByIdAndUserIdAsync(
                    id, userId, cancellationToken);

            if (note == null)
            {
                _logger.LogWarning(
                    "Update failed. NoteId: {NoteId}, UserId: {UserId}",
                    id, userId);

                return false;
            }

            note.Title = request.Title;
            note.Content = request.Content;
            note.Topic = request.Topic;
            note.UpdatedAt = DateTime.UtcNow;

            await _unitOfWork.Notes.UpdateAsync(
                note, cancellationToken);

            await _unitOfWork.SaveChangesAsync(cancellationToken);

            _logger.LogInformation(
                "Note updated. NoteId: {NoteId}, UserId: {UserId}",
                id, userId);

            return true;
        }

        // TOGGLE PIN
        public async Task<bool> TogglePinAsync(
            int id,
            int userId,
            CancellationToken cancellationToken = default)
        {
            var note = await _unitOfWork.Notes
                .GetByIdAndUserIdAsync(
                    id, userId, cancellationToken);

            if (note == null)
            {
                _logger.LogWarning(
                    "Pin toggle failed. NoteId: {NoteId}, UserId: {UserId}",
                    id, userId);

                return false;
            }

            note.IsPinned = !note.IsPinned;

            await _unitOfWork.Notes.UpdateAsync(
                note, cancellationToken);

            await _unitOfWork.SaveChangesAsync(cancellationToken);

            _logger.LogInformation(
                "Note pin status changed. NoteId: {NoteId}, IsPinned: {IsPinned}, UserId: {UserId}",
                id, note.IsPinned, userId);

            return true;
        }

        // TOGGLE FAVOURITE
        public async Task<bool> ToggleFavouriteAsync(
            int id,
            int userId,
            CancellationToken cancellationToken = default)
        {
            var note = await _unitOfWork.Notes
                .GetByIdAndUserIdAsync(
                    id, userId, cancellationToken);

            if (note == null)
            {
                _logger.LogWarning(
                    "Favourite toggle failed. NoteId: {NoteId}, UserId: {UserId}",
                    id, userId);

                return false;
            }

            note.IsFavourite = !note.IsFavourite;

            await _unitOfWork.Notes.UpdateAsync(
                note, cancellationToken);

            await _unitOfWork.SaveChangesAsync(cancellationToken);

            _logger.LogInformation(
                "Note favourite status changed. NoteId: {NoteId}, IsFavourite: {IsFavourite}, UserId: {UserId}",
                id, note.IsFavourite, userId);

            return true;
        }

        // SOFT DELETE NOTE
        public async Task<bool> DeleteNoteAsync(
            int id,
            int userId,
            CancellationToken cancellationToken = default)
        {
            var note = await _unitOfWork.Notes
                .GetByIdAndUserIdAsync(
                    id, userId, cancellationToken);

            if (note == null)
            {
                _logger.LogWarning(
                    "Delete failed. NoteId: {NoteId}, UserId: {UserId}",
                    id, userId);

                return false;
            }

            await _unitOfWork.Notes.DeleteAsync(
                note, cancellationToken);

            await _unitOfWork.SaveChangesAsync(cancellationToken);

            _logger.LogInformation(
                "Note moved to Recycle Bin. NoteId: {NoteId}, UserId: {UserId}",
                id, userId);

            return true;
        }
    }
}
