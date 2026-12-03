using ETC.Database.Domain.Invoices;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ETC.Database.Infrastructure.Persistence.Configurations;

public sealed class InvoiceConfiguration : IEntityTypeConfiguration<Invoice>
{
    public void Configure(EntityTypeBuilder<Invoice> builder)
    {
        builder.ToTable("invoices");

        builder.HasKey(invoice => new { invoice.Id, invoice.IssueDate })
            .HasName("pk_invoices");

        builder.Property(invoice => invoice.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(invoice => invoice.TenantId).HasColumnName("tenant_id").IsRequired();
        builder.Property(invoice => invoice.SeriesId).HasColumnName("series_id").IsRequired();
        builder.Property(invoice => invoice.InvoiceNo).HasColumnName("invoice_no");
        builder.Property(invoice => invoice.IssueDate).HasColumnName("issue_date").HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(invoice => invoice.IdempotencyKey).HasColumnName("idempotency_key").IsRequired();
        builder.Property(invoice => invoice.PartnerRef).HasColumnName("partner_ref");
        builder.Property(invoice => invoice.OrderNumber).HasColumnName("order_number");
        builder.Property(invoice => invoice.SellerName).HasColumnName("seller_name").IsRequired();
        builder.Property(invoice => invoice.SellerTaxCode).HasColumnName("seller_tax_code").IsRequired();
        builder.Property(invoice => invoice.SellerAddress).HasColumnName("seller_address").IsRequired();
        builder.Property(invoice => invoice.SellerPhone).HasColumnName("seller_phone");
        builder.Property(invoice => invoice.SellerEmail).HasColumnName("seller_email");
        builder.Property(invoice => invoice.SellerBankAccount).HasColumnName("seller_bank_account");
        builder.Property(invoice => invoice.SellerBankName).HasColumnName("seller_bank_name");
        builder.Property(invoice => invoice.IssuerName).HasColumnName("issuer_name");
        builder.Property(invoice => invoice.IssuerTaxCode).HasColumnName("issuer_tax_code");
        builder.Property(invoice => invoice.IssuerAddress).HasColumnName("issuer_address");
        builder.Property(invoice => invoice.BuyerTaxCode).HasColumnName("buyer_tax_code");
        builder.Property(invoice => invoice.BuyerName).HasColumnName("buyer_name");
        builder.Property(invoice => invoice.TotalAmount).HasColumnName("total_amount").HasColumnType("numeric").IsRequired();
        builder.Property(invoice => invoice.VatAmount).HasColumnName("vat_amount").HasColumnType("numeric");
        builder.Property(invoice => invoice.CurrencyCode).HasColumnName("currency_code").HasDefaultValue("VND").IsRequired();
        builder.Property(invoice => invoice.DelegateeTenantId).HasColumnName("delegatee_tenant_id");
        builder.Property(invoice => invoice.RelatedInvoiceId).HasColumnName("related_invoice_id");
        builder.Property(invoice => invoice.RelationType).HasColumnName("relation_type");
        builder.Property(invoice => invoice.SignStatus).HasColumnName("sign_status").HasDefaultValue(1).IsRequired();
        builder.Property(invoice => invoice.SendTaxStatus).HasColumnName("send_tax_status").HasDefaultValue(1).IsRequired();
        builder.Property(invoice => invoice.InvoiceStatus).HasColumnName("invoice_status").HasDefaultValue(1).IsRequired();
        builder.Property(invoice => invoice.CqtCode).HasColumnName("cqt_code");
        builder.Property(invoice => invoice.SignedCertSerial).HasColumnName("signed_cert_serial");
        builder.Property(invoice => invoice.XmlPath).HasColumnName("xml_path");
        builder.Property(invoice => invoice.XmlHash).HasColumnName("xml_hash");
        builder.Property(invoice => invoice.LookupCode).HasColumnName("lookup_code").IsRequired();
        builder.Property(invoice => invoice.CreatedBy).HasColumnName("created_by").IsRequired();
        builder.Property(invoice => invoice.CreatedDate).HasColumnName("created_date").HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(invoice => invoice.UpdatedBy).HasColumnName("updated_by");
        builder.Property(invoice => invoice.UpdatedDate).HasColumnName("updated_date").HasColumnType("timestamp with time zone");

        builder.HasIndex(invoice => invoice.IdempotencyKey)
            .IsUnique()
            .HasDatabaseName("ux_invoices_idempotency_key");

        builder.HasIndex(invoice => invoice.LookupCode)
            .IsUnique()
            .HasDatabaseName("ux_invoices_lookup_code");

        builder.HasIndex(invoice => new { invoice.SeriesId, invoice.InvoiceNo })
            .IsUnique()
            .HasFilter("invoice_no IS NOT NULL")
            .HasDatabaseName("ux_invoices_series_invoice_no");

        builder.HasIndex(invoice => invoice.TenantId)
            .HasDatabaseName("ix_invoices_tenant_id");

        builder.HasIndex(invoice => invoice.RelatedInvoiceId)
            .HasDatabaseName("ix_invoices_related_invoice_id");
    }
}
