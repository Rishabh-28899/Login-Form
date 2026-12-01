
using Microsoft.EntityFrameworkCore;
using Writepad.Model;
using WritePad.Model;

namespace Token2Core.Data;

public class TokenDbContext : DbContext
{
    public TokenDbContext(DbContextOptions<TokenDbContext> options)
        : base(options)
    {
    }

    public DbSet<RefreshTokem> RefreshTokems { get; set; }

    public DbSet<User> Users { get; set; }

    public DbSet<Note> Notes { get; set; }

    // File Attachments
    public DbSet<NoteAttachment> NoteAttachments { get; set; }

    // Audit Logs
    public DbSet<AuditLog> AuditLogs { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // One Note can have many Attachments
        modelBuilder.Entity<Note>()
            .HasMany(note => note.Attachments)
            .WithOne(attachment => attachment.Note)
            .HasForeignKey(attachment => attachment.NoteId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
