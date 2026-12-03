using ETC.Database.Domain.Invoices;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ETC.Database.Infrastructure.Persistence.Configurations;

public sealed class InvoiceDetailConfiguration : IEntityTypeConfiguration<InvoiceDetail>
{
    public void Configure(EntityTypeBuilder<InvoiceDetail> builder)
    {
        builder.ToTable("invoice_details");

        builder.HasKey(detail => detail.Id)
            .HasName("pk_invoice_details");

        builder.Property(detail => detail.Id)
            .HasColumnName("id")
            .UseIdentityByDefaultColumn();

        builder.Property(detail => detail.InvoiceId).HasColumnName("invoice_id").IsRequired();
        builder.Property(detail => detail.IssueDate).HasColumnName("issue_date").HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(detail => detail.No).HasColumnName("no").IsRequired();
        builder.Property(detail => detail.ItemCode).HasColumnName("item_code");
        builder.Property(detail => detail.ItemName).HasColumnName("item_name").IsRequired();
        builder.Property(detail => detail.Unit).HasColumnName("unit");
        builder.Property(detail => detail.Quantity).HasColumnName("quantity").HasColumnType("numeric");
        builder.Property(detail => detail.UnitPrice).HasColumnName("unit_price").HasColumnType("numeric");
        builder.Property(detail => detail.Amount).HasColumnName("amount").HasColumnType("numeric").IsRequired();
        builder.Property(detail => detail.VatRate).HasColumnName("vat_rate");
        builder.Property(detail => detail.VatAmount).HasColumnName("vat_amount").HasColumnType("numeric");

        builder.HasOne(detail => detail.Invoice)
            .WithMany(invoice => invoice.Details)
            .HasForeignKey(detail => new { detail.InvoiceId, detail.IssueDate })
            .HasPrincipalKey(invoice => new { invoice.Id, invoice.IssueDate })
            .OnDelete(DeleteBehavior.Cascade)
            .HasConstraintName("fk_invoice_details_invoices_invoice_id_issue_date");

        builder.HasIndex(detail => new { detail.InvoiceId, detail.IssueDate, detail.No })
            .IsUnique()
            .HasDatabaseName("ux_invoice_details_invoice_line_no");
    }
}
