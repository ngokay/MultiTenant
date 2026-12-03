using ETC.Database.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ETC.Database.Infrastructure.Persistence.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261126100000_InitialTenantSchema")]
public sealed class InitialTenantSchema : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // IF NOT EXISTS also makes the first migration safe for demo databases
        // that were initialized by the earlier tenant-init.sql bootstrap script.
        migrationBuilder.Sql("""
            CREATE TABLE IF NOT EXISTS customers
            (
                id UUID NOT NULL,
                name VARCHAR(200) NOT NULL,
                created_at TIMESTAMPTZ NOT NULL,
                CONSTRAINT pk_customers PRIMARY KEY (id)
            );

            CREATE INDEX IF NOT EXISTS ix_customers_name ON customers (name);
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("DROP TABLE IF EXISTS customers;");
    }

    protected override void BuildTargetModel(ModelBuilder modelBuilder)
    {
        modelBuilder
            .HasAnnotation("ProductVersion", "10.0.15")
            .HasAnnotation("Relational:MaxIdentifierLength", 63);

        modelBuilder.Entity("ETC.Database.Domain.Customers.Customer", entity =>
        {
            entity.Property<Guid>("Id")
                .ValueGeneratedNever()
                .HasColumnType("uuid")
                .HasColumnName("id");

            entity.Property<DateTimeOffset>("CreatedAt")
                .HasColumnType("timestamp with time zone")
                .HasColumnName("created_at");

            entity.Property<string>("Name")
                .IsRequired()
                .HasMaxLength(200)
                .HasColumnType("character varying(200)")
                .HasColumnName("name");

            entity.HasKey("Id").HasName("pk_customers");
            entity.HasIndex("Name").HasDatabaseName("ix_customers_name");
            entity.ToTable("customers");
        });
    }
}
