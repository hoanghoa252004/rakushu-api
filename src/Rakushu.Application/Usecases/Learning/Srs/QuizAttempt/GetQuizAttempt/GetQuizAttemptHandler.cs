using MediatR;
using Rakushu.Application.Abstractions.Infrastructure.Authentication;
using Rakushu.Application.Abstractions.Infrastructure.Clock;
using Rakushu.Application.Usecases.Learning.Srs.QuizAttempt.SubmitQuizAttempt;
using Rakushu.Domain.Common.Contract;
using Rakushu.Domain.Common.Errors;
using Rakushu.Domain.Common.Results;
using Rakushu.Domain.Entities.Identity.User;
using Rakushu.Domain.Entities.Srs.QuestionType;
using Rakushu.Domain.Entities.Srs.QuizAttempt;

namespace Rakushu.Application.Usecases.Learning.Srs.QuizAttempt.GetQuizAttempt;

internal sealed class GetQuizAttemptHandler : IRequestHandler<GetQuizAttemptQuery, Result<QuizAttemptDetailDto>>
{
	private readonly IQuizAttemptRepository _quizAttemptRepository;
	private readonly ICurrentUserContext _currentUserContext;
	private readonly ISystemClock _systemClock;
	private readonly IQuizAttemptSrsService _quizAttemptSrsService;
	private readonly IUnitOfWork _unitOfWork;
	private readonly IQuestionMediaResolver _questionMediaResolver;

	public GetQuizAttemptHandler(
		IQuizAttemptRepository quizAttemptRepository,
		ICurrentUserContext currentUserContext,
		ISystemClock systemClock,
		IQuizAttemptSrsService quizAttemptSrsService,
		IUnitOfWork unitOfWork,
		IQuestionMediaResolver questionMediaResolver)
	{
		_quizAttemptRepository = quizAttemptRepository;
		_currentUserContext = currentUserContext;
		_systemClock = systemClock;
		_quizAttemptSrsService = quizAttemptSrsService;
		_unitOfWork = unitOfWork;
		_questionMediaResolver = questionMediaResolver;
	}

	public async Task<Result<QuizAttemptDetailDto>> Handle(
		GetQuizAttemptQuery request,
		CancellationToken cancellationToken)
	{
		var userId = _currentUserContext.UserId;
		if (userId is null)
			return Result.Failure<QuizAttemptDetailDto>(UserErrors.NotFound);

		var attempt = await _quizAttemptRepository.GetByIdWithItemsAndQuizAsync(
			QuizAttemptId.From(request.AttemptId),
			cancellationToken);

		if (attempt is null || attempt.UserId != userId)
			return Result.Failure<QuizAttemptDetailDto>(QuizAttemptErrors.NotFound);

		var now = _systemClock.UtcNow;
		if (attempt.IsExpired(now))
		{
			attempt.Expire(now);
			if (attempt.HasAnyAnsweredItems)
			{
				await _quizAttemptSrsService.ApplySrsUpdatesAsync(attempt, now, cancellationToken);
			}
			_quizAttemptRepository.Update(attempt);
			await _unitOfWork.SaveChangesAsync(cancellationToken);
		}

		bool isFinished = attempt.Status == QuizAttemptStatus.Completed || attempt.Status == QuizAttemptStatus.Expired || attempt.Status == QuizAttemptStatus.Canceled;

		var answeredItemsMap = attempt.Items.ToDictionary(i => i.QuestionId);
		var orderedQuestions = attempt.Quiz.Questions.OrderBy(q => q.Sequence).ToList();
		var resolvedMediaMap = await _questionMediaResolver.ResolveBatchAsync(
			orderedQuestions.Select(q => new QuestionMediaResolveItem(
				q.Id.Value,
				q.QuestionType?.Code,
				q.MediaMetadata,
				q.SavedItem?.KnowledgeMeaningId.Value,
				q.SavedItem?.KnowledgeMeaning?.KnowledgeUnit?.Expression,
				q.SavedItem?.KnowledgeMeaning?.KnowledgeUnit?.Reading)).ToList(),
			cancellationToken);

		var questionDtos = new List<QuizQuestionDto>(orderedQuestions.Count);

		foreach (var question in orderedQuestions)
		{
			answeredItemsMap.TryGetValue(question.Id, out var item);

			var typeCode = question.QuestionType?.Code;
			var isTyping = QuizAnswerHelper.IsTypingQuestion(question.QuestionType);

			IReadOnlyList<QuizOptionDto> choices = isTyping ? [] : QuizOptionParser.Parse(question.Answers);

			var resolvedMedia = resolvedMediaMap[question.Id.Value];
			var mediaMetadataDto = isFinished
				? resolvedMedia.MediaMetadata
				: QuestionMediaMetadataParser.SanitizeForActiveQuiz(resolvedMedia.MediaMetadata);

			bool? isItemCorrect = item?.IsCorrect;
			int timeSpentMs = item?.TimeSpentMs ?? 0;

			int? quality = null;
			if (isFinished && item != null && item.AnsweredAt.HasValue)
			{
				quality = SrsQuestionBenchmark.CalculateQuality(
					isItemCorrect == true,
					timeSpentMs,
					question.QuestionType?.ExpectedDurationSeconds);
			}

			questionDtos.Add(new QuizQuestionDto(
				ItemId: question.Id.Value,
				SavedItemId: question.SavedItemId.Value,
				Sequence: question.Sequence,
				Question: question.QuestionText,
				Choices: choices,
				SelectedAnswer: item?.SelectedAnswer,
				TimeSpentMs: timeSpentMs,
				DetailId: item?.Id.Value,
				QuestionType: typeCode ?? "PENDING_CURATION",
				CorrectAnswer: isFinished ? question.CorrectAnswer : null,
				IsCorrect: isFinished ? isItemCorrect : null,
				Quality: quality,
				Feedback: isFinished ? item?.Feedback : null,
				Explanation: isFinished ? question.BankQuestion?.Explanation : null,
				MediaType: resolvedMedia.MediaType,
				MediaUrl: resolvedMedia.MediaUrl,
				MediaMetadata: mediaMetadataDto,
				BankQuestionId: question.BankQuestionId?.Value,
				AnswerMode: question.QuestionType?.AnswerMode,
				QuestionTypeName: question.QuestionType?.Name));
		}

		return Result.Success(new QuizAttemptDetailDto(
			Id: attempt.Id.Value,
			Mode: attempt.Mode.ToString(),
			Status: attempt.Status.ToString(),
			Score: isFinished ? attempt.Score : null,
			TotalItems: attempt.TotalItems,
			AnsweredItems: attempt.AnsweredItems,
			CorrectItems: isFinished ? attempt.CorrectItems : null,
			CreatedAt: attempt.CreatedAt,
			ExpiresAt: attempt.ExpiresAt,
			CompletedAt: attempt.CompletedAt,
			IsEvaluated: attempt.IsEvaluated,
			Questions: questionDtos,
			QuizId: attempt.QuizId.Value));
	}
}
