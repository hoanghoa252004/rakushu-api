using MediatR;
using Rakushu.Application.Abstractions.Infrastructure.Authentication;
using Rakushu.Application.Usecases.Learning.Srs;
using Rakushu.Domain.Common.Results;
using Rakushu.Domain.Entities.Identity.User;
using Rakushu.Domain.Entities.Srs.QuestionType;
using Rakushu.Domain.Entities.Srs.QuizAttempt;

namespace Rakushu.Application.Usecases.Learning.Srs.QuizAttempt.GetQuizAttemptResult;

internal sealed class GetQuizAttemptResultHandler : IRequestHandler<GetQuizAttemptResultQuery, Result<QuizAttemptResultDto>>
{
	private readonly IQuizAttemptRepository _quizAttemptRepository;
	private readonly ICurrentUserContext _currentUserContext;
	private readonly IQuestionMediaResolver _questionMediaResolver;

	public GetQuizAttemptResultHandler(
		IQuizAttemptRepository quizAttemptRepository,
		ICurrentUserContext currentUserContext,
		IQuestionMediaResolver questionMediaResolver)
	{
		_quizAttemptRepository = quizAttemptRepository;
		_currentUserContext = currentUserContext;
		_questionMediaResolver = questionMediaResolver;
	}

	public async Task<Result<QuizAttemptResultDto>> Handle(
		GetQuizAttemptResultQuery request,
		CancellationToken cancellationToken)
	{
		var userId = _currentUserContext.UserId;
		if (userId is null)
			return Result.Failure<QuizAttemptResultDto>(UserErrors.NotFound);

		var attemptId = QuizAttemptId.From(request.AttemptId);
		var attempt = await _quizAttemptRepository.GetByIdWithItemsAndQuizAsync(attemptId, cancellationToken);
		if (attempt is null || attempt.UserId != userId)
			return Result.Failure<QuizAttemptResultDto>(QuizAttemptErrors.NotFound);

		if (attempt.Status != QuizAttemptStatus.Completed)
			return Result.Failure<QuizAttemptResultDto>(QuizAttemptErrors.NotCompleted);

		var questionsDict = attempt.Quiz.Questions.ToDictionary(q => q.Id);
		var orderedItems = attempt.Items
			.Select(i => new { Item = i, Question = questionsDict.GetValueOrDefault(i.QuestionId) })
			.Where(x => x.Question is not null)
			.OrderBy(x => x.Question!.Sequence)
			.ToList();

		var resolvedMediaMap = await _questionMediaResolver.ResolveBatchAsync(
			orderedItems.Select(x => new QuestionMediaResolveItem(
				x.Question!.Id.Value,
				x.Question.QuestionType?.Code,
				x.Question.MediaMetadata,
				x.Question.SavedItem?.KnowledgeMeaningId.Value,
				x.Question.SavedItem?.KnowledgeMeaning?.KnowledgeUnit?.Expression,
				x.Question.SavedItem?.KnowledgeMeaning?.KnowledgeUnit?.Reading)).ToList(),
			cancellationToken);

		var answerResults = new List<QuizAnswerResultDto>(orderedItems.Count);

		foreach (var entry in orderedItems)
		{
			var item = entry.Item;
			var question = entry.Question!;

			var typeCode = question.QuestionType?.Code;

			bool isCorrect = item.IsCorrect ?? false;
			int timeSpentMs = item.TimeSpentMs;

			int quality = SrsQuestionBenchmark.CalculateQuality(
				isCorrect,
				timeSpentMs,
				question.QuestionType?.ExpectedDurationSeconds);
			var isTyping = QuizAnswerHelper.IsTypingQuestion(question.QuestionType);

			IReadOnlyList<QuizOptionDto> choices = isTyping ? [] : QuizOptionParser.Parse(question.Answers);

			var resolvedMedia = resolvedMediaMap[question.Id.Value];

			answerResults.Add(new QuizAnswerResultDto(
				ItemId: question.Id.Value,
				SavedItemId: question.SavedItemId.Value,
				Sequence: question.Sequence,
				Question: question.QuestionText,
				Choices: choices,
				SelectedAnswer: item.SelectedAnswer,
				CorrectAnswer: question.CorrectAnswer,
				IsCorrect: isCorrect,
				TimeSpentMs: timeSpentMs,
				Quality: quality,
				Feedback: item.Feedback,
				Explanation: question.BankQuestion?.Explanation,
				QuestionType: typeCode ?? "PENDING_CURATION",
				MediaType: resolvedMedia.MediaType,
				MediaUrl: resolvedMedia.MediaUrl,
				MediaMetadata: resolvedMedia.MediaMetadata,
				BankQuestionId: question.BankQuestionId?.Value,
				AnswerMode: question.QuestionType?.AnswerMode,
				QuestionTypeName: question.QuestionType?.Name));
		}

		return Result.Success(new QuizAttemptResultDto(
			Id: attempt.Id.Value,
			QuizId: attempt.QuizId.Value,
			Mode: attempt.Mode.ToString(),
			Status: attempt.Status.ToString(),
			Score: attempt.Score ?? 0,
			TotalItems: attempt.TotalItems,
			AnsweredItems: attempt.AnsweredItems,
			CorrectItems: attempt.CorrectItems,
			CreatedAt: attempt.CreatedAt,
			CompletedAt: attempt.CompletedAt,
			IsEvaluated: attempt.IsEvaluated,
			Answers: answerResults));
	}
}
