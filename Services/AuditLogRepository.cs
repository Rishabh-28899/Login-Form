using Microsoft.EntityFrameworkCore;
using Token2Core.Data;
using WritePad.Model;

namespace WritePad.Services
{
    public class AuditLogRepository : IAuditLogRepository
    {
        private readonly TokenDbContext _context;

        public AuditLogRepository(TokenDbContext context)
        {
            _context = context;
        }

        public async Task AddAsync(
            AuditLog auditLog,
            CancellationToken cancellationToken = default)
        {
            await _context.AuditLogs.AddAsync(
                auditLog,
                cancellationToken);
        }

        public async Task<List<AuditLog>> GetByUserIdAsync(
            int userId,
            CancellationToken cancellationToken = default)
        {
            return await _context.AuditLogs
                .Where(a => a.UserId == userId)
                .OrderByDescending(a => a.CreatedAt)
                .ToListAsync(cancellationToken);
        }
    }
}