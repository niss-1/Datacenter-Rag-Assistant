using DatacenterRag.Api.Models;
using DatacenterRag.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace DatacenterRag.Api.Controllers;

[ApiController]
[Route("api/documents")]
public class DocumentsController : ControllerBase
{
    private readonly DocumentService _documents;

    public DocumentsController(DocumentService documents) => _documents = documents;

    [HttpGet]
    public async Task<ActionResult<List<DocumentDto>>> List(CancellationToken ct) =>
        Ok(await _documents.ListAsync(ct));

    [HttpPost("upload")]
    [RequestSizeLimit(25_000_000)]
    public async Task<ActionResult> Upload(IFormFile file, CancellationToken ct)
    {
        if (file is null)
            return BadRequest(new ApiError("Dosya gerekli."));

        var (doc, error, duplicate) = await _documents.UploadAsync(file, ct);
        if (error is not null)
        {
            if (duplicate)
                return Conflict(new ApiError(error));
            return BadRequest(new ApiError(error));
        }

        return Ok(new { message = "Doküman başarıyla eklendi.", document = doc });
    }

    [HttpDelete("{id:guid}")]
    public async Task<ActionResult> Delete(Guid id, CancellationToken ct)
    {
        var (ok, error) = await _documents.DeleteAsync(id, ct);
        if (!ok)
            return NotFound(new ApiError(error ?? "Doküman bulunamadı."));
        return Ok(new { message = "Doküman silindi." });
    }

    [HttpPost("{id:guid}/activate")]
    public async Task<ActionResult> Activate(Guid id, CancellationToken ct)
    {
        var (ok, error) = await _documents.SetActiveAsync(id, true, ct);
        if (!ok)
            return NotFound(new ApiError(error ?? "Doküman bulunamadı."));
        return Ok(new { message = "Doküman aktifleştirildi." });
    }

    [HttpPost("{id:guid}/deactivate")]
    public async Task<ActionResult> Deactivate(Guid id, CancellationToken ct)
    {
        var (ok, error) = await _documents.SetActiveAsync(id, false, ct);
        if (!ok)
            return NotFound(new ApiError(error ?? "Doküman bulunamadı."));
        return Ok(new { message = "Doküman pasifleştirildi." });
    }
}
