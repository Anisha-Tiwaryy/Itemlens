using ItemLens.Domain;
using Microsoft.EntityFrameworkCore;

namespace ItemLens.Infrastructure.Persistence;

/// <summary>EF Core model. Runs on SQL Server in production and SQLite in integration tests.</summary>
public sealed class ItemLensDbContext(DbContextOptions<ItemLensDbContext> options) : DbContext(options)
{
    public DbSet<Assessment> Assessments => Set<Assessment>();
    public DbSet<Item> Items => Set<Item>();
    public DbSet<Attempt> Attempts => Set<Attempt>();
    public DbSet<AttemptResponse> AttemptResponses => Set<AttemptResponse>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<Assessment>(e =>
        {
            e.ToTable("Assessments");
            e.HasKey(a => a.Id);
            e.Property(a => a.Code).HasMaxLength(32).IsRequired();
            e.HasIndex(a => a.Code).IsUnique();
            e.Property(a => a.Title).HasMaxLength(200).IsRequired();
            e.HasMany(a => a.Items).WithOne().HasForeignKey(i => i.AssessmentId).OnDelete(DeleteBehavior.Cascade);
        });

        model.Entity<Item>(e =>
        {
            e.ToTable("Items");
            e.HasKey(i => i.Id);
            e.Property(i => i.Id).ValueGeneratedNever();
            e.Property(i => i.Stem).HasMaxLength(1000).IsRequired();
            e.Property(i => i.OptionA).HasMaxLength(200).IsRequired();
            e.Property(i => i.OptionB).HasMaxLength(200).IsRequired();
            e.Property(i => i.OptionC).HasMaxLength(200).IsRequired();
            e.Property(i => i.OptionD).HasMaxLength(200).IsRequired();
            e.Property(i => i.Key).HasConversion<string>().HasMaxLength(1).IsRequired();
            e.Property(i => i.Status).HasConversion<string>().HasMaxLength(16);
            e.Property(i => i.ReviewNote).HasMaxLength(500);
            e.HasIndex(i => new { i.AssessmentId, i.Position }).IsUnique();
        });

        model.Entity<Attempt>(e =>
        {
            e.ToTable("Attempts");
            e.HasKey(a => a.Id);
            e.Property(a => a.CandidateRef).HasMaxLength(64).IsRequired();
            e.Property(a => a.IntegrityFlags).HasMaxLength(500);
            e.Ignore(a => a.IsSubmitted);
            e.HasIndex(a => new { a.AssessmentId, a.CandidateRef });
            e.HasMany(a => a.Responses).WithOne().HasForeignKey(r => r.AttemptId).OnDelete(DeleteBehavior.Cascade);
        });

        model.Entity<AttemptResponse>(e =>
        {
            e.ToTable("AttemptResponses");
            e.HasKey(r => r.Id);
            e.Property(r => r.SelectedOption).HasConversion<string>().HasMaxLength(1).IsRequired();
            e.HasIndex(r => new { r.AttemptId, r.ItemId }).IsUnique();
        });
    }
}
