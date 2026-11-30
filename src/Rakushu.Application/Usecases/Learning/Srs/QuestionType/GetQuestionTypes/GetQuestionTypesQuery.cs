using MediatR;
using Rakushu.Domain.Common.Results;

namespace Rakushu.Application.Usecases.Learning.Srs.QuestionType.GetQuestionTypes;

public sealed record GetQuestionTypesQuery(
	bool IncludeInactive = false,
	string? SearchTerm = null) : IRequest<Result<IReadOnlyList<QuestionTypeDto>>>;
