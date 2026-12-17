namespace Rakushu.Application.Abstractions.Infrastructure.AiService;

public interface IQuizContentGenerator
{
	Task<IReadOnlyDictionary<Guid, string>> GenerateAdaptiveFeedbackAsync(
		IReadOnlyList<QuizFeedbackPrompt> questions,
		CancellationToken cancellationToken = default);
}

public sealed record QuizFeedbackPrompt(
	Guid QuestionId,
	Guid SavedItemId,
	bool IsCorrect,
	int PreviousAttemptCount,
	int PreviousIncorrectCount,
	IReadOnlyList<QuizFeedbackHistoryEntry> PreviousFeedbackHistory,
	string? QuestionPrompt = null,
	string? Reading = null,
	string? SelectedAnswer = null,
	string? CorrectAnswer = null,
	string? Explanation = null,
	int? PreviousConsecutiveCorrectCount = null,
	string? Expression = null,
	string? Meaning = null,
	string? QuestionType = null)
{
	public string LearningContext
	{
		get
		{
			if (PreviousAttemptCount <= 0)
			{
				return IsCorrect ? "FirstCorrect" : "FirstIncorrect";
			}

			var lastAttempt = PreviousFeedbackHistory?.FirstOrDefault();
			if (IsCorrect)
			{
				if (lastAttempt is { IsCorrect: false } ||
					(lastAttempt is null && (PreviousConsecutiveCorrectCount == 0 || PreviousIncorrectCount >= PreviousAttemptCount)))
				{
					return "CorrectAfterPriorMistakes";
				}

				return "CorrectAgain";
			}

			if (lastAttempt is { IsCorrect: true } ||
				(lastAttempt is null && PreviousConsecutiveCorrectCount > 0))
			{
				return "IncorrectAfterPriorCorrect";
			}

			return PreviousIncorrectCount >= 2
				? "RepeatedIncorrect"
				: PreviousIncorrectCount == 1
					? "IncorrectAgain"
					: "IncorrectAfterPriorCorrect";
		}
	}
}

public sealed record QuizFeedbackHistoryEntry(
	bool IsCorrect,
	string SelectedAnswer,
	string CorrectAnswer,
	string FeedbackGiven,
	DateTimeOffset AnsweredAt,
	string? QuestionPrompt = null);
