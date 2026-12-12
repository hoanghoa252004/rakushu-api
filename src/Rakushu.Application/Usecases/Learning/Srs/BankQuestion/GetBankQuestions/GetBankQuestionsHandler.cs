using MediatR;
using Rakushu.Domain.Common.Results;
using Rakushu.Domain.Entities.Knowledge.KnowledgeMeaning;
using Rakushu.Domain.Entities.Srs.BankQuestion;

namespace Rakushu.Application.Usecases.Learning.Srs.BankQuestion.GetBankQuestions;

internal sealed class GetBankQuestionsHandler : IRequestHandler<GetBankQuestionsQuery, Result<IReadOnlyList<BankQuestionSummaryDto>>>
{
	private readonly IBankQuestionRepository _bankQuestionRepository;
	private readonly Rakushu.Application.Usecases.Learning.Srs.IQuestionMediaResolver _mediaResolver;

	public GetBankQuestionsHandler(
		IBankQuestionRepository bankQuestionRepository,
		Rakushu.Application.Usecases.Learning.Srs.IQuestionMediaResolver mediaResolver)
	{
		_bankQuestionRepository = bankQuestionRepository;
		_mediaResolver = mediaResolver;
	}

	public async Task<Result<IReadOnlyList<BankQuestionSummaryDto>>> Handle(
		GetBankQuestionsQuery request,
		CancellationToken cancellationToken)
	{
		KnowledgeMeaningId? meaningId = request.MeaningId.HasValue && request.MeaningId.Value != Guid.Empty
			? KnowledgeMeaningId.From(request.MeaningId.Value)
			: null;

		int page = Math.Max(1, request.Page);
		int pageSize = Math.Clamp(request.PageSize, 1, 100);

		var (items, totalCount) = await _bankQuestionRepository.GetQuestionsAsync(
			meaningId,
			request.QuestionTypeId,
			request.IsActive,
			request.Status,
			request.SourceType,
			page,
			pageSize,
			cancellationToken);

		var mediaMap = await _mediaResolver.ResolveBatchAsync(
			items.Select(bq => new Rakushu.Application.Usecases.Learning.Srs.QuestionMediaResolveItem(
				bq.Id.Value,
				bq.QuestionType?.Code,
				bq.MediaMetadata,
				bq.KnowledgeMeaningId.Value,
				bq.KnowledgeMeaning?.KnowledgeUnit?.Expression,
				bq.KnowledgeMeaning?.KnowledgeUnit?.Reading)).ToList(),
			cancellationToken);

		var dtos = items.Select(bq =>
		{
			var media = mediaMap[bq.Id.Value];
			return new BankQuestionSummaryDto(
				bq.Id.Value,
				bq.KnowledgeMeaningId.Value,
				bq.KnowledgeMeaning?.KnowledgeUnit?.Expression,
				bq.KnowledgeMeaning?.Meaning,
				bq.QuestionTypeId.Value,
				bq.QuestionType?.Code,
				bq.Question,
				bq.IsActive,
				bq.Status,
				bq.SourceType,
				bq.CreatedAt,
				media.MediaType,
				media.MediaUrl,
				media.MediaMetadata);
		}).ToList();

		return Result.Success<IReadOnlyList<BankQuestionSummaryDto>>(dtos);
	}
}
