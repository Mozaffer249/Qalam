using FluentValidation;
using MediatR;
using Microsoft.Extensions.Localization;
using Qalam.Core.Bases;
using Qalam.Core.Contracts;
using Qalam.Core.Resources.Shared;
using Qalam.Data.DTOs.Packages;
using Qalam.Service.Abstracts;
using Qalam.Service.Packages;

namespace Qalam.Core.Features.Packages;

public sealed record ListPackages(bool Admin, int? CourseId, int? SubjectId, string? DomainCode)
    : IRequest<Response<List<PackageDto>>>;
public sealed record GetPackage(int Id, bool Admin) : IRequest<Response<PackageDto>>;
public sealed record FindPackageCourses(string? Search, int? SubjectId, string? DomainCode)
    : IRequest<Response<List<PackageCourseDto>>>;
public sealed record SavePackage(int? Id, SavePackageDto Input) : IRequest<Response<PackageDto>>, IAuthenticatedRequest
{
    public int UserId { get; set; }
}
public sealed record ChangePackageStatus(int Id, int Revision, bool Active, bool Delete = false)
    : IRequest<Response<PackageDto>>, IAuthenticatedRequest
{
    public int UserId { get; set; }
}
public sealed record CreatePackageSubscription(CreatePackageSubscriptionDto Input)
    : IRequest<Response<PackageSubscriptionDto>>, IAuthenticatedRequest
{
    public int UserId { get; set; }
}
public sealed record ListPackageSubscriptions : IRequest<Response<List<PackageSubscriptionDto>>>, IAuthenticatedRequest
{
    public int UserId { get; set; }
}
public sealed record GetPackageSubscription(int Id) : IRequest<Response<PackageSubscriptionDto>>, IAuthenticatedRequest
{
    public int UserId { get; set; }
}
public sealed record CancelPackageSubscription(int Id) : IRequest<Response<PackageSubscriptionDto>>, IAuthenticatedRequest
{
    public int UserId { get; set; }
}
public sealed record PayPackageSubscription(int Id, PackagePaymentInput Input)
    : IRequest<Response<PackageCheckoutResultDto>>, IAuthenticatedRequest
{
    public int UserId { get; set; }
}

public sealed class PackageHandlers(PackageCatalogService catalog, PackageSubscriptionService subscriptions,
    PackageSettlementService settlement, IPaymentIntentService payments, IStringLocalizer<SharedResources> localizer)
    : ResponseHandler(localizer),
    IRequestHandler<ListPackages, Response<List<PackageDto>>>,
    IRequestHandler<GetPackage, Response<PackageDto>>,
    IRequestHandler<FindPackageCourses, Response<List<PackageCourseDto>>>,
    IRequestHandler<SavePackage, Response<PackageDto>>,
    IRequestHandler<ChangePackageStatus, Response<PackageDto>>,
    IRequestHandler<CreatePackageSubscription, Response<PackageSubscriptionDto>>,
    IRequestHandler<ListPackageSubscriptions, Response<List<PackageSubscriptionDto>>>,
    IRequestHandler<GetPackageSubscription, Response<PackageSubscriptionDto>>,
    IRequestHandler<CancelPackageSubscription, Response<PackageSubscriptionDto>>,
    IRequestHandler<PayPackageSubscription, Response<PackageCheckoutResultDto>>
{
    public Task<Response<List<PackageDto>>> Handle(ListPackages q, CancellationToken ct)
        => Run(() => catalog.ListAsync(q.Admin, q.CourseId, q.SubjectId, q.DomainCode, ct));

    public Task<Response<PackageDto>> Handle(GetPackage q, CancellationToken ct)
        => Run(() => catalog.GetAsync(q.Id, q.Admin, ct));

    public Task<Response<List<PackageCourseDto>>> Handle(FindPackageCourses q, CancellationToken ct)
        => Run(() => catalog.EligibleCoursesAsync(q.Search, q.SubjectId, q.DomainCode, ct));

    public Task<Response<PackageDto>> Handle(SavePackage q, CancellationToken ct)
        => Run(() => catalog.SaveAsync(q.Id, q.Input, q.UserId, ct));

    public Task<Response<PackageDto>> Handle(ChangePackageStatus q, CancellationToken ct)
        => Run(() => catalog.ChangeStatusAsync(q.Id, q.Revision, q.Active, q.Delete, q.UserId, ct));

    public Task<Response<PackageSubscriptionDto>> Handle(CreatePackageSubscription q, CancellationToken ct)
        => Run(() => subscriptions.CreateAsync(q.UserId, q.Input, ct));

    public Task<Response<List<PackageSubscriptionDto>>> Handle(ListPackageSubscriptions q, CancellationToken ct)
        => Run(() => subscriptions.ListAsync(q.UserId, ct));

    public Task<Response<PackageSubscriptionDto>> Handle(GetPackageSubscription q, CancellationToken ct)
        => Run(() => subscriptions.GetAsync(q.Id, q.UserId, ct));

    public Task<Response<PackageSubscriptionDto>> Handle(CancelPackageSubscription q, CancellationToken ct)
        => Run(() => subscriptions.CancelAsync(q.Id, q.UserId, ct));

    public Task<Response<PackageCheckoutResultDto>> Handle(PayPackageSubscription q, CancellationToken ct)
        => Run(async () =>
        {
            if (q.Input.Method != "card")
                return new PackageCheckoutResultDto(Payment: await settlement.PayAsync(q.Id, q.UserId, q.Input.Method, ct));
            var intent = await payments.CreatePackageAsync(q.Id, q.UserId, q.Input.AppReturnUrl, ct);
            return intent.Succeeded
                ? new PackageCheckoutResultDto(Intent: intent.Intent)
                : throw new PackageException("PackagePaymentUnavailable");
        });

    private async Task<Response<T>> Run<T>(Func<Task<T>> work)
    {
        try
        {
            return Success(entity: await work());
        }
        catch (PackageException ex)
        {
            var message = localizer[ex.Code].Value;
            var response = ex.Code switch
            {
                "PackageNotFound" or "PackageSubscriptionNotFound" => NotFound<T>(message),
                "PackageLearnerForbidden" => Forbidden<T>(message),
                "PackageDuplicate" or "PackageChanged" or "PackageCheckoutKeyUsed" => Conflict<T>(message),
                _ => BadRequest<T>(message)
            };
            response.Meta = new { code = ex.Code };
            return response;
        }
    }
}

