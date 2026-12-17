using System.Text.Json;
using MediatR;
using Rakushu.Application.Abstractions.Infrastructure.Authentication;
using Rakushu.Application.Abstractions.Infrastructure.Clock;
using Rakushu.Application.Abstractions.Infrastructure.Configuration;
using Rakushu.Application.Usecases.Learning.Srs;
using Rakushu.Domain.Common.Contract;
using Rakushu.Domain.Common.Results;
using Rakushu.Domain.Entities.Identity.User;
using Rakushu.Domain.Entities.Learning.LearnerEncounterEvent;
using Rakushu.Domain.Entities.Material.LearningUnit;
using Rakushu.Domain.Entities.Material.Transcript;
using Rakushu.Domain.Entities.Srs.BankQuestion;
using Rakushu.Domain.Entities.Srs.QuestionType;
using Rakushu.Domain.Entities.Srs.Quiz;
using Rakushu.Domain.Entities.Srs.Quiz.Question;
using Rakushu.Domain.Entities.Srs.QuizAttempt;
using Rakushu.Domain.Entities.Srs.QuizAttempt.QuizAttemptItem;
using Rakushu.Domain.Entities.Srs.SavedItem;
using Rakushu.Domain.Entities.Srs.SavedItem.SrsSchedule;
using Rakushu.Application.Usecases.Learning.Srs.QuizAttempt.SubmitQuizAttempt;
using Rakushu.Application.Usecases.Subscription.SubscriptionUsage;
using Rakushu.Domain.Entities.Subscriptions.Entitlement;

using BankQuestionEntity = Rakushu.Domain.Entities.Srs.BankQuestion.BankQuestion;
using QuizEntity = Rakushu.Domain.Entities.Srs.Quiz.Quiz;

namespace Rakushu.Application.Usecases.Learning.Srs.QuizAttempt.CreateQuizAttempt;

internal sealed class CreateQuizAttemptHandler : IRequestHandler<CreateQuizAttemptCommand, Result<CreateQuizAttemptResultDto>>
{
	private const int MaxCappedEncountersForImmersionBonus = 5;
	private const double UrgencyWeightPerOverdueDay = 2.0;
	private const double ImmersionBonusPerEncounter = 1.5;

	private readonly ISavedItemRepository _savedItemRepository;
	private readonly IBankQuestionRepository _bankQuestionRepository;
	private readonly ILearningUnitRepository _learningUnitRepository;
	private readonly ILearnerEncounterEventRepository _encounterEventRepository;
	private readonly ITranscriptRepository _transcriptRepository;
	private readonly ILearnerListeningFilter _learnerListeningFilter;
	private readonly IQuizRepository _quizRepository;
	private readonly IQuizAttemptRepository _quizAttemptRepository;
	private readonly IQuizAttemptSrsService _quizAttemptSrsService;
	private readonly ICurrentUserContext _currentUserContext;
	private readonly ISystemClock _systemClock;
	private readonly IUnitOfWork _unitOfWork;
	private readonly ISubscriptionUsageGuard _subscriptionUsageGuard;
	private readonly ISystemConfigurationProvider? _configurationProvider;

	public CreateQuizAttemptHandler(
		ISavedItemRepository savedItemRepository,
		IBankQuestionRepository bankQuestionRepository,
		ILearningUnitRepository learningUnitRepository,
		ILearnerEncounterEventRepository encounterEventRepository,
		ITranscriptRepository transcriptRepository,
		ILearnerListeningFilter learnerListeningFilter,
		IQuizRepository quizRepository,
		IQuizAttemptRepository quizAttemptRepository,
		IQuizAttemptSrsService quizAttemptSrsService,
		ICurrentUserContext currentUserContext,
		ISystemClock systemClock,
		IUnitOfWork unitOfWork,
		ISubscriptionUsageGuard subscriptionUsageGuard,
		ISystemConfigurationProvider? configurationProvider = null)
	{
		_savedItemRepository = savedItemRepository;
		_bankQuestionRepository = bankQuestionRepository;
		_learningUnitRepository = learningUnitRepository;
		_encounterEventRepository = encounterEventRepository;
		_transcriptRepository = transcriptRepository;
		_learnerListeningFilter = learnerListeningFilter;
		_quizRepository = quizRepository;
		_quizAttemptRepository = quizAttemptRepository;
		_quizAttemptSrsService = quizAttemptSrsService;
		_currentUserContext = currentUserContext;
		_systemClock = systemClock;
		_unitOfWork = unitOfWork;
		_subscriptionUsageGuard = subscriptionUsageGuard;
		_configurationProvider = configurationProvider;
	}

