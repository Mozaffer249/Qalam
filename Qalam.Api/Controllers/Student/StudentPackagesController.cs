using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Qalam.Api.Base;
using Qalam.Core.Features.Packages;
using Qalam.Data.AppMetaData;
using Qalam.Data.DTOs.Packages;

namespace Qalam.Api.Controllers.Student;

[Authorize(Roles = Roles.Student + "," + Roles.Guardian)]
public sealed class StudentPackagesController : AppControllerBase
{
    [HttpGet(Router.StudentPackages)]
    public async Task<IActionResult> List([FromQuery] int? courseId, [FromQuery] int? subjectId,
        [FromQuery] string? domainCode, CancellationToken ct)
        => NewResult(await Mediator.Send(new ListPackages(false, courseId, subjectId, domainCode), ct));

    [HttpGet(Router.StudentPackages + "/{id:int}")]
    public async Task<IActionResult> Get(int id, CancellationToken ct)
        => NewResult(await Mediator.Send(new GetPackage(id, false), ct));

    [HttpPost(Router.StudentPackageSubscriptions)]
    public async Task<IActionResult> Create(CreatePackageSubscriptionDto input, CancellationToken ct)
        => NewResult(await Mediator.Send(new CreatePackageSubscription(input), ct));

    [HttpGet(Router.StudentPackageSubscriptions)]
    public async Task<IActionResult> MySubscriptions(CancellationToken ct)
        => NewResult(await Mediator.Send(new ListPackageSubscriptions(), ct));

    [HttpGet(Router.StudentPackageSubscriptions + "/{id:int}")]
    public async Task<IActionResult> Subscription(int id, CancellationToken ct)
        => NewResult(await Mediator.Send(new GetPackageSubscription(id), ct));

    [HttpPost(Router.StudentPackageSubscriptions + "/{id:int}/cancel")]
    public async Task<IActionResult> Cancel(int id, CancellationToken ct)
        => NewResult(await Mediator.Send(new CancelPackageSubscription(id), ct));

    [HttpPost(Router.StudentPackageSubscriptions + "/{id:int}/payment")]
    public async Task<IActionResult> Pay(int id, PackagePaymentInput input, CancellationToken ct)
        => NewResult(await Mediator.Send(new PayPackageSubscription(id, input), ct));
}
