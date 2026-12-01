
namespace WritePad.Services
{
    public interface IUnitOfWork
    {
        INotesRepository Notes { get; }

        IAttachmentRepository Attachments { get; }

        IAuditLogRepository AuditLogs { get; }

        Task<int> SaveChangesAsync(
            CancellationToken cancellationToken = default);
    }
}


