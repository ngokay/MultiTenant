using ETC.Database.Application.Common;
using ETC.Database.Application.Invoices.Models;
using MediatR;

namespace ETC.Database.Application.Invoices.Queries;

public sealed record GetInvoicesQuery(
    int Page = PaginationHelper.DefaultPage,
    int PageSize = PaginationHelper.DefaultPageSize) : IRequest<IReadOnlyList<InvoiceDto>>;
