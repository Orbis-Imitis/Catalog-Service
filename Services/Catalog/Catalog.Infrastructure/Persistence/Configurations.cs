using Catalog.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Catalog.Infrastructure.Persistence;

// ValueGeneratedNever: Id генерує домен (Guid.NewGuid()).

internal sealed class CategoryConfiguration : IEntityTypeConfiguration<Category>
{
    public void Configure(EntityTypeBuilder<Category> b)
    {
        b.ToTable("categories");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Name).HasMaxLength(100).IsRequired();
        b.Property(x => x.Slug).HasMaxLength(120).IsRequired();
        b.Property(x => x.ImageUrl).HasMaxLength(500);
        b.HasIndex(x => x.Slug).IsUnique();
    }
}

internal sealed class ProductConfiguration : IEntityTypeConfiguration<Product>
{
    public void Configure(EntityTypeBuilder<Product> b)
    {
        b.ToTable("products");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Name).HasMaxLength(200).IsRequired();
        b.Property(x => x.Slug).HasMaxLength(120).IsRequired();
        b.Property(x => x.Description).HasMaxLength(10_000);
        b.Property(x => x.Keywords).HasMaxLength(500);
        b.Property(x => x.Price).HasPrecision(18, 2);
        b.Property(x => x.Currency).HasMaxLength(3).IsRequired();

        // список URL зображень зберігається як PostgreSQL text[]
        b.Ignore(x => x.ImageUrls);
        b.Property<List<string>>("_imageUrls").HasColumnName("image_urls").IsRequired();

        b.HasIndex(x => x.Slug).IsUnique();
        b.HasIndex(x => new { x.CategoryId, x.IsActive });
        b.HasIndex(x => x.SubcategoryId);
        b.HasIndex(x => x.Price);
        b.HasIndex(x => x.SalesCount);
        b.HasIndex(x => x.Name).HasMethod("gin").HasOperators("gin_trgm_ops").HasDatabaseName("ix_products_name_trgm");
        b.HasIndex(x => x.Keywords).HasMethod("gin").HasOperators("gin_trgm_ops").HasDatabaseName("ix_products_keywords_trgm");

        b.HasOne<Category>().WithMany().HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class ProcessedOrderEventConfiguration : IEntityTypeConfiguration<ProcessedOrderEvent>
{
    public void Configure(EntityTypeBuilder<ProcessedOrderEvent> b)
    {
        b.ToTable("processed_order_events");
        b.HasKey(x => x.OrderId);
        b.Property(x => x.OrderId).ValueGeneratedNever();
    }
}
