using WritePad.Model;

namespace WritePad.Services
{
    public interface IAuditLogRepository
    {
        Task AddAsync(
            AuditLog auditLog,
            CancellationToken cancellationToken = default);

        Task<List<AuditLog>> GetByUserIdAsync(
            int userId,
            CancellationToken cancellationToken = default);
    }
}