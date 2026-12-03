using ETC.Database.Application.Invoices.Models;
using MediatR;

namespace ETC.Database.Application.Invoices.Commands;

public sealed record CreateInvoiceCommand(
    Guid TenantId,
    int SeriesId,
    DateTime IssueDate,
    string IdempotencyKey,
    string? PartnerRef,
    string? OrderNumber,
    string SellerName,
    string SellerTaxCode,
    string SellerAddress,
    string? SellerPhone,
    string? SellerEmail,
    string? SellerBankAccount,
    string? SellerBankName,
    string? IssuerName,
    string? IssuerTaxCode,
    string? IssuerAddress,
    string? BuyerTaxCode,
    string? BuyerName,
    decimal TotalAmount,
    decimal? VatAmount,
    string CurrencyCode,
    Guid? DelegateeTenantId,
    Guid? RelatedInvoiceId,
    int? RelationType,
    string CreatedBy,
    IReadOnlyList<CreateInvoiceDetailCommand> Details) : IRequest<InvoiceDto>;

public sealed record CreateInvoiceDetailCommand(
    int No,
    string? ItemCode,
    string ItemName,
    string? Unit,
    decimal? Quantity,
    decimal? UnitPrice,
    decimal Amount,
    string? VatRate,
    decimal? VatAmount);
