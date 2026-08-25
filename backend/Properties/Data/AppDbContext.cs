using DatacenterRag.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace DatacenterRag.Api.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    public DbSet<Document> Documents => Set<Document>();
    public DbSet<DocumentChunk> Chunks => Set<DocumentChunk>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Document>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.FileHash).IsUnique();
            e.Property(x => x.Name).HasMaxLength(500);
            e.Property(x => x.FileName).HasMaxLength(500);
            e.Property(x => x.FileType).HasMaxLength(20);
            e.Property(x => x.FileHash).HasMaxLength(128);
        });

        modelBuilder.Entity<DocumentChunk>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.DocumentId);
            e.HasOne(x => x.Document)
                .WithMany(d => d.Chunks)
                .HasForeignKey(x => x.DocumentId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }
}
