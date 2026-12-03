using ETC.Database.Domain.Customers;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ETC.Database.Infrastructure.Persistence.Configurations;

/// <summary>
/// Maps the Customer aggregate to the tenant database schema.
/// Keep persistence-specific names and constraints out of the Domain model.
/// </summary>
public sealed class CustomerConfiguration : IEntityTypeConfiguration<Customer>
{
    public void Configure(EntityTypeBuilder<Customer> builder)
    {
        builder.ToTable("customers");

        builder.HasKey(customer => customer.Id)
            .HasName("pk_customers");

        builder.Property(customer => customer.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(customer => customer.Name)
            .HasColumnName("name")
            .HasMaxLength(200)
            .IsRequired();

        builder.Property(customer => customer.CreatedAt)
            .HasColumnName("created_at")
            .IsRequired();

        builder.HasIndex(customer => customer.Name)
            .HasDatabaseName("ix_customers_name");
    }
}
