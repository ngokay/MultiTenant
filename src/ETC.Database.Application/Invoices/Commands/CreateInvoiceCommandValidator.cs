using FluentValidation;

namespace ETC.Database.Application.Invoices.Commands;

public sealed class CreateInvoiceCommandValidator : AbstractValidator<CreateInvoiceCommand>
{
    public CreateInvoiceCommandValidator(IValidator<CreateInvoiceDetailCommand> detailValidator)
    {
        RuleFor(command => command.TenantId).NotEmpty().WithMessage("TenantId is required.");
        RuleFor(command => command.SeriesId).GreaterThan(0);
        RuleFor(command => command.IssueDate).NotEqual(default(DateTime));
        RuleFor(command => command.IdempotencyKey).Must(NotBeBlank)
            .WithMessage("IdempotencyKey is required.").MaximumLength(200);

        RuleFor(command => command.PartnerRef).MaximumLength(100);
        RuleFor(command => command.OrderNumber).MaximumLength(100);

        RuleFor(command => command.SellerName).Must(NotBeBlank)
            .WithMessage("SellerName is required.").MaximumLength(500);
        RuleFor(command => command.SellerTaxCode).Must(NotBeBlank)
            .WithMessage("SellerTaxCode is required.").MaximumLength(50);
        RuleFor(command => command.SellerAddress).Must(NotBeBlank)
            .WithMessage("SellerAddress is required.").MaximumLength(1000);

        RuleFor(command => command.SellerPhone).MaximumLength(30);
        RuleFor(command => command.SellerEmail).EmailAddress()
            .When(command => !string.IsNullOrWhiteSpace(command.SellerEmail));
        RuleFor(command => command.SellerEmail).MaximumLength(254);
        RuleFor(command => command.SellerBankAccount).MaximumLength(100);
        RuleFor(command => command.SellerBankName).MaximumLength(200);
        RuleFor(command => command.IssuerName).MaximumLength(500);
        RuleFor(command => command.IssuerTaxCode).MaximumLength(50);
        RuleFor(command => command.IssuerAddress).MaximumLength(1000);
        RuleFor(command => command.BuyerTaxCode).MaximumLength(50);
        RuleFor(command => command.BuyerName).MaximumLength(500);

        RuleFor(command => command.TotalAmount).GreaterThanOrEqualTo(0);
        RuleFor(command => command.VatAmount).GreaterThanOrEqualTo(0)
            .When(command => command.VatAmount.HasValue);
        RuleFor(command => command.CurrencyCode).NotEmpty().Length(3);

        RuleFor(command => command.RelationType).InclusiveBetween(1, 2)
            .When(command => command.RelationType.HasValue);
        RuleFor(command => command)
            .Must(command => command.RelatedInvoiceId.HasValue == command.RelationType.HasValue)
            .WithMessage("RelatedInvoiceId and RelationType must be provided together.")
            .OverridePropertyName(nameof(CreateInvoiceCommand.RelatedInvoiceId));

        RuleFor(command => command.Details)
            .NotNull()
            .NotEmpty()
            .Must(details => details is null ||
                             (details.All(detail => detail is not null) &&
                              details.Select(detail => detail.No).Distinct().Count() == details.Count))
            .WithMessage("Details cannot contain null items and line numbers must be unique.");
        RuleForEach(command => command.Details).SetValidator(detailValidator);
    }

    internal static bool NotBeBlank(string? value) => !string.IsNullOrWhiteSpace(value);
}

public sealed class CreateInvoiceDetailCommandValidator : AbstractValidator<CreateInvoiceDetailCommand>
{
    public CreateInvoiceDetailCommandValidator()
    {
        RuleFor(detail => detail.No).GreaterThan(0);
        RuleFor(detail => detail.ItemCode).MaximumLength(100);
        RuleFor(detail => detail.ItemName).Must(CreateInvoiceCommandValidator.NotBeBlank)
            .WithMessage("ItemName is required.").MaximumLength(1000);
        RuleFor(detail => detail.Unit).MaximumLength(50);
        RuleFor(detail => detail.Quantity).GreaterThanOrEqualTo(0)
            .When(detail => detail.Quantity.HasValue);
        RuleFor(detail => detail.UnitPrice).GreaterThanOrEqualTo(0)
            .When(detail => detail.UnitPrice.HasValue);
        RuleFor(detail => detail.Amount).GreaterThanOrEqualTo(0);
        RuleFor(detail => detail.VatRate).MaximumLength(20);
        RuleFor(detail => detail.VatAmount).GreaterThanOrEqualTo(0)
            .When(detail => detail.VatAmount.HasValue);
    }
}
