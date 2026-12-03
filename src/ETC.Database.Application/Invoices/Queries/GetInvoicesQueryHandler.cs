using ETC.Database.Application.Abstractions;
using ETC.Database.Application.Common;
using ETC.Database.Application.Invoices.Mappings;
using ETC.Database.Application.Invoices.Models;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ETC.Database.Application.Invoices.Queries;

public sealed class GetInvoicesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetInvoicesQuery, IReadOnlyList<InvoiceDto>>
{
    public async Task<IReadOnlyList<InvoiceDto>> Handle(
        GetInvoicesQuery request,
        CancellationToken cancellationToken)
    {
        var (page, pageSize) = PaginationHelper.Normalize(request.Page, request.PageSize);

        return await dbContext.Invoices
            .AsNoTracking()
            .OrderByDescending(invoice => invoice.IssueDate)
            .ThenByDescending(invoice => invoice.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(InvoiceMappings.ToDtoExpression)
            .ToListAsync(cancellationToken);
    }
}
