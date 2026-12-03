namespace ETC.Database.Domain.Customers;

public sealed class Customer
{
    // EF Core uses this constructor when materializing an entity.
    private Customer()
    {
        Name = string.Empty;
    }

    public Customer(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Customer name is required.", nameof(name));

        var normalizedName = name.Trim();
        if (normalizedName.Length > 200)
            throw new ArgumentException("Customer name cannot exceed 200 characters.", nameof(name));

        Id = Guid.NewGuid();
        Name = normalizedName;
        CreatedAt = DateTimeOffset.UtcNow;
    }

    public Guid Id { get; private set; }
    public string Name { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
}