public sealed class SavePackageValidator : AbstractValidator<SavePackage>
{
    public SavePackageValidator(IStringLocalizer<SharedResources> localizer)
    {
        var invalid = localizer["PackageInvalidDefinition"].Value;
        RuleFor(x => x.Input.NameAr).NotEmpty().MaximumLength(100).WithMessage(invalid);
        RuleFor(x => x.Input.NameEn).NotEmpty().MaximumLength(100).WithMessage(invalid);
        RuleFor(x => x.Input.DescriptionAr).MaximumLength(1000).WithMessage(invalid);
        RuleFor(x => x.Input.DescriptionEn).MaximumLength(1000).WithMessage(invalid);
        RuleFor(x => x.Input.OriginalPrice).InclusiveBetween(0.01m, 1000000m)
            .PrecisionScale(9, 2, true).WithMessage(invalid);
        RuleFor(x => x.Input.DiscountPercent).InclusiveBetween(0m, 100m).PrecisionScale(5, 2, true).WithMessage(invalid);
        RuleFor(x => x.Input.SaleStartsAt).GreaterThan(DateTimeOffset.MinValue).WithMessage(invalid);
        RuleFor(x => x.Input.SaleEndsAt).GreaterThan(x => x.Input.SaleStartsAt).WithMessage(invalid);
        RuleFor(x => x.Input.StudyDays).InclusiveBetween(1, 730).WithMessage(invalid);
        RuleFor(x => x.Input.Courses).Cascade(CascadeMode.Stop).NotEmpty().WithMessage(invalid)
            .Must(x => x.Count <= 50 && x.All(i => i != null && i.SubjectId > 0 && i.CourseId > 0)
                && x.Select(i => i.SubjectId).Distinct().Count() == x.Count
                && x.Select(i => i.CourseId).Distinct().Count() == x.Count).WithMessage(invalid);
    }
}

public sealed class CreatePackageSubscriptionValidator : AbstractValidator<CreatePackageSubscription>
{
    public CreatePackageSubscriptionValidator(IStringLocalizer<SharedResources> localizer)
    {
        var invalid = localizer["PackageInvalidCourses"].Value;
        RuleFor(x => x.Input.PackageId).GreaterThan(0).WithMessage(invalid);
        RuleFor(x => x.Input.PackageRevision).GreaterThan(0).WithMessage(invalid);
        RuleFor(x => x.Input.CheckoutKey).NotEmpty().WithMessage(invalid);
        RuleFor(x => x.Input.PrimaryStudentId).GreaterThan(0).When(x => x.Input.PrimaryStudentId.HasValue);
        RuleFor(x => x.Input.GroupStudentIds).NotNull().Must(x => x != null && x.Count <= 100 && x.All(i => i > 0))
            .WithMessage(localizer["PackageInvalidGroup"].Value);
        RuleFor(x => x.Input.Bookings).Cascade(CascadeMode.Stop).NotEmpty().WithMessage(invalid)
            .Must(x => x.Count <= 50 && x.All(i => i != null && i.CourseId > 0 && i.Slots is { Count: > 0 and <= 500 }
                && i.Slots.All(s => s != null && s.SessionNumber > 0 && s.TeacherAvailabilityId > 0))
                && x.Select(i => i.CourseId).Distinct().Count() == x.Count).WithMessage(invalid);
    }
}

public sealed class PayPackageSubscriptionValidator : AbstractValidator<PayPackageSubscription>
{
    public PayPackageSubscriptionValidator(IStringLocalizer<SharedResources> localizer)
    {
        RuleFor(x => x.Input.Method).Must(x => x is "card" or "wallet" or "mock" or "free")
            .WithMessage(localizer["PackageInvalidPaymentMethod"].Value);
        RuleFor(x => x.Input.AppReturnUrl).MaximumLength(1000);
    }
}
