using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using Qalam.Core.Bases;
using Qalam.Core.Resources.Shared;
using Qalam.Service.Packages;
using Qalam.Api.Base;
using Qalam.Core.Features.Packages;
using Qalam.Data.AppMetaData;
using Qalam.Data.DTOs.Packages;

namespace Qalam.Api.Controllers.Admin;

[Authorize(Roles = Roles.Admin + "," + Roles.SuperAdmin)]
[Route(Router.AdminPackages)]
public sealed class PackagesController : AppControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct)
        => NewResult(await Mediator.Send(new ListPackages(true, null, null, null), ct));

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Get(int id, CancellationToken ct)
        => NewResult(await Mediator.Send(new GetPackage(id, true), ct));

    [HttpGet("price")]
    public IActionResult Price([FromQuery] decimal originalPrice, [FromQuery] decimal discountPercent,
        [FromServices] IStringLocalizer<SharedResources> localizer)
    {
        var responses = new ResponseHandler(localizer);
        if (originalPrice is < 0.01m or > 1000000m || discountPercent is < 0m or > 100m
            || decimal.Round(originalPrice, 2) != originalPrice || decimal.Round(discountPercent, 2) != discountPercent)
            return NewResult(responses.BadRequest<PackagePriceDto>(localizer["PackageInvalidDefinition"]));
        return NewResult(responses.Success(entity: PackageRules.Price(originalPrice, discountPercent)));
    }

    [HttpGet("eligible-courses")]
    public async Task<IActionResult> Courses([FromQuery] string? search, [FromQuery] int? subjectId,
        [FromQuery] string? domainCode, CancellationToken ct)
        => NewResult(await Mediator.Send(new FindPackageCourses(search, subjectId, domainCode), ct));

    [HttpPost]
    public async Task<IActionResult> Create(SavePackageDto input, CancellationToken ct)
        => NewResult(await Mediator.Send(new SavePackage(null, input), ct));

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, SavePackageDto input, CancellationToken ct)
        => NewResult(await Mediator.Send(new SavePackage(id, input), ct));

    [HttpPatch("{id:int}/status")]
    public async Task<IActionResult> Status(int id, PackageStatusInput input, CancellationToken ct)
        => NewResult(await Mediator.Send(new ChangePackageStatus(id, input.Revision, input.IsActive), ct));

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, [FromQuery] int revision, CancellationToken ct)
        => NewResult(await Mediator.Send(new ChangePackageStatus(id, revision, false, true), ct));
}
