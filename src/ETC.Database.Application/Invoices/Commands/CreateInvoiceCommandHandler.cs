using ETC.Database.Application.Abstractions;
using ETC.Database.Application.Invoices.Mappings;
using ETC.Database.Application.Invoices.Models;
using ETC.Database.Domain.Invoices;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ETC.Database.Application.Invoices.Commands;

public sealed class CreateInvoiceCommandHandler(IApplicationDbContext dbContext)
    : IRequestHandler<CreateInvoiceCommand, InvoiceDto>
{
    public async Task<InvoiceDto> Handle(
        CreateInvoiceCommand request,
        CancellationToken cancellationToken)
    {
        var idempotencyKey = request.IdempotencyKey.Trim();
        var existing = await FindByIdempotencyKeyAsync(idempotencyKey, cancellationToken);
        if (existing is not null)
            return existing;

        var issueDate = DateTime.SpecifyKind(request.IssueDate, DateTimeKind.Utc);
        var invoice = new Invoice
        {
            Id = Guid.CreateVersion7(),
            TenantId = request.TenantId,
            SeriesId = request.SeriesId,
            IssueDate = issueDate,
            IdempotencyKey = idempotencyKey,
            PartnerRef = request.PartnerRef,
            OrderNumber = request.OrderNumber,
            SellerName = request.SellerName.Trim(),
            SellerTaxCode = request.SellerTaxCode.Trim(),
            SellerAddress = request.SellerAddress.Trim(),
            SellerPhone = request.SellerPhone,
            SellerEmail = request.SellerEmail,
            SellerBankAccount = request.SellerBankAccount,
            SellerBankName = request.SellerBankName,
            IssuerName = request.IssuerName,
            IssuerTaxCode = request.IssuerTaxCode,
            IssuerAddress = request.IssuerAddress,
            BuyerTaxCode = request.BuyerTaxCode,
            BuyerName = request.BuyerName,
            TotalAmount = request.TotalAmount,
            VatAmount = request.VatAmount,
            CurrencyCode = string.IsNullOrWhiteSpace(request.CurrencyCode)
                ? "VND"
                : request.CurrencyCode.Trim().ToUpperInvariant(),
            DelegateeTenantId = request.DelegateeTenantId,
            RelatedInvoiceId = request.RelatedInvoiceId,
            RelationType = request.RelationType,
            SignStatus = 1,
            SendTaxStatus = 1,
            InvoiceStatus = 1,
            LookupCode = Guid.NewGuid().ToString("N")[..16].ToUpperInvariant(),
            CreatedBy = request.CreatedBy.Trim(),
            CreatedDate = DateTime.UtcNow
        };

        foreach (var detail in request.Details.OrderBy(detail => detail.No))
        {
            invoice.Details.Add(new InvoiceDetail
            {
                IssueDate = issueDate,
                No = detail.No,
                ItemCode = detail.ItemCode,
                ItemName = detail.ItemName.Trim(),
                Unit = detail.Unit,
                Quantity = detail.Quantity,
                UnitPrice = detail.UnitPrice,
                Amount = detail.Amount,
                VatRate = detail.VatRate,
                VatAmount = detail.VatAmount
            });
        }

        dbContext.Invoices.Add(invoice);
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            return invoice.ToDto();
        }
        catch (DbUpdateException)
        {
            var concurrentDuplicate = await FindByIdempotencyKeyAsync(idempotencyKey, cancellationToken);
            if (concurrentDuplicate is not null)
                return concurrentDuplicate;

            throw;
        }
    }

    private Task<InvoiceDto?> FindByIdempotencyKeyAsync(string idempotencyKey, CancellationToken cancellationToken) =>
        dbContext.Invoices
            .AsNoTracking()
            .Where(invoice => invoice.IdempotencyKey == idempotencyKey)
            .Select(InvoiceMappings.ToDtoExpression)
            .SingleOrDefaultAsync(cancellationToken);
}
