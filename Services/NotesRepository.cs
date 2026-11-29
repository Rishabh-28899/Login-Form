
using Microsoft.EntityFrameworkCore;
using Token2Core.Data;
using Writepad.Model;
using WritePad.Model;

namespace WritePad.Services
{
    public class NotesRepository : INotesRepository
    {
        private readonly TokenDbContext _context;

        public NotesRepository(TokenDbContext context)
        {
            _context = context;
        }

        public async Task<Note> CreateAsync(
            Note note,
            CancellationToken cancellationToken = default)
        {
            await _context.Notes.AddAsync(note, cancellationToken);
            return note;
        }

        // Get active notes
        public async Task<List<Note>> GetByUserIdAsync(
            int userId,
            CancellationToken cancellationToken = default)
        {
            return await _context.Notes
                .Where(n => n.UserId == userId && !n.IsDeleted)
                .OrderByDescending(n => n.CreatedAt)
                .ToListAsync(cancellationToken);
        }

        // Get deleted notes - Recycle Bin
        public async Task<List<Note>> GetDeletedByUserIdAsync(
            int userId,
            CancellationToken cancellationToken = default)
        {
            return await _context.Notes
                .Where(n => n.UserId == userId && n.IsDeleted)
                .OrderByDescending(n => n.DeletedAt)
                .ToListAsync(cancellationToken);
        }

        // Get a deleted note belonging to the user
        public async Task<Note?> GetDeletedByIdAndUserIdAsync(
            int id,
            int userId,
            CancellationToken cancellationToken = default)
        {
            return await _context.Notes
                .FirstOrDefaultAsync(
                    n => n.Id == id
                         && n.UserId == userId
                         && n.IsDeleted,
                    cancellationToken);
        }

        // Restore note from Recycle Bin
        public Task RestoreAsync(
            Note note,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            note.IsDeleted = false;
            note.DeletedAt = null;

            _context.Notes.Update(note);

            return Task.CompletedTask;
        }

        // Permanently delete note from database
        public Task PermanentDeleteAsync(
            Note note,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            _context.Notes.Remove(note);

            return Task.CompletedTask;
        }

        // Paginated active notes
        public async Task<(List<Note> Items, int TotalRecords)>
            GetPagedByUserIdAsync(
                int userId,
                int pageNumber,
                int pageSize,
                CancellationToken cancellationToken = default)
        {
            var query = _context.Notes
                .Where(n => n.UserId == userId && !n.IsDeleted);

            var totalRecords = await query.CountAsync(cancellationToken);

            var items = await query
                .OrderByDescending(n => n.CreatedAt)
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync(cancellationToken);

            return (items, totalRecords);
        }

        // Search, filter and pagination - active notes
        public async Task<(List<Note> Items, int TotalRecords)>
            SearchPagedByUserIdAsync(
                int userId,
                string? searchTerm,
                string? topic,
                int pageNumber,
                int pageSize,
                CancellationToken cancellationToken = default)
        {
            var query = _context.Notes
                .Where(n => n.UserId == userId && !n.IsDeleted);

            if (!string.IsNullOrWhiteSpace(searchTerm))
            {
                query = query.Where(n =>
                    n.Title.Contains(searchTerm));
            }

            if (!string.IsNullOrWhiteSpace(topic))
            {
                query = query.Where(n =>
                    n.Topic == topic);
            }

            var totalRecords = await query.CountAsync(cancellationToken);

            var items = await query
                .OrderByDescending(n => n.CreatedAt)
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync(cancellationToken);

            return (items, totalRecords);
        }

        // Get active note by ID and user
        public async Task<Note?> GetByIdAndUserIdAsync(
            int id,
            int userId,
            CancellationToken cancellationToken = default)
        {
            return await _context.Notes
                .FirstOrDefaultAsync(
                    n => n.Id == id
                         && n.UserId == userId
                         && !n.IsDeleted,
                    cancellationToken);
        }

        public Task UpdateAsync(
            Note note,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            _context.Notes.Update(note);

            return Task.CompletedTask;
        }

        // Soft delete - Move note to Recycle Bin
        public Task DeleteAsync(
            Note note,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            note.IsDeleted = true;
            note.DeletedAt = DateTime.UtcNow;

            _context.Notes.Update(note);

            return Task.CompletedTask;
        }
    }
}


