using MediatR;
using Rakushu.Domain.Common.Contract;
using Rakushu.Domain.Common.Results;
using Rakushu.Domain.Entities.Knowledge.KnowledgeUnit;
using Rakushu.Domain.Entities.Material.LearningUnit;
using Rakushu.Domain.Entities.Srs.SavedItem;

namespace Rakushu.Application.Usecases.Knowledge.KnowledgeUnit.DeleteKnowledgeUnit;

public sealed record DeleteKnowledgeUnitCommand(Guid KnowledgeUnitId) : IRequest<Result>;

internal sealed class DeleteKnowledgeUnitHandler : IRequestHandler<DeleteKnowledgeUnitCommand, Result>
{
	private readonly IKnowledgeUnitRepository _repository;
	private readonly ILearningUnitRepository _learningUnitRepository;
	private readonly ISavedItemRepository _savedItemRepository;
	private readonly IUnitOfWork _unitOfWork;

	public DeleteKnowledgeUnitHandler(
		IKnowledgeUnitRepository repository,
		ILearningUnitRepository learningUnitRepository,
		ISavedItemRepository savedItemRepository,
		IUnitOfWork unitOfWork)
	{
		_repository = repository;
		_learningUnitRepository = learningUnitRepository;
		_savedItemRepository = savedItemRepository;
		_unitOfWork = unitOfWork;
	}

	public async Task<Result> Handle(DeleteKnowledgeUnitCommand request, CancellationToken cancellationToken)
	{
		return await _unitOfWork.ExecuteAsync(async () =>
		{
			var unit = await _repository.GetByIdAsync(KnowledgeUnitId.From(request.KnowledgeUnitId), cancellationToken);

			if (unit is null)
			{
				return Result.Failure(KnowledgeUnitErrors.NotFound);
			}

			var meaningIds = unit.Meanings.Select(m => m.Id).ToList();
			if (meaningIds.Count > 0)
			{
				bool isInUse = await _savedItemRepository.HasAnyWithMeaningIdsAsync(meaningIds, cancellationToken)
					|| await _learningUnitRepository.HasAnyWithMeaningIdsAsync(meaningIds, cancellationToken);

				if (isInUse)
				{
					return Result.Failure(KnowledgeUnitErrors.InUseCannotDelete);
				}
			}

			_repository.Delete(unit);

			return Result.Success();
		}, cancellationToken);
	}
}
