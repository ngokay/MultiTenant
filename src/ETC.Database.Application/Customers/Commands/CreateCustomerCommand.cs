using ETC.Database.Application.Customers.Models;
using MediatR;

namespace ETC.Database.Application.Customers.Commands;

public sealed record CreateCustomerCommand(string Name) : IRequest<CustomerDto>;
