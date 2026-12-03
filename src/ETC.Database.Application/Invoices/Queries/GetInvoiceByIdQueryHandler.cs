using ETC.Database.Application.Abstractions;
using ETC.Database.Application.Invoices.Mappings;
using ETC.Database.Application.Invoices.Models;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ETC.Database.Application.Invoices.Queries;

public sealed class GetInvoiceByIdQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetInvoiceByIdQuery, InvoiceDto?>
{
    public async Task<InvoiceDto?> Handle(
        GetInvoiceByIdQuery request,
        CancellationToken cancellationToken)
    {
        return await dbContext.Invoices
            .AsNoTracking()
            .Where(invoice => invoice.Id == request.Id && invoice.IssueDate == request.IssueDate)
            .Select(InvoiceMappings.ToDtoExpression)
            .SingleOrDefaultAsync(cancellationToken);
    }
}
