using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using Rakushu.Application.Abstractions.Infrastructure.AiService;
using Rakushu.Application.Abstractions.Infrastructure.Clock;
using Rakushu.Domain.Common.Contract;
using Rakushu.Domain.Common.Results;
using Rakushu.Domain.Entities.Srs.QuizAttempt;

namespace Rakushu.Application.Usecases.Learning.Srs.QuizAttempt.EvaluatePendingQuizAttempts;

public interface IQuizAttemptFeedbackService
{
	Task GenerateFeedbackAsync(
		QuizAttemptId attemptId,
		CancellationToken cancellationToken = default);
}

internal sealed class QuizAttemptFeedbackService : IQuizAttemptFeedbackService
{
	private static readonly Regex HtmlTagRegex = new(@"<[^>]+>", RegexOptions.Compiled, TimeSpan.FromMilliseconds(200));

	private readonly ILogger<QuizAttemptFeedbackService> _logger;
	private readonly IQuizContentGenerator _quizContentGenerator;
	private readonly IQuizAttemptRepository _attemptRepository;
	private readonly ISystemClock _systemClock;
	private readonly IUnitOfWork _unitOfWork;

	public QuizAttemptFeedbackService(
		ILogger<QuizAttemptFeedbackService> logger,
		IQuizContentGenerator quizContentGenerator,
		IQuizAttemptRepository attemptRepository,
		ISystemClock systemClock,
		IUnitOfWork unitOfWork)
	{
		_logger = logger;
		_quizContentGenerator = quizContentGenerator;
		_attemptRepository = attemptRepository;
		_systemClock = systemClock;
		_unitOfWork = unitOfWork;
	}

