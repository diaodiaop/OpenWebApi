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
    }
}
