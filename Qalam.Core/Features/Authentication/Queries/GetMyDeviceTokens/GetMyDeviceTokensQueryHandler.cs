using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using Qalam.Core.Bases;
using Qalam.Core.Resources.Shared;
using Qalam.Data.DTOs.Account;
using Qalam.Infrastructure.context;

namespace Qalam.Core.Features.Authentication.Queries.GetMyDeviceTokens;

public class GetMyDeviceTokensQueryHandler : ResponseHandler,
    IRequestHandler<GetMyDeviceTokensQuery, Response<List<MyDeviceTokenDto>>>
{
    private readonly ApplicationDBContext _db;

    public GetMyDeviceTokensQueryHandler(
        ApplicationDBContext db,
        IStringLocalizer<SharedResources> localizer) : base(localizer)
    {
        _db = db;
    }

    public async Task<Response<List<MyDeviceTokenDto>>> Handle(
        GetMyDeviceTokensQuery request,
        CancellationToken cancellationToken)
    {
        var rows = await _db.UserDeviceTokens
            .AsNoTracking()
            .Where(t => t.UserId == request.UserId)
            .OrderByDescending(t => t.LastSeenAt)
            .Select(t => new MyDeviceTokenDto
            {
                Id = t.Id,
                Platform = t.Platform,
                AppVersion = t.AppVersion,
                IsActive = t.IsActive,
                CreatedAt = t.CreatedAt,
                LastSeenAt = t.LastSeenAt,
            })
            .ToListAsync(cancellationToken);

        return Success(entity: rows);
    }
}
