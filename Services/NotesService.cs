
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

        // CREATE NOTE WITH AUDIT LOGGING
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

            var auditLog = new AuditLog
            {
                UserId = userId,
                Action = "CreateNote",
                Description = $"Created note titled '{note.Title}'",
                CreatedAt = DateTime.UtcNow
            };

            await _unitOfWork.AuditLogs.AddAsync(
                auditLog, cancellationToken);

            await _unitOfWork.SaveChangesAsync(cancellationToken);

            _logger.LogInformation(
                "Note created and audit recorded. NoteId: {NoteId}, UserId: {UserId}",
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

        // RESTORE NOTE FROM RECYCLE BIN WITH AUDIT LOGGING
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

            var auditLog = new AuditLog
            {
                UserId = userId,
                Action = "RestoreNote",
                Description = $"Restored note with ID {id}",
                CreatedAt = DateTime.UtcNow
            };

            await _unitOfWork.AuditLogs.AddAsync(
                auditLog, cancellationToken);

            await _unitOfWork.SaveChangesAsync(cancellationToken);

            _logger.LogInformation(
                "Note restored and audit recorded. NoteId: {NoteId}, UserId: {UserId}",
                id, userId);

            return true;
        }

        // PERMANENTLY DELETE NOTE AND ATTACHMENTS WITH AUDIT LOGGING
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

            // STEP 1: GET ATTACHMENT METADATA BEFORE DELETING THE NOTE
            var attachments = await _unitOfWork.Attachments
                .GetByNoteIdAsync(id, cancellationToken);

            var attachmentFolder = Path.Combine(
                _environment.ContentRootPath,
                "App_Data",
                "Attachments");

            _logger.LogInformation(
                "Permanent delete started. NoteId: {NoteId}, UserId: {UserId}, AttachmentCount: {Count}",
                id, userId, attachments.Count);

            // STEP 2: CREATE AUDIT RECORD
            var auditLog = new AuditLog
            {
                UserId = userId,
                Action = "PermanentDeleteNote",
                Description = $"Permanently deleted note with ID {id}",
                CreatedAt = DateTime.UtcNow
            };

            await _unitOfWork.AuditLogs.AddAsync(
                auditLog, cancellationToken);

            // STEP 3: DELETE NOTE AND ATTACHMENT METADATA
            await _unitOfWork.Notes.PermanentDeleteAsync(
                note, cancellationToken);

            // STEP 4: SAVE DATABASE CHANGES TOGETHER
            await _unitOfWork.SaveChangesAsync(cancellationToken);

            // STEP 5: DELETE PHYSICAL ATTACHMENT FILES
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
                        "Checking attachment. AttachmentId: {AttachmentId}, Path: {Path}, Exists: {Exists}",
                        attachment.Id, filePath, fileExists);

                    if (fileExists)
                    {
                        File.Delete(filePath);

                        _logger.LogInformation(
                            "Attachment deleted. AttachmentId: {AttachmentId}, Path: {Path}",
                            attachment.Id, filePath);
                    }
                    else
                    {
                        _logger.LogWarning(
                            "Attachment file not found. AttachmentId: {AttachmentId}, Path: {Path}",
                            attachment.Id, filePath);
                    }
                }
                catch (Exception ex) when (
                    ex is IOException ||
                    ex is UnauthorizedAccessException)
                {
                    _logger.LogError(
                        ex,
                        "Attachment deletion failed. AttachmentId: {AttachmentId}, Path: {Path}",
                        attachment.Id, filePath);
                }
            }

            _logger.LogInformation(
                "Note permanently deleted and audit recorded. NoteId: {NoteId}, UserId: {UserId}",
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

        // UPDATE NOTE WITH AUDIT LOGGING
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

            // STEP 1: UPDATE NOTE
            note.Title = request.Title;
            note.Content = request.Content;
            note.Topic = request.Topic;
            note.UpdatedAt = DateTime.UtcNow;

            await _unitOfWork.Notes.UpdateAsync(
                note, cancellationToken);

            // STEP 2: CREATE AUDIT RECORD
            var auditLog = new AuditLog
            {
                UserId = userId,
                Action = "UpdateNote",
                Description = $"Updated note with ID {id}",
                CreatedAt = DateTime.UtcNow
            };

            await _unitOfWork.AuditLogs.AddAsync(
                auditLog, cancellationToken);

            // STEP 3: SAVE BOTH CHANGES TOGETHER
            await _unitOfWork.SaveChangesAsync(cancellationToken);

            _logger.LogInformation(
                "Note updated and audit recorded. NoteId: {NoteId}, UserId: {UserId}",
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

        // SOFT DELETE NOTE WITH AUDIT LOGGING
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

            // STEP 1: MOVE NOTE TO RECYCLE BIN
            await _unitOfWork.Notes.DeleteAsync(
                note, cancellationToken);

            // STEP 2: CREATE AUDIT RECORD
            var auditLog = new AuditLog
            {
                UserId = userId,
                Action = "DeleteNote",
                Description = $"Moved note with ID {id} to Recycle Bin",
                CreatedAt = DateTime.UtcNow
            };

            await _unitOfWork.AuditLogs.AddAsync(
                auditLog, cancellationToken);

            // STEP 3: SAVE NOTE AND AUDIT RECORD TOGETHER
            await _unitOfWork.SaveChangesAsync(cancellationToken);

            _logger.LogInformation(
                "Note moved to Recycle Bin and audit recorded. NoteId: {NoteId}, UserId: {UserId}",
                id, userId);

            return true;
        }

// GET MY AUDIT LOGS
public async Task<List<AuditLogDto>> GetMyAuditLogsAsync(
    int userId,
    CancellationToken cancellationToken = default)
        {
            var auditLogs = await _unitOfWork.AuditLogs
                .GetByUserIdAsync(userId, cancellationToken);

            return auditLogs.Select(log => new AuditLogDto
            {
                Id = log.Id,
                Action = log.Action,
                Description = log.Description,
                CreatedAt = log.CreatedAt
            }).ToList();
        }

    }
}


