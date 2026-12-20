namespace BudgetManager.Common;

public interface IMediator
{
    Task<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default);
    Task Send(IRequest request, CancellationToken cancellationToken = default);
}

public interface IRequest<TResponse> { }

public interface IRequestHandler<TRequest, TResponse> where TRequest : IRequest<TResponse>
{
    Task<TResponse> Handle(TRequest request, CancellationToken cancellationToken);
}

public interface IRequest { }

public interface IRequestHandler<TRequest> where TRequest : IRequest
{
    Task Handle(TRequest request, CancellationToken cancellationToken);
}

public interface IRequestAuthorizer
{
    Task AuthorizeAsync(object request, CancellationToken cancellationToken);
}

public class Mediator(IServiceProvider serviceProvider) : IMediator
{
    public async Task<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default)
    {
        await AuthorizeAsync(request, cancellationToken);

        var handlerType = typeof(IRequestHandler<,>).MakeGenericType(request.GetType(), typeof(TResponse));

        return await (Task<TResponse>)Invoke(request, handlerType, cancellationToken);
    }

    public async Task Send(IRequest request, CancellationToken cancellationToken = default)
    {
        await AuthorizeAsync(request, cancellationToken);

        var handlerType = typeof(IRequestHandler<>).MakeGenericType(request.GetType());

        await Invoke(request, handlerType, cancellationToken);
    }

    private Task Invoke(object request, Type handlerType, CancellationToken cancellationToken)
    {
        var handler = serviceProvider.GetService(handlerType)
            ?? throw new InvalidOperationException($"No handler registered for request type {request.GetType()}");

        return (Task)handlerType.GetMethod("Handle")!.Invoke(handler, [request, cancellationToken])!;
    }

    private async Task AuthorizeAsync(object request, CancellationToken cancellationToken)
    {
        var authorizer = serviceProvider.GetService(typeof(IRequestAuthorizer)) as IRequestAuthorizer
            ?? throw new InvalidOperationException($"No {nameof(IRequestAuthorizer)} registered.");

        await authorizer.AuthorizeAsync(request, cancellationToken);
    }
}
