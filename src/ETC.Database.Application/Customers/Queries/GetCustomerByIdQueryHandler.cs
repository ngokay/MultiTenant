using ETC.Database.Application.Abstractions;
using ETC.Database.Application.Customers.Models;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ETC.Database.Application.Customers.Queries;

public sealed class GetCustomerByIdQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetCustomerByIdQuery, CustomerDto?>
{
    public async Task<CustomerDto?> Handle(
        GetCustomerByIdQuery request,
        CancellationToken cancellationToken)
    {
        return await dbContext.Customers
            .AsNoTracking()
            .Where(customer => customer.Id == request.Id)
            .Select(customer => new CustomerDto(
                customer.Id,
                customer.Name,
                customer.CreatedAt))
            .SingleOrDefaultAsync(cancellationToken);
    }
}
