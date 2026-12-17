using Rakushu.Domain.Common.Contract;
using Rakushu.Domain.Entities.Identity.User;
using Rakushu.Domain.Entities.Srs.SavedItem;

namespace Rakushu.Domain.Entities.Srs.QuizAttempt;

public interface IQuizAttemptRepository : IBaseRepository<QuizAttempt, QuizAttemptId>
{
	Task<QuizAttempt?> GetByIdWithItemsAndQuizAsync(QuizAttemptId id, CancellationToken cancellationToken = default);

	Task<QuizAttempt?> GetActiveAttemptForUserAsync(UserId userId, CancellationToken cancellationToken = default);

	void RemoveItems(IEnumerable<QuizAttemptItem.QuizAttemptItem> items);

	Task<(IReadOnlyList<QuizAttempt> Items, int TotalCount)> GetAttemptsByUserAsync(
		UserId userId,
		QuizAttemptStatus? status,
		int pageNumber,
		int pageSize,
		CancellationToken cancellationToken = default);

	Task<IReadOnlyDictionary<Guid, QuizItemAnswerHistory>> GetAnswerHistoryBySavedItemAsync(
		UserId userId,
		IReadOnlyCollection<SavedItemId> savedItemIds,
		QuizAttemptId excludeAttemptId,
		DateTimeOffset? beforeCompletedAt = null,
		QuizAttemptMode? mode = null,
		CancellationToken cancellationToken = default);

	Task<IReadOnlyDictionary<Guid, IReadOnlyList<QuizItemFeedbackHistory>>> GetFeedbackHistoryBySavedItemAsync(
		UserId userId,
		IReadOnlyCollection<SavedItemId> savedItemIds,
		QuizAttemptId excludeAttemptId,
		int maxEntriesPerItem = 3,
		DateTimeOffset? beforeCompletedAt = null,
		QuizAttemptMode? mode = null,
		CancellationToken cancellationToken = default);

	Task<IReadOnlyList<QuizAttemptId>> GetPendingEvaluationAttemptIdsAsync(
		int maxCount,
		CancellationToken cancellationToken = default);

	Task<IReadOnlyList<QuizAttempt>> GetStaleAttemptsAsync(
		DateTimeOffset now,
		int maxCount,
		CancellationToken cancellationToken = default);

	Task<QuizAnswerSummary> GetAnswerSummaryByUserAsync(
		UserId userId,
		DateTimeOffset now,
		CancellationToken cancellationToken = default);

	Task<IReadOnlyDictionary<Guid, Guid>> GetLastBankQuestionIdBySavedItemAsync(
		UserId userId,
		IReadOnlyCollection<SavedItemId> savedItemIds,
		CancellationToken cancellationToken = default);
}

public sealed record QuizAnswerSummary(
	int CorrectCount,
	int IncorrectCount,
	int UnansweredCount);

public sealed record QuizItemAnswerHistory(
	int TotalAttempts,
	int CorrectAttempts,
	int IncorrectAttempts,
	int ConsecutiveCorrectAttempts = 0);

public sealed record QuizItemFeedbackHistory(
	Guid AttemptItemId,
	DateTimeOffset AnsweredAt,
	bool IsCorrect,
	string? SelectedAnswer,
	string? ChoicesSnapshot,
	string? CorrectAnswerSnapshot,
	string? FeedbackSnapshot,
	string? QuestionText = null);
