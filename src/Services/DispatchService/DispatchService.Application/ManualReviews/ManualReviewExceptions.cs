namespace DispatchService.Application.ManualReviews;

/// <summary>Ручной разбор не найден.</summary>
public sealed class ManualReviewNotFoundException(Guid manualReviewId)
    : Exception($"Ручной разбор {manualReviewId} не найден.");

/// <summary>Состояние разбора не позволяет выполнить операцию.</summary>
public sealed class ManualReviewStateConflictException(string message) : Exception(message);

/// <summary>Некорректное решение или его параметры.</summary>
public sealed class ManualReviewValidationException(string message) : Exception(message);
