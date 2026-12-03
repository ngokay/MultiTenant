using System.ComponentModel.DataAnnotations;
using ETC.Database.Api.Models;
using ETC.Database.Application.Abstractions;
using ETC.Database.Application.Common;
using ETC.Database.Application.Customers.Commands;
using ETC.Database.Application.Customers.Queries;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ETC.Database.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public sealed class CustomersController(
    ISender sender,
    ICurrentTenantDatabase currentTenant) : ControllerBase
{
    /// <summary>Gets a paginated list of customers from the selected tenant database.</summary>
    /// <remarks>Provide X-Tenant-Code in Swagger's Authorize dialog.</remarks>
    /// <param name="page">1-based page index.</param>
    /// <param name="pageSize">Maximum items per page (1-200).</param>
    /// <param name="cancellationToken">Request cancellation token.</param>
    [HttpGet]
    public async Task<IActionResult> Get(
        [FromQuery, Range(1, int.MaxValue)] int page = PaginationHelper.DefaultPage,
        [FromQuery, Range(1, PaginationHelper.MaxPageSize)] int pageSize = PaginationHelper.DefaultPageSize,
        CancellationToken cancellationToken = default)
    {
        var customers = await sender.Send(new GetCustomersQuery(page, pageSize), cancellationToken);

        return Ok(new PagedTenantApiResponse<IReadOnlyList<Application.Customers.Models.CustomerDto>>(
            currentTenant.TenantCode,
            currentTenant.Version,
            page,
            pageSize,
            customers));
    }

    /// <summary>Gets a customer by its identifier.</summary>
    /// <param name="id">Customer identifier.</param>
    /// <param name="cancellationToken">Request cancellation token.</param>
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var customer = await sender.Send(new GetCustomerByIdQuery(id), cancellationToken);
        if (customer is null)
            return NotFound();

        return Ok(new TenantApiResponse<Application.Customers.Models.CustomerDto>(
            currentTenant.TenantCode,
            currentTenant.Version,
            customer));
    }

    /// <summary>Creates a customer in the selected tenant database.</summary>
    /// <param name="request">Customer creation payload.</param>
    /// <param name="cancellationToken">Request cancellation token.</param>
    [HttpPost]
    public async Task<IActionResult> Create(
        [FromBody] CreateCustomerRequest request,
        CancellationToken cancellationToken)
    {
        var customer = await sender.Send(
            new CreateCustomerCommand(request.Name),
            cancellationToken);

        return CreatedAtAction(
            nameof(GetById),
            new { id = customer.Id },
            new TenantApiResponse<Application.Customers.Models.CustomerDto>(
                currentTenant.TenantCode,
                currentTenant.Version,
                customer));
    }
}

/// <summary>Request payload for creating a customer.</summary>
public sealed class CreateCustomerRequest
{
    /// <summary>Customer display name.</summary>
    [Required]
    [StringLength(200, MinimumLength = 1)]
    [RegularExpression(@".*\S.*", ErrorMessage = "Name cannot contain only whitespace.")]
    public string Name { get; init; } = string.Empty;
}
