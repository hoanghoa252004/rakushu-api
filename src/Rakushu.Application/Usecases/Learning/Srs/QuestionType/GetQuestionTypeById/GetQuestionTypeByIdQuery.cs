using MediatR;
using Rakushu.Domain.Common.Results;

namespace Rakushu.Application.Usecases.Learning.Srs.QuestionType.GetQuestionTypeById;

public sealed record GetQuestionTypeByIdQuery(Guid QuestionTypeId) : IRequest<Result<QuestionTypeDto>>;
