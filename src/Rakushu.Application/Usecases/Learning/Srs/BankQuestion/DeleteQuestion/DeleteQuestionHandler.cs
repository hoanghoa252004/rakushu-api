using MediatR;
using Rakushu.Application.Abstractions.Infrastructure.Clock;
using Rakushu.Application.Usecases.Knowledge.KnowledgeUnit;
using Rakushu.Domain.Common.Contract;
using Rakushu.Domain.Common.Results;
using Rakushu.Domain.Entities.Srs.BankQuestion;

namespace Rakushu.Application.Usecases.Learning.Srs.BankQuestion.DeleteQuestion;

internal sealed class DeleteQuestionHandler : IRequestHandler<DeleteQuestionCommand, Result>
{
	private readonly IBankQuestionRepository _bankQuestionRepository;
	private readonly ISystemClock _systemClock;
	private readonly IUnitOfWork _unitOfWork;
	private readonly IKnowledgeUnitActivationService _activationService;

	public DeleteQuestionHandler(
		IBankQuestionRepository bankQuestionRepository,
		ISystemClock systemClock,
		IUnitOfWork unitOfWork,
		IKnowledgeUnitActivationService activationService)
	{
		_bankQuestionRepository = bankQuestionRepository;
		_systemClock = systemClock;
		_unitOfWork = unitOfWork;
		_activationService = activationService;
	}

	public async Task<Result> Handle(
		DeleteQuestionCommand request,
		CancellationToken cancellationToken)
	{
		return await _unitOfWork.ExecuteAsync(async () =>
		{
			var questionId = BankQuestionId.From(request.Id);
			var question = await _bankQuestionRepository.GetByIdWithDetailsAsync(questionId, cancellationToken);
			if (question is null)
			{
				return Result.Failure(BankQuestionErrors.NotFound);
			}

			// Nếu đã là Published và đã bị hủy kích hoạt (!IsActive) => coi như đã bị xóa rồi
			if (question.Status == QuestionStatus.Published && !question.IsActive)
			{
				return Result.Failure(BankQuestionErrors.NotFound);
			}

			var deleteGuard = await _activationService.ValidateCanDeleteQuestionAsync(question, cancellationToken);
			if (deleteGuard.IsFailure)
			{
				return deleteGuard;
			}

			if (question.Status == QuestionStatus.Draft)
			{
				_bankQuestionRepository.Delete(question);
				return Result.Success();
			}

			bool hasBeenUsed = await _bankQuestionRepository.HasBeenUsedInQuizAsync(questionId, cancellationToken);
			bool hasCurationRefs = await _bankQuestionRepository.HasCurationReferencesAsync(questionId, cancellationToken);

			if (hasBeenUsed || hasCurationRefs)
			{
				// Case 2: Đã có người dùng làm bài thi hoặc đã có lịch sử báo cáo Curation
				// => Bắt buộc Soft delete (chuyển isActive = false để bảo vệ tính toàn vẹn lịch sử & đối chiếu)
				question.Deactivate(_systemClock.UtcNow);
				_bankQuestionRepository.Update(question);
			}
			else
			{
				// Case 1: Câu hỏi mới tạo / chưa từng ai làm & chưa có báo cáo => Xóa cứng hoàn toàn khỏi cơ sở dữ liệu
				_bankQuestionRepository.Delete(question);
			}

			return Result.Success();
		}, cancellationToken);
	}
}
