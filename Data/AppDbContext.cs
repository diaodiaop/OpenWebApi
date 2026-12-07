using Microsoft.EntityFrameworkCore;
using OpenWebApi.Models;

namespace OpenWebApi.Data;

public sealed class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    public DbSet<Product> Products => Set<Product>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Automatically register all entity classes in OpenWebApi.Models.
        // Newly generated Model files can therefore be used without adding DbSet properties manually.
        var modelNamespace = typeof(Product).Namespace;
        var entityTypes = typeof(AppDbContext).Assembly.GetTypes()
            .Where(type => type.IsClass && !type.IsAbstract && type.Namespace == modelNamespace);

        foreach (var entityType in entityTypes)
            modelBuilder.Entity(entityType);

        modelBuilder.Entity<Product>(entity =>
        {
            entity.ToTable("Products");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Name).HasMaxLength(100).IsRequired();
            entity.Property(x => x.Description).HasMaxLength(1000);
            entity.Property(x => x.Price).HasColumnType("decimal(18,2)");
            entity.HasIndex(x => x.Name);
        });
    }
}
