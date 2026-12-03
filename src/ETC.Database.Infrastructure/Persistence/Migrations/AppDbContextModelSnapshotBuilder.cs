using Microsoft.EntityFrameworkCore;

namespace ETC.Database.Infrastructure.Persistence.Migrations;

internal static class AppDbContextModelSnapshotBuilder
{
    internal static void Build(ModelBuilder modelBuilder)
    {
        modelBuilder.HasAnnotation("ProductVersion", "10.0.15")
            .HasAnnotation("Relational:MaxIdentifierLength", 63);

        modelBuilder.Entity("ETC.Database.Domain.Customers.Customer", entity =>
        {
            entity.Property<Guid>("Id").ValueGeneratedNever().HasColumnType("uuid").HasColumnName("id");
            entity.Property<DateTimeOffset>("CreatedAt").HasColumnType("timestamp with time zone").HasColumnName("created_at");
            entity.Property<string>("Name").IsRequired().HasMaxLength(200).HasColumnType("character varying(200)").HasColumnName("name");
            entity.HasKey("Id").HasName("pk_customers");
            entity.HasIndex("Name").HasDatabaseName("ix_customers_name");
            entity.ToTable("customers");
        });

        modelBuilder.Entity("ETC.Database.Domain.Invoices.Invoice", entity =>
        {
            entity.Property<Guid>("Id").ValueGeneratedNever().HasColumnType("uuid").HasColumnName("id");
            entity.Property<Guid>("TenantId").HasColumnType("uuid").HasColumnName("tenant_id");
            entity.Property<int>("SeriesId").HasColumnType("integer").HasColumnName("series_id");
            entity.Property<long?>("InvoiceNo").HasColumnType("bigint").HasColumnName("invoice_no");
            entity.Property<DateTime>("IssueDate").HasColumnType("timestamp with time zone").HasColumnName("issue_date");
            entity.Property<string>("IdempotencyKey").IsRequired().HasColumnType("text").HasColumnName("idempotency_key");
            entity.Property<string>("PartnerRef").HasColumnType("text").HasColumnName("partner_ref");
            entity.Property<string>("OrderNumber").HasColumnType("text").HasColumnName("order_number");
            entity.Property<string>("SellerName").IsRequired().HasColumnType("text").HasColumnName("seller_name");
            entity.Property<string>("SellerTaxCode").IsRequired().HasColumnType("text").HasColumnName("seller_tax_code");
            entity.Property<string>("SellerAddress").IsRequired().HasColumnType("text").HasColumnName("seller_address");
            entity.Property<string>("SellerPhone").HasColumnType("text").HasColumnName("seller_phone");
            entity.Property<string>("SellerEmail").HasColumnType("text").HasColumnName("seller_email");
            entity.Property<string>("SellerBankAccount").HasColumnType("text").HasColumnName("seller_bank_account");
            entity.Property<string>("SellerBankName").HasColumnType("text").HasColumnName("seller_bank_name");
            entity.Property<string>("IssuerName").HasColumnType("text").HasColumnName("issuer_name");
            entity.Property<string>("IssuerTaxCode").HasColumnType("text").HasColumnName("issuer_tax_code");
            entity.Property<string>("IssuerAddress").HasColumnType("text").HasColumnName("issuer_address");
            entity.Property<string>("BuyerTaxCode").HasColumnType("text").HasColumnName("buyer_tax_code");
            entity.Property<string>("BuyerName").HasColumnType("text").HasColumnName("buyer_name");
            entity.Property<decimal>("TotalAmount").HasColumnType("numeric").HasColumnName("total_amount");
            entity.Property<decimal?>("VatAmount").HasColumnType("numeric").HasColumnName("vat_amount");
            entity.Property<string>("CurrencyCode").IsRequired().ValueGeneratedOnAdd().HasColumnType("text").HasDefaultValue("VND").HasColumnName("currency_code");
            entity.Property<Guid?>("DelegateeTenantId").HasColumnType("uuid").HasColumnName("delegatee_tenant_id");
            entity.Property<Guid?>("RelatedInvoiceId").HasColumnType("uuid").HasColumnName("related_invoice_id");
            entity.Property<int?>("RelationType").HasColumnType("integer").HasColumnName("relation_type");
            entity.Property<int>("SignStatus").ValueGeneratedOnAdd().HasColumnType("integer").HasDefaultValue(1).HasColumnName("sign_status");
            entity.Property<int>("SendTaxStatus").ValueGeneratedOnAdd().HasColumnType("integer").HasDefaultValue(1).HasColumnName("send_tax_status");
            entity.Property<int>("InvoiceStatus").ValueGeneratedOnAdd().HasColumnType("integer").HasDefaultValue(1).HasColumnName("invoice_status");
            entity.Property<string>("CqtCode").HasColumnType("text").HasColumnName("cqt_code");
            entity.Property<string>("SignedCertSerial").HasColumnType("text").HasColumnName("signed_cert_serial");
            entity.Property<string>("XmlPath").HasColumnType("text").HasColumnName("xml_path");
            entity.Property<string>("XmlHash").HasColumnType("text").HasColumnName("xml_hash");
            entity.Property<string>("LookupCode").IsRequired().HasColumnType("text").HasColumnName("lookup_code");
            entity.Property<string>("CreatedBy").IsRequired().HasColumnType("text").HasColumnName("created_by");
            entity.Property<DateTime>("CreatedDate").HasColumnType("timestamp with time zone").HasColumnName("created_date");
            entity.Property<string>("UpdatedBy").HasColumnType("text").HasColumnName("updated_by");
            entity.Property<DateTime?>("UpdatedDate").HasColumnType("timestamp with time zone").HasColumnName("updated_date");
            entity.HasKey("Id", "IssueDate").HasName("pk_invoices");
            entity.HasIndex("IdempotencyKey").IsUnique().HasDatabaseName("ux_invoices_idempotency_key");
            entity.HasIndex("LookupCode").IsUnique().HasDatabaseName("ux_invoices_lookup_code");
            entity.HasIndex("SeriesId", "InvoiceNo").IsUnique().HasFilter("invoice_no IS NOT NULL").HasDatabaseName("ux_invoices_series_invoice_no");
            entity.HasIndex("TenantId").HasDatabaseName("ix_invoices_tenant_id");
            entity.HasIndex("RelatedInvoiceId").HasDatabaseName("ix_invoices_related_invoice_id");
            entity.ToTable("invoices");
        });

        modelBuilder.Entity("ETC.Database.Domain.Invoices.InvoiceDetail", entity =>
        {
            entity.Property<long>("Id").ValueGeneratedOnAdd().HasColumnType("bigint").UseIdentityByDefaultColumn().HasColumnName("id");
            entity.Property<Guid>("InvoiceId").HasColumnType("uuid").HasColumnName("invoice_id");
            entity.Property<DateTime>("IssueDate").HasColumnType("timestamp with time zone").HasColumnName("issue_date");
            entity.Property<int>("No").HasColumnType("integer").HasColumnName("no");
            entity.Property<string>("ItemCode").HasColumnType("text").HasColumnName("item_code");
            entity.Property<string>("ItemName").IsRequired().HasColumnType("text").HasColumnName("item_name");
            entity.Property<string>("Unit").HasColumnType("text").HasColumnName("unit");
            entity.Property<decimal?>("Quantity").HasColumnType("numeric").HasColumnName("quantity");
            entity.Property<decimal?>("UnitPrice").HasColumnType("numeric").HasColumnName("unit_price");
            entity.Property<decimal>("Amount").HasColumnType("numeric").HasColumnName("amount");
            entity.Property<string>("VatRate").HasColumnType("text").HasColumnName("vat_rate");
            entity.Property<decimal?>("VatAmount").HasColumnType("numeric").HasColumnName("vat_amount");
            entity.HasKey("Id").HasName("pk_invoice_details");
            entity.HasIndex("InvoiceId", "IssueDate", "No").IsUnique().HasDatabaseName("ux_invoice_details_invoice_line_no");
            entity.ToTable("invoice_details");
        });

        modelBuilder.Entity("ETC.Database.Domain.Invoices.InvoiceDetail", entity =>
        {
            entity.HasOne("ETC.Database.Domain.Invoices.Invoice", "Invoice")
                .WithMany("Details")
                .HasForeignKey("InvoiceId", "IssueDate")
                .HasPrincipalKey("Id", "IssueDate")
                .OnDelete(DeleteBehavior.Cascade)
                .IsRequired()
                .HasConstraintName("fk_invoice_details_invoices_invoice_id_issue_date");
            entity.Navigation("Invoice");
        });

        modelBuilder.Entity("ETC.Database.Domain.Invoices.Invoice", entity =>
        {
            entity.Navigation("Details");
        });
    }
}
