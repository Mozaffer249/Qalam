using System.Security.Claims;
using MediatR;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using Qalam.Core.Bases;
using Qalam.Core.Resources.Shared;
using Qalam.Data.AppMetaData;
using Qalam.Data.DTOs.Admin.ReviewerAccounts;
using Qalam.Data.Entity.Identity;
using StudentEntity = Qalam.Data.Entity.Student.Student;
using Qalam.Infrastructure.Abstracts;
using Qalam.Service.Abstracts;

namespace Qalam.Core.Features.Admin.ReviewerAccounts.Commands.CreateReviewerAccount;

public class CreateReviewerAccountCommandHandler : ResponseHandler,
    IRequestHandler<CreateReviewerAccountCommand, Response<ReviewerAccountAdminDto>>
{
    private readonly IReviewerAccountRepository _repository;
    private readonly IReviewerAccountProvider _provider;
    private readonly IStudentRepository _studentRepository;
    private readonly UserManager<User> _userManager;
    private readonly IHttpContextAccessor _httpContextAccessor;

    public CreateReviewerAccountCommandHandler(
        IReviewerAccountRepository repository,
        IReviewerAccountProvider provider,
        IStudentRepository studentRepository,
        UserManager<User> userManager,
        IHttpContextAccessor httpContextAccessor,
        IStringLocalizer<SharedResources> localizer) : base(localizer)
    {
        _repository = repository;
        _provider = provider;
        _studentRepository = studentRepository;
        _userManager = userManager;
        _httpContextAccessor = httpContextAccessor;
    }

    public async Task<Response<ReviewerAccountAdminDto>> Handle(
        CreateReviewerAccountCommand request,
        CancellationToken cancellationToken)
    {
        var dto = request.Data;
        var currentUserId = GetCurrentUserId();
        if (currentUserId is null)
            return BadRequest<ReviewerAccountAdminDto>("Unable to resolve the current admin user.");

        var fullPhone = $"{dto.PhoneCountryCode}{dto.PhoneNumber}";

        var phoneTaken = await _userManager.Users
            .AnyAsync(u => u.PhoneNumber == fullPhone, cancellationToken);
        if (phoneTaken)
            return BadRequest<ReviewerAccountAdminDto>("A user with this phone number already exists.");

        var emailOwner = await _userManager.FindByEmailAsync(dto.Email);
        if (emailOwner != null)
            return BadRequest<ReviewerAccountAdminDto>("A user with this email already exists.");

        var user = new User
        {
            UserName = fullPhone,
            PhoneNumber = fullPhone,
            PhoneNumberConfirmed = true,
            Email = dto.Email.Trim(),
            NormalizedEmail = dto.Email.Trim().ToUpperInvariant(),
            EmailConfirmed = true,
            FirstName = dto.FirstName.Trim(),
            LastName = dto.LastName.Trim(),
            IsActive = true,
        };
        var tempPassword = "Rev_" + Guid.NewGuid().ToString("N") + "1aA!";
        var createResult = await _userManager.CreateAsync(user, tempPassword);
        if (!createResult.Succeeded)
            return BadRequest<ReviewerAccountAdminDto>(
                string.Join("; ", createResult.Errors.Select(e => e.Description)));

        await _userManager.AddToRoleAsync(user, Roles.Student);

        var studentProfile = new StudentEntity
        {
            UserId = user.Id,
            DomainId = dto.DomainId,
            CurriculumId = dto.CurriculumId,
            LevelId = dto.LevelId,
            GradeId = dto.GradeId,
            Gender = dto.Gender,
            DateOfBirth = dto.DateOfBirth,
            IsMinor = false,
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
        };
        await _studentRepository.AddAsync(studentProfile);

        var reviewer = new ReviewerAccount
        {
            UserId = user.Id,
            Notes = string.IsNullOrWhiteSpace(dto.Notes) ? null : dto.Notes.Trim(),
            IsActive = true,
            CreatedByUserId = currentUserId.Value,
            CreatedAt = DateTime.UtcNow,
        };
        await _repository.AddAsync(reviewer);

        var saved = await _repository.GetByIdWithUserAsync(reviewer.Id, cancellationToken);
        return Success("Reviewer account created", entity: _provider.ToAdminDto(saved ?? reviewer));
    }

    private int? GetCurrentUserId()
    {
        var idClaim = _httpContextAccessor.HttpContext?.User.FindFirstValue(ClaimTypes.NameIdentifier)
                      ?? _httpContextAccessor.HttpContext?.User.FindFirstValue("uid");
        return int.TryParse(idClaim, out var id) ? id : null;
    }
}