	public async Task GenerateFeedbackAsync(
		QuizAttemptId attemptId,
		CancellationToken cancellationToken = default)
	{
		var attempt = await _attemptRepository.GetByIdWithItemsAndQuizAsync(attemptId, cancellationToken);
		if (attempt is null || attempt.IsEvaluated)
			return;

		var answeredItems = attempt.Items.Where(i => i.AnsweredAt != null).ToList();
		if (answeredItems.Count == 0)
		{
			await MarkAttemptEvaluatedWithoutItemsAsync(attemptId, cancellationToken);
			return;
		}

		var userId = attempt.UserId;
		var questionMap = attempt.Quiz.Questions.ToDictionary(q => q.Id);
		var savedItemIds = attempt.Quiz.Questions.Select(q => q.SavedItemId).Distinct().ToList();

		IReadOnlyDictionary<Guid, QuizItemAnswerHistory> answerHistory = new Dictionary<Guid, QuizItemAnswerHistory>();
		var answerHistoryLoaded = false;
		try
		{
			answerHistory = await _attemptRepository.GetAnswerHistoryBySavedItemAsync(
				userId,
				savedItemIds,
				attemptId,
				beforeCompletedAt: attempt.CompletedAt,
				mode: attempt.Mode,
				cancellationToken: cancellationToken);
			answerHistoryLoaded = true;
		}
		catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
		{
			throw;
		}
		catch (Exception exception)
		{
			_logger.LogWarning(exception, "Could not load answer history for quiz attempt {AttemptId}", attemptId.Value);
		}

		const int feedbackHistoryLimit = 3;
		IReadOnlyDictionary<Guid, IReadOnlyList<QuizItemFeedbackHistory>> feedbackHistory =
			new Dictionary<Guid, IReadOnlyList<QuizItemFeedbackHistory>>();
		try
		{
			feedbackHistory = await _attemptRepository.GetFeedbackHistoryBySavedItemAsync(
				userId,
				savedItemIds,
				attemptId,
				maxEntriesPerItem: feedbackHistoryLimit,
				beforeCompletedAt: attempt.CompletedAt,
				mode: attempt.Mode,
				cancellationToken: cancellationToken);
		}
		catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
		{
			throw;
		}
		catch (Exception exception)
		{
			_logger.LogWarning(exception, "Could not load feedback history for quiz attempt {AttemptId}", attemptId.Value);
		}

		var prompts = answeredItems.Select(item =>
		{
			questionMap.TryGetValue(item.QuestionId, out var question);
			var savedItemId = question?.SavedItemId.Value ?? Guid.Empty;

			var history = answerHistory.TryGetValue(savedItemId, out var h)
				? h
				: new QuizItemAnswerHistory(0, 0, 0);

			var previousFeedback = feedbackHistory.TryGetValue(savedItemId, out var fh)
				? fh.Select(ToFeedbackHistoryEntry).ToArray()
				: Array.Empty<QuizFeedbackHistoryEntry>();

			var totalAttempts = Math.Max(history.TotalAttempts, previousFeedback.Length);
			var incorrectAttempts = Math.Max(history.IncorrectAttempts, previousFeedback.Count(e => !e.IsCorrect));
			int? consecutiveCorrectAttempts = answerHistoryLoaded
				? history.ConsecutiveCorrectAttempts
				: previousFeedback.Length == 0 ||
					(previousFeedback.Length == feedbackHistoryLimit && previousFeedback.All(e => e.IsCorrect))
					? null
					: previousFeedback.TakeWhile(e => e.IsCorrect).Count();

			var choices = question is not null ? QuizOptionParser.Parse(question.Answers) : [];

			var selectedChoiceText = choices.FirstOrDefault(c =>
				string.Equals(c.Id, item.SelectedAnswer, StringComparison.OrdinalIgnoreCase))?.Text
				?? item.SelectedAnswer;

			var correctChoiceText = choices.FirstOrDefault(c =>
				string.Equals(c.Id, question?.CorrectAnswer, StringComparison.OrdinalIgnoreCase))?.Text
				?? question?.CorrectAnswer;

			var savedItem = question?.SavedItem;
			var knowledgeMeaning = savedItem?.KnowledgeMeaning;
			var knowledgeUnit = knowledgeMeaning?.KnowledgeUnit;
			var questionTypeLabel = question?.BankQuestion?.QuestionType?.Name
				?? question?.BankQuestion?.QuestionType?.Code;

			return new QuizFeedbackPrompt(
				item.QuestionId.Value,
				savedItemId,
				item.IsCorrect ?? false,
				totalAttempts,
				incorrectAttempts,
				previousFeedback,
				question?.QuestionText ?? string.Empty,
				knowledgeUnit?.Reading,
				selectedChoiceText,
				correctChoiceText,
				question?.BankQuestion?.Explanation,
				consecutiveCorrectAttempts,
				knowledgeUnit?.Expression,
				knowledgeMeaning?.Meaning,
				questionTypeLabel);
		}).ToList();

		IReadOnlyDictionary<Guid, string> adaptiveFeedback = new Dictionary<Guid, string>();
		try
		{
			adaptiveFeedback = await _quizContentGenerator.GenerateAdaptiveFeedbackAsync(prompts, cancellationToken);
		}
		catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
		{
			throw;
		}
		catch (Exception exception)
		{
			_logger.LogWarning(exception, "LLM adaptive feedback generation failed for attempt {AttemptId}. Using fallbacks.", attemptId.Value);
		}

		var resolvedFeedback = new Dictionary<Guid, string>();
		foreach (var prompt in prompts)
		{
			if (adaptiveFeedback.TryGetValue(prompt.QuestionId, out var msg) && !string.IsNullOrWhiteSpace(msg))
			{
				resolvedFeedback[prompt.QuestionId] = msg.Trim();
			}
			else
			{
				resolvedFeedback[prompt.QuestionId] = ResolveFallbackFeedback(prompt);
			}
		}

		try
		{
			await _unitOfWork.ExecuteAsync(async () =>
			{
				var freshAttempt = await _attemptRepository.GetByIdWithItemsAndQuizAsync(attemptId, cancellationToken);
				if (freshAttempt is null)
				{
					return Result.Failure(QuizAttemptErrors.NotFound);
				}

				if (freshAttempt.IsEvaluated)
				{
					return Result.Success();
				}

				foreach (var item in freshAttempt.Items)
				{
					if (resolvedFeedback.TryGetValue(item.QuestionId.Value, out var fb))
					{
						item.UpdateFeedback(fb);
					}
				}

				freshAttempt.MarkEvaluated(_systemClock.UtcNow);
				_attemptRepository.Update(freshAttempt);

				return Result.Success();
			}, cancellationToken);
		}
		catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
		{
			throw;
		}
		catch (Exception exception)
		{
			_logger.LogWarning(exception, "Could not persist feedback for attempt {AttemptId}", attemptId.Value);
		}
	}

	private async Task MarkAttemptEvaluatedWithoutItemsAsync(
		QuizAttemptId attemptId,
		CancellationToken cancellationToken)
	{
		try
		{
			await _unitOfWork.ExecuteAsync(async () =>
			{
				var freshAttempt = await _attemptRepository.GetByIdWithItemsAndQuizAsync(attemptId, cancellationToken);
				if (freshAttempt is null)
				{
					return Result.Failure(QuizAttemptErrors.NotFound);
				}

				if (freshAttempt.IsEvaluated || freshAttempt.HasAnyAnsweredItems)
				{
					return Result.Success();
				}

				freshAttempt.MarkEvaluated(_systemClock.UtcNow);
				_attemptRepository.Update(freshAttempt);
				return Result.Success();
			}, cancellationToken);
		}
		catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
		{
			throw;
		}
		catch (Exception exception)
		{
			_logger.LogWarning(exception, "Could not mark empty attempt {AttemptId} as evaluated", attemptId.Value);
		}
	}

