using MediatR;
using Rakushu.Application.Abstractions.Infrastructure.Storage;
using Rakushu.Domain.Common.Results;
using Rakushu.Domain.Entities.Srs.BankQuestion;

namespace Rakushu.Application.Usecases.Learning.Srs.BankQuestion.GetBankQuestionById;

internal sealed class GetBankQuestionByIdHandler : IRequestHandler<GetBankQuestionByIdQuery, Result<BankQuestionDetailDto>>
{
	private readonly IBankQuestionRepository _bankQuestionRepository;
	private readonly Rakushu.Application.Usecases.Learning.Srs.IQuestionMediaResolver _mediaResolver;

	public GetBankQuestionByIdHandler(
		IBankQuestionRepository bankQuestionRepository,
		Rakushu.Application.Usecases.Learning.Srs.IQuestionMediaResolver mediaResolver)
	{
		_bankQuestionRepository = bankQuestionRepository;
		_mediaResolver = mediaResolver;
	}

	public async Task<Result<BankQuestionDetailDto>> Handle(
		GetBankQuestionByIdQuery request,
		CancellationToken cancellationToken)
	{
		var questionId = BankQuestionId.From(request.Id);
		var bq = await _bankQuestionRepository.GetByIdWithDetailsAsync(questionId, cancellationToken);
		if (bq is null)
			return Result.Failure<BankQuestionDetailDto>(BankQuestionErrors.NotFound);

		var parsedAnswers = QuizOptionParser.Parse(bq.Answers)
			.Select(opt => new QuestionAnswerDto(opt.Id, opt.Text))
			.ToList();

		var resolvedMedia = await _mediaResolver.ResolveSingleAsync(
			new Rakushu.Application.Usecases.Learning.Srs.QuestionMediaResolveItem(
				bq.Id.Value,
				bq.QuestionType?.Code,
				bq.MediaMetadata,
				bq.KnowledgeMeaningId.Value,
				bq.KnowledgeMeaning?.KnowledgeUnit?.Expression,
				bq.KnowledgeMeaning?.KnowledgeUnit?.Reading),
			cancellationToken);

		var dto = new BankQuestionDetailDto(
			bq.Id.Value,
			bq.KnowledgeMeaningId.Value,
			bq.KnowledgeMeaning?.KnowledgeUnit?.Expression,
			bq.KnowledgeMeaning?.Meaning,
			bq.QuestionTypeId.Value,
			bq.QuestionType?.Code,
			bq.Question,
			parsedAnswers,
			bq.CorrectAnswer,
			bq.Explanation,
			bq.IsActive,
			bq.Status,
			bq.SourceType,
			bq.ReviewedAt,
			bq.CreatedAt,
			bq.UpdatedAt,
			resolvedMedia.MediaType,
			resolvedMedia.MediaUrl,
			resolvedMedia.MediaMetadata,
			bq.QuestionType?.AnswerMode,
			bq.QuestionType?.SrsStage);

		return Result.Success(dto);
	}
}
