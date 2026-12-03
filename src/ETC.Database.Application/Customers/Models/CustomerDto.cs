namespace ETC.Database.Application.Customers.Models;

public sealed record CustomerDto(Guid Id, string Name, DateTimeOffset CreatedAt);
