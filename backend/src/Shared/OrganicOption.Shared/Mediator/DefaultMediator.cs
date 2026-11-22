using System.Collections.Concurrent;
using System.Reflection;
using System.Runtime.ExceptionServices;
using FluentValidation;
using FluentValidation.Results;

namespace OrganicOption.Shared.Mediator;

/// <summary>
/// Resolves the handler for a request from DI, runs the FluentValidation validators registered for the request
/// type and invokes the handler. Handler exceptions propagate unchanged so that
/// <see cref="Middlewares.ExceptionHandlerMiddleware"/> sees the original exception type.
/// </summary>
public sealed class DefaultMediator : IMediator
{
    private static readonly ConcurrentDictionary<(Type, Type), MethodInfo> HandleMethodCache = new();
    private readonly IServiceProvider _serviceProvider;

    public DefaultMediator(IServiceProvider serviceProvider)
    {
        _serviceProvider = serviceProvider ?? throw new ArgumentNullException(nameof(serviceProvider));
    }

    public async Task<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var requestType = request.GetType();
        var responseType = typeof(TResponse);
        var handlerInterfaceType = typeof(IRequestHandler<,>).MakeGenericType(requestType, responseType);

        var handler = _serviceProvider.GetService(handlerInterfaceType)
            ?? throw new InvalidOperationException(
                $"No handler registered for request type '{requestType.FullName}'. Register it with AddMediator().");

        var handleMethod = HandleMethodCache.GetOrAdd((requestType, responseType), _ =>
            handlerInterfaceType.GetMethod("Handle", BindingFlags.Public | BindingFlags.Instance, null,
                new[] { requestType, typeof(CancellationToken) }, null)
            ?? throw new InvalidOperationException($"Handler '{handlerInterfaceType.FullName}' has no Handle method."));

        await ValidateAsync(request, requestType, cancellationToken);

        object? result;
        try
        {
            result = handleMethod.Invoke(handler, new object[] { request, cancellationToken });
        }
        catch (TargetInvocationException ex)
        {
            ExceptionDispatchInfo.Capture(ex.InnerException ?? ex).Throw();
            throw;
        }

        if (result is Task<TResponse> task)
            return await task;

        throw new InvalidOperationException(
            $"Handler did not return Task<{responseType.Name}>. Got: {result?.GetType().FullName ?? "null"}");
    }

    private async Task ValidateAsync(object request, Type requestType, CancellationToken cancellationToken)
    {
        var validatorType = typeof(IValidator<>).MakeGenericType(requestType);
        if (_serviceProvider.GetService(typeof(IEnumerable<>).MakeGenericType(validatorType)) is not IEnumerable<IValidator> validators)
            return;

        var failures = new List<ValidationFailure>();
        foreach (var validator in validators)
        {
            var result = await validator.ValidateAsync(new ValidationContext<object>(request), cancellationToken);
            failures.AddRange(result.Errors.Where(f => f != null));
        }

        if (failures.Count != 0)
            throw new Exceptions.ValidationException(failures);
    }
}
