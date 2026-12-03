using ETC.Database.Application.Invoices.Models;
using MediatR;

namespace ETC.Database.Application.Invoices.Queries;

public sealed record GetInvoiceByIdQuery(Guid Id, DateTime IssueDate)
    : IRequest<InvoiceDto?>;
