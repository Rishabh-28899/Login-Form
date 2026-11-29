
namespace Writepad.Model
{
    public class NoteAttachment
    {
        // Primary Key
        public int Id { get; set; }

        // Foreign Key referencing Note.Id
        public int NoteId { get; set; }

        // Original uploaded file name
        public string FileName { get; set; } = string.Empty;

        // Unique name used to store the physical file
        public string StoredFileName { get; set; } = string.Empty;

        // File MIME type
        public string ContentType { get; set; } = string.Empty;

        // File size in bytes
        public long FileSize { get; set; }

        // Upload timestamp
        public DateTime UploadedAt { get; set; }

        // Navigation property
        public Note Note { get; set; } = null!;
    }
}
