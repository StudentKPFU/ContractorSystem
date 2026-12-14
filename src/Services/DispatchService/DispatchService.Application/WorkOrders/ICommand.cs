using MediatR;

namespace DispatchService.Application.WorkOrders;

/// <summary>
/// Команда, изменяющая состояние.
/// </summary>
/// <typeparam name="TResponse">Результат команды.</typeparam>
/// <remarks>
/// Маркер отличает команды от запросов: транзакционный behavior сохраняет изменения только
/// для <see cref="ICommand{TResponse}"/>.
/// </remarks>
public interface ICommand<TResponse> : IRequest<TResponse>
{
}
