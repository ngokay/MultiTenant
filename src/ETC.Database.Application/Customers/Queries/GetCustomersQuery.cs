using ETC.Database.Application.Common;
using ETC.Database.Application.Customers.Models;
using MediatR;

namespace ETC.Database.Application.Customers.Queries;

public sealed record GetCustomersQuery(
    int Page = PaginationHelper.DefaultPage,
    int PageSize = PaginationHelper.DefaultPageSize) : IRequest<IReadOnlyList<CustomerDto>>;
