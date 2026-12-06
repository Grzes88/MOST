using FluentValidation;
using MediatR;
using Most.Application.Abstractions;
using Most.Core.Entities.Content;
using Most.Core.Errors;

namespace Most.Application.Features.Content.Media.Commands;

/// <summary>
/// Uploads an image (JPEG, PNG or WebP up to 10 MB): stores its WebP variants without metadata and creates the
/// <see cref="MediaAsset"/>. The original file is not kept.
/// </summary>
public static class UploadMediaAsset
{
    /// <param name="Content">The uploaded file; read once by the handler.</param>
    /// <param name="Length">Declared length of the file (checked again while reading).</param>
    public sealed record Command(Stream? Content, long Length, string? AltText) : IRequest<Guid>;

    public sealed class Validator : AbstractValidator<Command>
    {
        public Validator()
        {
            RuleFor(x => x.Content)
                .NotNull().WithErrorCode(ContentErrors.MediaFileRequired)
                .OverridePropertyName("file");
            RuleFor(x => x.Length)
                .Cascade(CascadeMode.Stop)
                .GreaterThan(0).WithErrorCode(ContentErrors.MediaFileRequired)
                .Must((_, length, context) =>
                {
                    context.MessageFormatter.AppendArgument("MaxMegabytes", MediaAsset.MaxFileBytes / (1024 * 1024));
                    return length <= MediaAsset.MaxFileBytes;
                }).WithErrorCode(ContentErrors.MediaTooLarge)
                .When(x => x.Content is not null)
                .OverridePropertyName("file");
            RuleFor(x => x.AltText)
                .MaximumLength(MediaAsset.AltTextMaxLength).WithErrorCode(ContentErrors.MediaAltTextTooLong);
        }
    }

    internal sealed class Handler(
        IAppDbContext db,
        IExecutionContext context,
        IImageProcessor images,
        IMediaStorage storage,
        TimeProvider time) : IRequestHandler<Command, Guid>
    {
        public async Task<Guid> Handle(Command command, CancellationToken ct)
        {
            var image = await images.ProcessAsync(command.Content!, ct);
            var asset = MediaAsset.Create(
                context.Workspace.Id,
                context.Actor.Id,
                image.ContentType,
                image.Width,
                image.Height,
                image.SizeBytes,
                command.AltText,
                time.GetUtcNow());

            db.MediaAssets.Add(asset);
            try
            {
                // Files first: a row never points at files that do not exist.
                await storage.SaveVariantsAsync(asset.BlobPath, image.Variants, ct);
                await db.SaveChangesAsync(ct);
            }
            catch
            {
                // Nothing references the files yet; do not leave them behind.
                await storage.DeleteVariantsAsync(asset.BlobPath, image.Variants.Select(v => v.Width), CancellationToken.None);
                throw;
            }

            return asset.Id;
        }
    }
}
