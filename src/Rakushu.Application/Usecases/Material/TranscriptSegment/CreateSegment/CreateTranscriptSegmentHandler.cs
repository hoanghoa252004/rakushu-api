using MediatR;
using Rakushu.Application.Usecases.Material.Transcript;
using Rakushu.Domain.Common.Contract;
using Rakushu.Domain.Common.Results;
using Rakushu.Domain.Entities.Material.Transcript;
using Rakushu.Domain.Entities.Material.Transcript.TranscriptSegment;
using Rakushu.Domain.Entities.Material.Transcript.TranscriptSpeaker;
using Rakushu.Domain.Entities.Material.Video;
using Rakushu.Domain.Entities.Shadowing.Speaker;

namespace Rakushu.Application.Usecases.Material.TranscriptSegment.CreateSegment;
internal sealed class CreateTranscriptSegmentHandler
    : IRequestHandler<CreateTranscriptSegmentCommand, Result<Guid>>
{
    private readonly IVideoRepository _videoRepository;
    private readonly ISpeakerRepository _speakerRepository;
    private readonly ISegmentNlpService _segmentNlpService;
    private readonly IUnitOfWork _unitOfWork;

    public CreateTranscriptSegmentHandler(
        IVideoRepository videoRepository,
        ISpeakerRepository speakerRepository,
        ISegmentNlpService segmentNlpService,
        IUnitOfWork unitOfWork)
    {
        _videoRepository = videoRepository;
        _speakerRepository = speakerRepository;
        _segmentNlpService = segmentNlpService;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<Guid>> Handle(
        CreateTranscriptSegmentCommand request,
        CancellationToken cancellationToken)
    {
        return await _unitOfWork.ExecuteAsync(async () =>
        {
            // 1. Get video
            var video = await _videoRepository.GetByIdAsync(
                VideoId.From(request.VideoId),
                cancellationToken);

            if (video is null)
                return Result.Failure<Guid>(VideoErrors.NotFound);

            // 2. Get transcript
            var transcript = video.Transcript;

            if (transcript is null)
                return Result.Failure<Guid>(TranscriptErrors.NotFound);

            // 3. Validate transcript modification
            if (video.Status == VideoStatus.Processing
                && transcript.IsReviewed)
            {
                return Result.Failure<Guid>(
                    TranscriptErrors.CannotModifyReviewedTranscript);
            }

            // 4. Validate speaker
            TranscriptSpeaker? transcriptSpeaker = null;

            if (request.SpeakerId is not null)
            {
                var speakerId = SpeakerId.From(request.SpeakerId.Value);

                var speaker = await _speakerRepository.GetByIdAsync(
                    speakerId,
                    cancellationToken);

                if (speaker is null)
                    return Result.Failure<Guid>(SpeakerErrors.NotFound);

                transcriptSpeaker = transcript.TranscriptSpeakers
                    .FirstOrDefault(x => x.SpeakerId == speakerId);
            }

            // 5. Determine sequence
            var currentCount = transcript.TranscriptSegments.Count;

            var sequence = request.Sequence ?? (currentCount + 1);

            // 6. Create segment
            var segmentResult = transcript.InsertSegment(
                transcriptSpeaker?.Id,
                request.Text,
                request.StartTime,
                request.EndTime,
                sequence,
                DateTimeOffset.UtcNow);

            if (segmentResult.IsFailure)
                return Result.Failure<Guid>(segmentResult.Error);

            var segment = segmentResult.Value;

            // 7. Add subtitle (optional)
            if (request.Subtitle is not null)
            {
                var subtitleResult = segment.AddSubtitle(
                    request.Subtitle.LanguageCode,
                    request.Subtitle.Text);

                if (subtitleResult.IsFailure)
                    return Result.Failure<Guid>(subtitleResult.Error);
            }

            // 8. Add transcript items
            foreach (var item in request.Items.OrderBy(x => x.Sequence))
            {
                var itemResult = segment.AddItem(
                    item.Text,
                    item.Type,
                    item.StartTime,
                    item.EndTime,
                    item.Confidence,
                    item.Sequence);

                if (itemResult.IsFailure)
                    return Result.Failure<Guid>(itemResult.Error);
            }

            // 9. Run NLP to generate Bunsetsus and Tokens (only when transcript is reviewed)
            if (transcript.IsReviewed)
            {
                await _segmentNlpService.ReplaceAsync(
                    segment,
                    cancellationToken);
            }

            return Result.Success(segment.Id.Value);

        }, cancellationToken);
    }
}