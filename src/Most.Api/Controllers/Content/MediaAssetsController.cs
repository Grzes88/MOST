using MediatR;
using Microsoft.AspNetCore.Mvc;
using Most.Application.Features.Content.Media.Commands;
using Most.Application.Features.Content.Media.Models;
using Most.Application.Features.Content.Media.Queries;
using Most.Core.Entities.Content;
using Most.Core.Enums;
using Most.Infrastructure.Auth;
using Most.Infrastructure.Hosting;

namespace Most.Api.Controllers.Content;

[ApiController]
[Route("api/workspaces/{workspaceId:guid}/media")]
public sealed class MediaAssetsController(ISender sender) : ControllerBase
{
    /// <summary>The largest file plus room for the multipart envelope and the alternative text.</summary>
    private const long MaxUploadRequestBytes = MediaAsset.MaxFileBytes + 64 * 1024;

    [HttpGet("{id:guid}")]
    [RequiresPermission(Area.Content, PermissionAction.View)]
    public Task<MediaAssetDto> GetMediaAsset(Guid id, CancellationToken ct)
        => sender.Send(new GetMediaAsset.Query(id), ct);

    /// <remarks>multipart/form-data: <c>file</c> (JPEG, PNG or WebP, up to 10 MB) and optional <c>altText</c>.</remarks>
    [HttpPost]
    [RequiresPermission(Area.Content, PermissionAction.Create)]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(MaxUploadRequestBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxUploadRequestBytes)]
    [DisableFormValueModelBinding]
    public async Task<ActionResult<MediaAssetDto>> UploadMediaAsset(CancellationToken ct)
    {
        // Read here, not by model binding ([DisableFormValueModelBinding]): a body over the limit then ends as
        // 413 common.request_too_large (ExceptionMiddleware), not as a model state error.
        var form = await Request.ReadFormAsync(ct);
        var file = form.Files.GetFile("file");

        await using var content = file?.OpenReadStream();
        var id = await sender.Send(new UploadMediaAsset.Command(content, file?.Length ?? 0, form["altText"].FirstOrDefault()), ct);
        var asset = await sender.Send(new GetMediaAsset.Query(id), ct);
        return CreatedAtAction(nameof(GetMediaAsset), new { workspaceId = RouteData.Values["workspaceId"], id }, asset);
    }

    [HttpPut("{id:guid}")]
    [RequiresPermission(Area.Content, PermissionAction.Edit)]
    public async Task<MediaAssetDto> UpdateMediaAsset(Guid id, UpdateMediaAsset.Command command, CancellationToken ct)
    {
        // The image comes from the route, never from the body.
        await sender.Send(command with { Id = id }, ct);
        return await sender.Send(new GetMediaAsset.Query(id), ct);
    }

    [HttpDelete("{id:guid}")]
    [RequiresPermission(Area.Content, PermissionAction.Delete)]
    public async Task<IActionResult> DeleteMediaAsset(Guid id, CancellationToken ct)
    {
        await sender.Send(new DeleteMediaAsset.Command(id), ct);
        return NoContent();
    }
}
