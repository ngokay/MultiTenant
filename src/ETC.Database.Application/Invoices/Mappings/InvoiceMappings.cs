using System.Linq.Expressions;
using ETC.Database.Application.Invoices.Models;
using ETC.Database.Domain.Invoices;

namespace ETC.Database.Application.Invoices.Mappings;

/// <summary>Shared EF Core projection and in-memory mapping for invoice DTOs.</summary>
public static class InvoiceMappings
{
    public static readonly Expression<Func<Invoice, InvoiceDto>> ToDtoExpression =
        invoice => new InvoiceDto(
            invoice.Id,
            invoice.TenantId,
            invoice.SeriesId,
            invoice.InvoiceNo,
            invoice.IssueDate,
            invoice.IdempotencyKey,
            invoice.PartnerRef,
            invoice.OrderNumber,
            invoice.SellerName,
            invoice.SellerTaxCode,
            invoice.SellerAddress,
            invoice.SellerPhone,
            invoice.SellerEmail,
            invoice.SellerBankAccount,
            invoice.SellerBankName,
            invoice.IssuerName,
            invoice.IssuerTaxCode,
            invoice.IssuerAddress,
            invoice.BuyerTaxCode,
            invoice.BuyerName,
            invoice.TotalAmount,
            invoice.VatAmount,
            invoice.CurrencyCode,
            invoice.DelegateeTenantId,
            invoice.RelatedInvoiceId,
            invoice.RelationType,
            invoice.SignStatus,
            invoice.SendTaxStatus,
            invoice.InvoiceStatus,
            invoice.CqtCode,
            invoice.SignedCertSerial,
            invoice.XmlPath,
            invoice.XmlHash,
            invoice.LookupCode,
            invoice.CreatedBy,
            invoice.CreatedDate,
            invoice.UpdatedBy,
            invoice.UpdatedDate,
            invoice.Details
                .OrderBy(detail => detail.No)
                .Select(detail => new InvoiceDetailDto(
                    detail.Id,
                    detail.No,
                    detail.ItemCode,
                    detail.ItemName,
                    detail.Unit,
                    detail.Quantity,
                    detail.UnitPrice,
                    detail.Amount,
                    detail.VatRate,
                    detail.VatAmount))
                .ToList());

    private static readonly Func<Invoice, InvoiceDto> CompiledToDto = ToDtoExpression.Compile();

    public static InvoiceDto ToDto(this Invoice invoice) => CompiledToDto(invoice);
}
