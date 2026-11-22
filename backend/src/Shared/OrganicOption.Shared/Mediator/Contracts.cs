namespace OrganicOption.Shared.Mediator;

/// <summary>Marker for a request that returns <typeparamref name="TResponse"/>.</summary>
public interface IRequest<out TResponse>
{
}

/// <summary>Handles a request. Handlers are nested classes named <c>Handler</c> inside the request class.</summary>
public interface IRequestHandler<in TRequest, TResponse> where TRequest : IRequest<TResponse>
{
    Task<TResponse> Handle(TRequest request, CancellationToken cancellationToken);
}

/// <summary>Free, lightweight drop-in replacement for MediatR.IMediator (same as the reference service).</summary>
public interface IMediator
{
    Task<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default);
}
