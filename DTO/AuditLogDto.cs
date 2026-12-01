namespace WritePad.DTOs
{
    public class AuditLogDto
    {
        public int Id { get; set; }

        public string Action { get; set; } = string.Empty;

        public string Description { get; set; } = string.Empty;

        public DateTime CreatedAt { get; set; }
    }
}
