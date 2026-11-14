using HandTracker.Web.Models;
using Microsoft.EntityFrameworkCore;

namespace HandTracker.Web.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<FilterPreset> Filters => Set<FilterPreset>();
    public DbSet<GestureBinding> Bindings => Set<GestureBinding>();
    public DbSet<Snapshot> Snapshots => Set<Snapshot>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<FilterPreset>(e =>
        {
            e.HasIndex(f => f.Name).IsUnique();
            e.Property(f => f.Type).HasConversion<string>().HasMaxLength(20);
        });

        b.Entity<GestureBinding>(e =>
        {
            e.HasIndex(x => x.Finger).IsUnique(); // один щипок — один фільтр
            e.Property(x => x.Finger).HasConversion<string>().HasMaxLength(10);
            // Фільтр не можна видалити, поки він прив'язаний до жесту.
            e.HasOne(x => x.Filter).WithMany(f => f.Bindings)
                .HasForeignKey(x => x.FilterPresetId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<Snapshot>(e =>
        {
            // Знімки зберігаються й після видалення фільтра.
            e.HasOne(s => s.Filter).WithMany()
                .HasForeignKey(s => s.FilterPresetId).OnDelete(DeleteBehavior.SetNull);
        });
    }
}
