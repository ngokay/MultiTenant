using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using ETC.Database.Api.Models;
using ETC.Database.Api.Serialization;
using ETC.Database.Application.Abstractions;
using ETC.Database.Application.Common;
using ETC.Database.Application.Invoices.Commands;
using ETC.Database.Application.Invoices.Models;
using ETC.Database.Application.Invoices.Queries;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ETC.Database.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public sealed class InvoicesController(
    ISender sender,
    ICurrentTenantDatabase currentTenant) : ControllerBase
{
    /// <summary>Gets a paginated list of invoices in the selected tenant database.</summary>
    /// <param name="page">1-based page index.</param>
    /// <param name="pageSize">Maximum items per page (1-200).</param>
    /// <param name="cancellationToken">Request cancellation token.</param>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(
        [FromQuery, Range(1, int.MaxValue)] int page = PaginationHelper.DefaultPage,
        [FromQuery, Range(1, PaginationHelper.MaxPageSize)] int pageSize = PaginationHelper.DefaultPageSize,
        CancellationToken cancellationToken = default)
    {
        var invoices = await sender.Send(new GetInvoicesQuery(page, pageSize), cancellationToken);

        return Ok(new PagedTenantApiResponse<IReadOnlyList<InvoiceDto>>(
            currentTenant.TenantCode,
            currentTenant.Version,
            page,
            pageSize,
            invoices));
    }

    /// <summary>Gets an invoice and its detail lines by its composite key.</summary>
    /// <param name="id">Invoice UUID.</param>
    /// <param name="issueDate">Partition key; must match the invoice IssueDate (UTC).</param>
    /// <param name="cancellationToken">Request cancellation token.</param>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(
        Guid id,
        [FromQuery] DateTime issueDate,
        CancellationToken cancellationToken)
    {
        var invoice = await sender.Send(
            new GetInvoiceByIdQuery(id, DateTime.SpecifyKind(issueDate, DateTimeKind.Utc)),
            cancellationToken);

        if (invoice is null)
            return NotFound();

        return Ok(new TenantApiResponse<InvoiceDto>(
            currentTenant.TenantCode,
            currentTenant.Version,
            invoice));
    }

    /// <summary>Creates an invoice and its detail lines in the selected tenant database.</summary>
    /// <param name="request">Invoice creation payload.</param>
    /// <param name="cancellationToken">Request cancellation token.</param>
    [HttpPost]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Create(
        [FromBody] CreateInvoiceRequest request,
        CancellationToken cancellationToken)
    {
        var createdBy = User.Identity?.Name
            ?? User.FindFirst("sub")?.Value
            ?? "api";

        var invoice = await sender.Send(new CreateInvoiceCommand(
            request.TenantId,
            request.SeriesId,
            request.IssueDate,
            request.IdempotencyKey,
            request.PartnerRef,
            request.OrderNumber,
            request.SellerName,
            request.SellerTaxCode,
            request.SellerAddress,
            request.SellerPhone,
            request.SellerEmail,
            request.SellerBankAccount,
            request.SellerBankName,
            request.IssuerName,
            request.IssuerTaxCode,
            request.IssuerAddress,
            request.BuyerTaxCode,
            request.BuyerName,
            request.TotalAmount,
            request.VatAmount,
            request.CurrencyCode,
            request.DelegateeTenantId,
            request.RelatedInvoiceId,
            request.RelationType,
            createdBy,
            request.Details.Select(detail => new CreateInvoiceDetailCommand(
                detail.No,
                detail.ItemCode,
                detail.ItemName,
                detail.Unit,
                detail.Quantity,
                detail.UnitPrice,
                detail.Amount,
                detail.VatRate,
                detail.VatAmount)).ToList()),
            cancellationToken);

        return CreatedAtAction(
            nameof(GetById),
            new { id = invoice.Id, issueDate = invoice.IssueDate },
            new TenantApiResponse<InvoiceDto>(
                currentTenant.TenantCode,
                currentTenant.Version,
                invoice));
    }
}

/// <summary>Request body for creating an invoice.</summary>
public sealed class CreateInvoiceRequest
{
    [JsonConverter(typeof(InvalidGuidAsEmptyConverter))]
    public Guid TenantId { get; init; }

    public int SeriesId { get; init; }

    public DateTime IssueDate { get; init; }

    public string IdempotencyKey { get; init; } = string.Empty;

    public string? PartnerRef { get; init; }

    public string? OrderNumber { get; init; }

    public string SellerName { get; init; } = string.Empty;

    public string SellerTaxCode { get; init; } = string.Empty;

    public string SellerAddress { get; init; } = string.Empty;

    public string? SellerPhone { get; init; }

    public string? SellerEmail { get; init; }

    public string? SellerBankAccount { get; init; }

    public string? SellerBankName { get; init; }

    public string? IssuerName { get; init; }

    public string? IssuerTaxCode { get; init; }

    public string? IssuerAddress { get; init; }

    public string? BuyerTaxCode { get; init; }

    public string? BuyerName { get; init; }

    public decimal TotalAmount { get; init; }

    public decimal? VatAmount { get; init; }

    public string CurrencyCode { get; init; } = "VND";

    public Guid? DelegateeTenantId { get; init; }

    public Guid? RelatedInvoiceId { get; init; }

    public int? RelationType { get; init; }

    public List<CreateInvoiceDetailRequest> Details { get; init; } = [];
}

/// <summary>Invoice detail line in the create request.</summary>
public sealed class CreateInvoiceDetailRequest
{
    public int No { get; init; }

    public string? ItemCode { get; init; }

    public string ItemName { get; init; } = string.Empty;

    public string? Unit { get; init; }

    public decimal? Quantity { get; init; }

    public decimal? UnitPrice { get; init; }

    public decimal Amount { get; init; }

    public string? VatRate { get; init; }

    public decimal? VatAmount { get; init; }
}
