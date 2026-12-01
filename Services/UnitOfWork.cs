
using Token2Core.Data;

namespace WritePad.Services
{
    public class UnitOfWork : IUnitOfWork
    {
        private readonly TokenDbContext _context;

        public INotesRepository Notes { get; }

        public IAttachmentRepository Attachments { get; }

        public IAuditLogRepository AuditLogs { get; }

        public UnitOfWork(
            TokenDbContext context,
            INotesRepository notesRepository,
            IAttachmentRepository attachmentRepository,
            IAuditLogRepository auditLogRepository)
        {
            _context = context;
            Notes = notesRepository;
            Attachments = attachmentRepository;
            AuditLogs = auditLogRepository;
        }

        public async Task<int> SaveChangesAsync(
            CancellationToken cancellationToken = default)
        {
            return await _context.SaveChangesAsync(cancellationToken);
        }
    }
}
