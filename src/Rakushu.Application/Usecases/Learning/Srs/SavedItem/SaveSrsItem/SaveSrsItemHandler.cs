using MediatR;
using Rakushu.Application.Abstractions.Infrastructure.Authentication;
using Rakushu.Application.Abstractions.Infrastructure.Clock;
using Rakushu.Application.Abstractions.Infrastructure.Configuration;
using Rakushu.Domain.Common.Contract;
using Rakushu.Domain.Common.Errors;
using Rakushu.Domain.Common.Results;
using Rakushu.Domain.Entities.Identity.User;
using Rakushu.Domain.Entities.Knowledge.KnowledgeMeaning;
using Rakushu.Domain.Entities.Srs.SavedItem;
using Rakushu.Domain.Entities.Srs.SavedItem.SrsSchedule;

namespace Rakushu.Application.Usecases.Learning.Srs.SavedItem.SaveSrsItem;

internal sealed class SaveSrsItemHandler : IRequestHandler<SaveSrsItemCommand, Result<Guid>>
{
	private readonly ISavedItemRepository _savedItemRepository;
	private readonly IKnowledgeMeaningRepository _knowledgeMeaningRepository;
	private readonly ICurrentUserContext _currentUserContext;
	private readonly ISystemClock _systemClock;
	private readonly IUnitOfWork _unitOfWork;
	private readonly ISystemConfigurationProvider? _configurationProvider;

	public SaveSrsItemHandler(
		ISavedItemRepository savedItemRepository,
		IKnowledgeMeaningRepository knowledgeMeaningRepository,
		ICurrentUserContext currentUserContext,
		ISystemClock systemClock,
		IUnitOfWork unitOfWork,
		ISystemConfigurationProvider? configurationProvider = null)
	{
		_savedItemRepository = savedItemRepository;
		_knowledgeMeaningRepository = knowledgeMeaningRepository;
		_currentUserContext = currentUserContext;
		_systemClock = systemClock;
		_unitOfWork = unitOfWork;
		_configurationProvider = configurationProvider;
	}

	private async Task<Error?> CheckSaveLimitsAsync(
		UserId userId,
		DateTimeOffset now,
		CancellationToken cancellationToken)
	{
		var limits = await SrsOperationalPolicy.GetLimitsAsync(_configurationProvider, cancellationToken);
		var (todayStartUtc, todayEndUtc) = SrsOperationalPolicy.GetLocalTodayUtcBounds(now);

		if (limits.MaxOverdueItemsBeforeSaveBlock > 0)
		{
			var currentOverdueCount = await _savedItemRepository.CountEligibleOverdueItemsAsync(
				userId,
				todayStartUtc,
				cancellationToken);
			if (currentOverdueCount >= limits.MaxOverdueItemsBeforeSaveBlock)
			{
				return SavedItemErrors.OverdueLimitReached(limits.MaxOverdueItemsBeforeSaveBlock, currentOverdueCount);
			}
		}

		if (limits.MaxDailySavedItems > 0)
		{
			var todaySavedCount = await _savedItemRepository.CountSavedItemsInRangeAsync(
				userId,
				todayStartUtc,
				todayEndUtc,
				cancellationToken);
			if (todaySavedCount >= limits.MaxDailySavedItems)
			{
				return SavedItemErrors.DailySaveLimitReached(limits.MaxDailySavedItems, todaySavedCount);
			}
		}

		return null;
	}

	public async Task<Result<Guid>> Handle(
		SaveSrsItemCommand request,
		CancellationToken cancellationToken)
	{
		var userId = _currentUserContext.UserId;
		if (userId is null)
			return Result.Failure<Guid>(UserErrors.NotFound);

		return await _unitOfWork.ExecuteAsync(async () =>
		{
			var now = _systemClock.UtcNow;
			var meaningId = KnowledgeMeaningId.From(request.MeaningId);
			var existingItem = await _savedItemRepository.GetByUserAndMeaningAsync(userId, meaningId, cancellationToken);
			if (existingItem is not null)
			{
				if (existingItem.IsActive)
				{
					return Result.Failure<Guid>(SavedItemErrors.AlreadyExists);
				}

				if (existingItem.IsRevoked)
				{
					return Result.Failure<Guid>(SavedItemErrors.CannotActivateRevokedMeaning);
				}

				if (!existingItem.IsKnowledgeUnitActive)
				{
					return Result.Failure<Guid>(SavedItemErrors.KnowledgeUnitInactive);
				}

				var reactivateLimitError = await CheckSaveLimitsAsync(userId, now, cancellationToken);
				if (reactivateLimitError is not null)
				{
					return Result.Failure<Guid>(reactivateLimitError);
				}

				existingItem.Activate();
				_savedItemRepository.Update(existingItem);
				return Result.Success(existingItem.Id.Value);
			}

			var meaning = await _knowledgeMeaningRepository.GetByIdAsync(meaningId, cancellationToken);
			if (meaning is null || !meaning.IsActive)
				return Result.Failure<Guid>(KnowledgeMeaningErrors.NotFound);

			if (meaning.KnowledgeUnit is null || !meaning.KnowledgeUnit.IsActive)
			{
				return Result.Failure<Guid>(SavedItemErrors.KnowledgeUnitInactive);
			}

			var createLimitError = await CheckSaveLimitsAsync(userId, now, cancellationToken);
			if (createLimitError is not null)
			{
				return Result.Failure<Guid>(createLimitError);
			}

			var savedItemResult = Domain.Entities.Srs.SavedItem.SavedItem.Create(
				userId,
				meaningId,
				now);

			if (savedItemResult.IsFailure)
				return Result.Failure<Guid>(savedItemResult.Error);

			var savedItem = savedItemResult.Value;
			var scheduleResult = SrsSchedule.Create(savedItem.Id, now);
			if (scheduleResult.IsFailure)
				return Result.Failure<Guid>(scheduleResult.Error);

			savedItem.AttachSchedule(scheduleResult.Value);
			_savedItemRepository.Add(savedItem);

			return Result.Success(savedItem.Id.Value);
		});
	}
}
