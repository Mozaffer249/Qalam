using MediatR;
using Qalam.Core.Bases;

namespace Qalam.Core.Features.Messaging.Commands.SendTestPush;

public class SendTestPushCommand : IRequest<Response<string>>
{
    public string DeviceToken { get; set; } = "";
    public string Title { get; set; } = "Test from Qalam";
    public string Body { get; set; } = "Push pipeline is live.";
}