	public async Task<Result<CreateQuizAttemptResultDto>> Handle(
		CreateQuizAttemptCommand request,
		CancellationToken cancellationToken)
	{
		var userId = _currentUserContext.UserId;
		if (userId is null)
			return Result.Failure<CreateQuizAttemptResultDto>(UserErrors.NotFound);

		if (request.ItemIds is null || request.ItemIds.Count == 0)
			return Result.Failure<CreateQuizAttemptResultDto>(QuizErrors.EmptySelectedItems);

		return await _unitOfWork.ExecuteAsync(async () =>
		{
			var now = _systemClock.UtcNow;

			var activeAttempt = await _quizAttemptRepository.GetActiveAttemptForUserAsync(userId, cancellationToken);
			if (activeAttempt is not null)
			{
				if (activeAttempt.IsExpired(now))
				{
					activeAttempt.Expire(now);
					if (activeAttempt.HasAnyAnsweredItems)
					{
						await _quizAttemptSrsService.ApplySrsUpdatesAsync(activeAttempt, now, cancellationToken);
					}
					_quizAttemptRepository.Update(activeAttempt);
				}
				else if (request.DiscardActive)
				{
					var cancelResult = activeAttempt.Cancel(now);
					if (cancelResult.IsFailure)
						return Result.Failure<CreateQuizAttemptResultDto>(cancelResult.Error);

					_quizAttemptRepository.Update(activeAttempt);
				}
				else
				{
					return Result.Failure<CreateQuizAttemptResultDto>(QuizAttemptErrors.ActiveAttemptInProgressWithId(activeAttempt.Id.Value));
				}
			}

			var ids = request.ItemIds.Select(SavedItemId.From).Distinct().ToList();
			var items = await _savedItemRepository.GetByIdsWithScheduleAsync(ids, userId, cancellationToken);

			if (items.Count == 0)
				return Result.Failure<CreateQuizAttemptResultDto>(QuizErrors.NoQuestionsAvailable);

			var inactiveItems = items
				.Where(i => i.IsRevoked || !i.IsKnowledgeUnitActive)
				.ToList();

			if (inactiveItems.Count > 0)
			{
				return Result.Failure<CreateQuizAttemptResultDto>(
					QuizErrors.InactiveKnowledgeUnits(inactiveItems.Select(i => i.Expression)));
			}

			var limits = await SrsOperationalPolicy.GetLimitsAsync(_configurationProvider, cancellationToken);
			if (limits.MaxItemsPerSession > 0 && items.Count > limits.MaxItemsPerSession)
			{
				return Result.Failure<CreateQuizAttemptResultDto>(
					QuizErrors.MaxItemsPerSessionExceeded(limits.MaxItemsPerSession, items.Count));
			}

			var (todayStartUtc, _) = SrsOperationalPolicy.GetLocalTodayUtcBounds(now, request.TimeZone);
			var totalEligibleOverdue = await _savedItemRepository.CountEligibleOverdueItemsAsync(
				userId,
				todayStartUtc,
				cancellationToken);
			var requiredOverdueCount = SrsOperationalPolicy.CalculateMandatoryOverdueCount(
				limits.MaxItemsPerSession,
				totalEligibleOverdue);
			if (requiredOverdueCount > 0)
			{
				var requiredOverdueItems = await _savedItemRepository.GetDueItemsAsync(
					userId,
					todayStartUtc.AddTicks(-1),
					requiredOverdueCount,
					cancellationToken);
				var missingRequiredIds = SrsOperationalPolicy.GetMissingMandatoryOverdueItemIds(
					items.Select(i => i.Id.Value),
					requiredOverdueItems.Select(i => i.Id.Value));
				if (missingRequiredIds.Count > 0)
				{
					return Result.Failure<CreateQuizAttemptResultDto>(
						QuizErrors.OverdueItemsRequired(requiredOverdueItems.Count, missingRequiredIds.Count, totalEligibleOverdue));
				}
			}

			var meaningIds = items.Select(i => i.KnowledgeMeaningId).Distinct().ToList();
			var bankQuestions = (await _bankQuestionRepository.GetByMeaningIdsAsync(meaningIds, cancellationToken)).ToList();

			// Case 2.4: Dynamic Priority Score Ordering (PriorityScore = UrgencyScore - ImmersionBonusScore)
			// Overdue / rarely seen words appear first (Questions 1, 2, 3...), while words frequently heard
			// in videos over the last 7 days are pushed toward the end of the quiz (bonus capped so
			// passive exposure never indefinitely buries long-overdue items).
			var encounterCounts7d = await _encounterEventRepository.GetEncounterCountsByMeaningsAsync(
				userId,
				meaningIds,
				now.AddDays(-SrsSchedule.ImmersionWindowDays),
				cancellationToken);

			var orderedItems = items
				.OrderByDescending(item =>
				{
					double urgencyScore = 0;
					if (item.Schedule is not null && item.Schedule.DueAt < now)
					{
						urgencyScore = (now - item.Schedule.DueAt).TotalDays * UrgencyWeightPerOverdueDay;
					}

					int recentEncounters = encounterCounts7d.GetValueOrDefault(item.KnowledgeMeaningId, 0);
					int cappedEncounters = Math.Min(recentEncounters, MaxCappedEncountersForImmersionBonus);
					double immersionBonusScore = cappedEncounters * ImmersionBonusPerEncounter;
					return urgencyScore - immersionBonusScore;
				})
				.ThenBy(item => item.Schedule != null ? item.Schedule.DueAt : item.SavedAt)
				.ToList();

			var quizResult = QuizEntity.Create(userId, now);
			if (quizResult.IsFailure)
				return Result.Failure<CreateQuizAttemptResultDto>(quizResult.Error);

			var usageResult = await _subscriptionUsageGuard.ConsumeAsync(userId, LimitUnit.Quiz, cancellationToken);
			if (usageResult.IsFailure)
				return Result.Failure<CreateQuizAttemptResultDto>(usageResult.Error);

			var mediaSegmentIds = bankQuestions
				.Where(bq => QuestionMediaHelper.IsMediaQuestionType(bq.QuestionType?.Code))
				.Select(bq => QuestionMediaHelper.ExtractSegmentId(bq.MediaMetadata))
				.Where(id => id.HasValue)
				.Select(id => id!.Value)
				.Distinct()
				.ToList();

			var listenedSegmentIds = new HashSet<Guid>();
			if (mediaSegmentIds.Count > 0)
			{
				var timings = await _transcriptRepository.GetSegmentTimingsByIdsAsync(mediaSegmentIds, cancellationToken);
				if (timings.Count > 0)
				{
					listenedSegmentIds = await _learnerListeningFilter.GetListenedSegmentIdsAsync(
						userId,
						timings.Values.ToList(),
						cancellationToken);
				}
			}

			var quiz = quizResult.Value;
			int position = 1;
			var skippedItems = new List<SkippedItemDto>();
			var lastBankQuestionBySavedItem = await _quizAttemptRepository.GetLastBankQuestionIdBySavedItemAsync(
				userId,
				ids,
				cancellationToken) ?? new Dictionary<Guid, Guid>();

			foreach (var item in orderedItems)
			{
				var matchingQuestions = bankQuestions
					.Where(bq => bq.KnowledgeMeaningId == item.KnowledgeMeaningId)
					.Where(bq =>
					{
						if (!QuestionMediaHelper.IsMediaQuestionType(bq.QuestionType?.Code))
						{
							return true;
						}

						var segId = QuestionMediaHelper.ExtractSegmentId(bq.MediaMetadata);
						return segId.HasValue && listenedSegmentIds.Contains(segId.Value);
					})
					.ToList();

				if (matchingQuestions.Count == 0)
				{
					skippedItems.Add(new SkippedItemDto(item.Expression, item.Reading));
					continue;
				}

				// Pick question adaptively based on item's SRS repetition level, avoiding immediate repeats
				Guid? lastQuestionId = lastBankQuestionBySavedItem.TryGetValue(item.Id.Value, out var prevQId)
					? prevQId
					: null;
				var bankQ = SrsQuestionSelector.PickQuestionForSrsStage(item, matchingQuestions, lastQuestionId);

				var questionResult = Question.Create(
					item.Id,
					bankQ.Id,
					position,
					bankQ.Question,
					bankQ.Answers,
					bankQ.CorrectAnswer,
					bankQ.MediaMetadata);

				if (questionResult.IsFailure)
					continue;

				quiz.AddQuestion(questionResult.Value);
				position++;
			}

			if (quiz.TotalQuestions == 0)
				return Result.Failure<CreateQuizAttemptResultDto>(QuizErrors.NoQuestionsAvailable);

			var attemptMode = string.Equals(request.Mode, "Cramming", StringComparison.OrdinalIgnoreCase)
				? QuizAttemptMode.PracticeAll
				: QuizAttemptMode.SrsReview;

			var attemptResult = Domain.Entities.Srs.QuizAttempt.QuizAttempt.Create(
				userId, quiz.Id, now, quiz.TotalQuestions, attemptMode);
			if (attemptResult.IsFailure)
				return Result.Failure<CreateQuizAttemptResultDto>(attemptResult.Error);

			var attempt = attemptResult.Value;

			_quizRepository.Add(quiz);
			_quizAttemptRepository.Add(attempt);

			return Result.Success(new CreateQuizAttemptResultDto(attempt.Id.Value, skippedItems));
		}, cancellationToken);
	}
}
