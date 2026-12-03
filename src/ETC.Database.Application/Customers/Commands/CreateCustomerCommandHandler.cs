using ETC.Database.Application.Abstractions;
using ETC.Database.Application.Customers.Models;
using ETC.Database.Domain.Customers;
using MediatR;

namespace ETC.Database.Application.Customers.Commands;

public sealed class CreateCustomerCommandHandler(IApplicationDbContext dbContext)
    : IRequestHandler<CreateCustomerCommand, CustomerDto>
{
    public async Task<CustomerDto> Handle(
        CreateCustomerCommand request,
        CancellationToken cancellationToken)
    {
        var customer = new Customer(request.Name);
        dbContext.Customers.Add(customer);
        await dbContext.SaveChangesAsync(cancellationToken);

        return new CustomerDto(customer.Id, customer.Name, customer.CreatedAt);
    }
}