	private static QuizFeedbackHistoryEntry ToFeedbackHistoryEntry(QuizItemFeedbackHistory history)
	{
		var selectedAnswer = ResolveChoiceText(history.ChoicesSnapshot, history.SelectedAnswer);
		var correctAnswer = ResolveCorrectAnswerText(history.CorrectAnswerSnapshot, history.ChoicesSnapshot);
		var feedback = ResolvePreviousFeedback(history.FeedbackSnapshot);

		return new QuizFeedbackHistoryEntry(
			history.IsCorrect,
			selectedAnswer,
			correctAnswer,
			feedback,
			history.AnsweredAt,
			history.QuestionText);
	}

	private static string ResolveChoiceText(string? choicesSnapshot, string? optionId)
	{
		if (string.IsNullOrWhiteSpace(optionId) || string.IsNullOrWhiteSpace(choicesSnapshot))
			return optionId ?? string.Empty;

		try
		{
			using var document = JsonDocument.Parse(choicesSnapshot);
			if (document.RootElement.ValueKind == JsonValueKind.Array)
			{
				foreach (var choice in document.RootElement.EnumerateArray())
				{
					if (TryGetStringProperty(choice, "id", out var id) &&
						string.Equals(id, optionId, StringComparison.OrdinalIgnoreCase))
					{
						return TryGetStringProperty(choice, "text", out var text) ? text : optionId;
					}
				}
			}
		}
		catch (JsonException) { }

		return optionId;
	}

	private static string ResolveCorrectAnswerText(string? correctAnswerSnapshot, string? choicesSnapshot)
	{
		if (string.IsNullOrWhiteSpace(correctAnswerSnapshot))
			return "Không có dữ liệu đáp án đúng";

		var optionId = correctAnswerSnapshot;
		if (correctAnswerSnapshot.TrimStart().StartsWith("{"))
		{
			try
			{
				using var document = JsonDocument.Parse(correctAnswerSnapshot);
				if (TryGetStringProperty(document.RootElement, "optionId", out var parsedId))
					optionId = parsedId;
			}
			catch (JsonException) { }
		}

		return ResolveChoiceText(choicesSnapshot, optionId);
	}

	private static string ResolvePreviousFeedback(string? feedbackSnapshot)
	{
		if (string.IsNullOrWhiteSpace(feedbackSnapshot))
			return "Không có feedback được lưu";

		if (feedbackSnapshot.TrimStart().StartsWith("{"))
		{
			try
			{
				using var document = JsonDocument.Parse(feedbackSnapshot);
				if (TryGetStringProperty(document.RootElement, "adaptive", out var feedback) && !string.IsNullOrWhiteSpace(feedback))
					return feedback;
				if (TryGetStringProperty(document.RootElement, "message", out var msg) && !string.IsNullOrWhiteSpace(msg))
					return msg;
			}
			catch (JsonException) { }
		}

		return feedbackSnapshot;
	}

	private static bool TryGetStringProperty(JsonElement element, string propertyName, out string value)
	{
		if (element.ValueKind == JsonValueKind.Object &&
			element.TryGetProperty(propertyName, out var property) &&
			property.ValueKind == JsonValueKind.String)
		{
			value = property.GetString() ?? string.Empty;
			return true;
		}

		value = string.Empty;
		return false;
	}

