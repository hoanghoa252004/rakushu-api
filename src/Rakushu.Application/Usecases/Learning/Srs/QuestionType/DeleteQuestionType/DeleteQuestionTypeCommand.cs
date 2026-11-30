using MediatR;
using Rakushu.Domain.Common.Results;

namespace Rakushu.Application.Usecases.Learning.Srs.QuestionType.DeleteQuestionType;

public sealed record DeleteQuestionTypeCommand(Guid QuestionTypeId) : IRequest<Result>;
