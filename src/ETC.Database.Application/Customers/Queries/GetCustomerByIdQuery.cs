using ETC.Database.Application.Customers.Models;
using MediatR;

namespace ETC.Database.Application.Customers.Queries;

public sealed record GetCustomerByIdQuery(Guid Id) : IRequest<CustomerDto?>;