	private static string ResolveFallbackFeedback(QuizFeedbackPrompt prompt)
	{
		var wordLabel = BuildWordLabel(prompt);
		var explanation = NormalizeSnippet(prompt.Explanation, 220);

		if (prompt.IsCorrect)
		{
			var opening = prompt.LearningContext switch
			{
				"CorrectAfterPriorMistakes" =>
					$"Xuất sắc! Bạn đã khắc phục được nhầm lẫn trước đây với {wordLabel} và chọn đúng đáp án.",
				"CorrectAgain" =>
					$"Rất tốt! Bạn tiếp tục duy trì phong độ ghi nhớ chính xác {wordLabel}.",
				"FirstCorrect" =>
					$"Chính xác! Khởi đầu rất tốt với {wordLabel}.",
				_ =>
					$"Chính xác! Bạn đã ghi nhớ đúng {wordLabel}."
			};

			if (!string.IsNullOrWhiteSpace(explanation))
			{
				return $"{opening}\nGhi nhớ nhanh: {explanation}";
			}

			return !string.IsNullOrWhiteSpace(prompt.Meaning)
				? $"{opening}\nCủng cố nghĩa: {prompt.Meaning}."
				: opening;
		}

		var lines = new List<string>();
		var incorrectOpening = prompt.LearningContext switch
		{
			"IncorrectAfterPriorCorrect" =>
				$"Tiếc quá, trước đây bạn đã từng nhớ đúng {wordLabel} nhưng lần này lại chọn nhầm.",
			"IncorrectAgain" =>
				$"Bạn vừa nhầm lại {wordLabel} ở lần thứ 2 — điều này khá bình thường khi mới ôn lại.",
			"RepeatedIncorrect" =>
				$"{wordLabel} đang là từ dễ nhầm (đã sai {prompt.PreviousIncorrectCount + 1} lần), cần ôn kỹ lại theo ngữ cảnh.",
			"FirstIncorrect" =>
				$"Chưa chính xác ở lần đầu gặp {wordLabel}.",
			_ =>
				$"Chưa chính xác với {wordLabel}."
		};
		lines.Add(incorrectOpening);

		var hasSelected = !string.IsNullOrWhiteSpace(prompt.SelectedAnswer);
		var hasCorrect = !string.IsNullOrWhiteSpace(prompt.CorrectAnswer);
		if (hasSelected && hasCorrect)
		{
			lines.Add(
				$"Phân tích câu hiện tại: Bạn đã chọn \"{prompt.SelectedAnswer}\", nhưng đáp án đúng phải là \"{prompt.CorrectAnswer}\"" +
				(!string.IsNullOrWhiteSpace(explanation) ? $" vì: {explanation}" : "."));
		}
		else if (hasCorrect)
		{
			lines.Add(
				$"Đáp án đúng là \"{prompt.CorrectAnswer}\"" +
				(!string.IsNullOrWhiteSpace(explanation) ? $" — {explanation}" : "."));
		}
		else if (!string.IsNullOrWhiteSpace(explanation))
		{
			lines.Add($"Giải thích: {explanation}");
		}

		if (prompt.PreviousAttemptCount > 0)
		{
			var lastEntry = prompt.PreviousFeedbackHistory?.FirstOrDefault();
			if (lastEntry is not null)
			{
				var prevContextSnippet = NormalizeSnippet(lastEntry.QuestionPrompt, 100);
				if (!lastEntry.IsCorrect && !string.IsNullOrWhiteSpace(lastEntry.SelectedAnswer))
				{
					lines.Add(
						!string.IsNullOrWhiteSpace(prevContextSnippet)
							? $"Đối chiếu lần trước: Ở câu \"{prevContextSnippet}\", bạn từng chọn nhầm \"{lastEntry.SelectedAnswer}\" thay vì \"{lastEntry.CorrectAnswer}\"."
							: $"Đối chiếu lần trước: Bạn từng chọn nhầm \"{lastEntry.SelectedAnswer}\" thay vì \"{lastEntry.CorrectAnswer}\".");
				}
				else if (lastEntry.IsCorrect && !string.IsNullOrWhiteSpace(lastEntry.CorrectAnswer))
				{
					lines.Add(
						!string.IsNullOrWhiteSpace(prevContextSnippet)
							? $"Đối chiếu lần trước: Bạn từng làm đúng câu \"{prevContextSnippet}\" với đáp án \"{lastEntry.CorrectAnswer}\"."
							: $"Đối chiếu lần trước: Bạn từng trả lời đúng \"{lastEntry.CorrectAnswer}\".");
				}
			}
		}

		var advice = !string.IsNullOrWhiteSpace(prompt.Meaning)
			? $"Lời khuyên: Hãy đọc lại câu ví dụ, gắn {wordLabel} với nghĩa \"{prompt.Meaning}\" và tự đặt 1 câu ngắn để nhớ lâu hơn."
			: $"Lời khuyên: Hãy xem lại câu ngữ cảnh bên dưới và đối chiếu mặt chữ/âm đọc của {wordLabel} trước khi ôn lại.";
		lines.Add(advice);

		return string.Join("\n", lines);
	}

	private static string BuildWordLabel(QuizFeedbackPrompt prompt)
	{
		if (!string.IsNullOrWhiteSpace(prompt.Expression))
		{
			return !string.IsNullOrWhiteSpace(prompt.Reading) &&
				!string.Equals(prompt.Expression, prompt.Reading, StringComparison.Ordinal)
				? $"「{prompt.Expression}」({prompt.Reading})"
				: $"「{prompt.Expression}」";
		}

		return "từ vựng này";
	}

	private static string? NormalizeSnippet(string? text, int maxLength)
	{
		if (string.IsNullOrWhiteSpace(text))
			return null;

		var withoutHtml = HtmlTagRegex.Replace(text, " ");
		var decoded = WebUtility.HtmlDecode(withoutHtml);
		var compact = string.Join(" ", decoded.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
		if (compact.Length <= maxLength)
			return compact;

		return compact[..maxLength].TrimEnd() + "...";
	}
}
