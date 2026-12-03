using ETC.Database.Application.Abstractions;
using ETC.Database.Application.Common;
using ETC.Database.Application.Customers.Models;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ETC.Database.Application.Customers.Queries;

public sealed class GetCustomersQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetCustomersQuery, IReadOnlyList<CustomerDto>>
{
    public async Task<IReadOnlyList<CustomerDto>> Handle(
        GetCustomersQuery request,
        CancellationToken cancellationToken)
    {
        var (page, pageSize) = PaginationHelper.Normalize(request.Page, request.PageSize);

        return await dbContext.Customers
            .AsNoTracking()
            .OrderBy(customer => customer.Name)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(customer => new CustomerDto(
                customer.Id,
                customer.Name,
                customer.CreatedAt))
            .ToListAsync(cancellationToken);
    }
}
