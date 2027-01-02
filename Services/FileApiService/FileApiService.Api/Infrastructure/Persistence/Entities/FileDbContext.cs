using FileApiService.Api.Infrastructure.Persistence.Entities;
using FileApiService.Api.Infrastructure.Persistence.EntityConfigurations;
using Microsoft.EntityFrameworkCore;

public class FileDbContext : DbContext
{
    public FileDbContext(DbContextOptions<FileDbContext> options) : base(options) { }

    public DbSet<FileRecord> Files => Set<FileRecord>();
    public DbSet<FileApiService.Api.Programlar.ProgramPaketi> ProgramPaketleri => Set<FileApiService.Api.Programlar.ProgramPaketi>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfiguration(new FileRecordEntityTypeConfiguration());
        modelBuilder.ApplyConfiguration(new FileApiService.Api.Programlar.ProgramPaketiEntityTypeConfiguration());
    }
}
