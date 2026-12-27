using OrganicOption.Application.Services;
using OrganicOption.Shared.Mediator;

namespace OrganicOption.Application.ApplicationLogic.JobLogic;

/// <summary>Worker: sends the SMS that wait (BR-131).</summary>
public class SendWaitingSmsCommand : IRequest<int>
{
    public class Handler : IRequestHandler<SendWaitingSmsCommand, int>
    {
        private readonly ISmsOutbox _sms;
        public Handler(ISmsOutbox sms) => _sms = sms;
        public Task<int> Handle(SendWaitingSmsCommand request, CancellationToken cancellationToken) => _sms.SendWaitingAsync(cancellationToken);
    }
}
