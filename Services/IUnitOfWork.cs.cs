
namespace WritePad.Services
{
    public interface IUnitOfWork
    {
        INotesRepository Notes { get; }

        IAttachmentRepository Attachments { get; }


        Task<int> SaveChangesAsync(
            CancellationToken cancellationToken = default);
    }
}


