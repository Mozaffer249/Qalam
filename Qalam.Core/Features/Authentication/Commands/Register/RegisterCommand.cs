using MediatR;
using Qalam.Core.Bases;

namespace Qalam.Core.Features.Authentication.Commands.Register
{
    public class RegisterCommand : IRequest<Response<object>>
    {
        public string? FirstName { get; set; }
        public string? LastName { get; set; }
        public string? Email { get; set; }
        public string? Password { get; set; }
        public string? ConfirmPassword { get; set; }
        public string? PhoneNumber { get; set; }

        /// <summary>Optional FCM / push device token to register on successful account create.</summary>
        public string? DeviceToken { get; set; }

        /// <summary>ios | android | web — defaults to android when DeviceToken is set.</summary>
        public string? DeviceTokenPlatform { get; set; }

        public string? AppVersion { get; set; }
    }
}

