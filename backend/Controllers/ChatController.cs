using DatacenterRag.Api.Models;
using DatacenterRag.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace DatacenterRag.Api.Controllers;

[ApiController]
[Route("api")]
public class ChatController : ControllerBase
{
    private readonly RagChatService _chat;
    private readonly RetrievalService _retrieval;
    private readonly DocumentService _documents;

    public ChatController(RagChatService chat, RetrievalService retrieval, DocumentService documents)
    {
        _chat = chat;
        _retrieval = retrieval;
        _documents = documents;
    }

    /// <summary>
    /// NDJSON stream: {type:"sources"|"token"|"done"|"error", data:...}
    /// </summary>
    [HttpPost("chat")]
    public async Task Chat([FromBody] ChatRequest request, CancellationToken ct)
    {
        // Buffering kapalı: tokenlar birikmeden frontend'e aksın
        HttpContext.Features.Get<Microsoft.AspNetCore.Http.Features.IHttpResponseBodyFeature>()
            ?.DisableBuffering();

        Response.ContentType = "application/x-ndjson; charset=utf-8";
        Response.Headers.CacheControl = "no-cache, no-store";
        Response.Headers.Append("X-Accel-Buffering", "no");

        try
        {
            await foreach (var line in _chat.StreamChatAsync(request.Question ?? "", ct))
            {
                await Response.WriteAsync(line, ct);
                await Response.Body.FlushAsync(ct);
            }
        }
        catch (OperationCanceledException)
        {
            // istemci iptal etti
        }
        catch (Exception)
        {
            var err = System.Text.Json.JsonSerializer.Serialize(new
            {
                type = "error",
                data = new { message = "Local AI modeline bağlanılamadı. Lütfen Ollama'nın çalıştığından emin olun." }
            }) + "\n";
            await Response.WriteAsync(err, ct);
            await Response.Body.FlushAsync(ct);
        }
    }

    [HttpPost("search")]
    public async Task<ActionResult<SearchResponse>> Search([FromBody] SearchRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Query))
            return BadRequest(new ApiError("Query boş olamaz."));

        try
        {
            var outcome = await _retrieval.SearchDetailedAsync(request.Query, request.TopK, ct);
            return Ok(new SearchResponse(
                outcome.Accepted,
                outcome.HasRelevantContext,
                outcome.Candidates.Take(10).ToList()));
        }
        catch (Exception)
        {
            return StatusCode(503, new ApiError(
                "Local AI modeline bağlanılamadı. Lütfen Ollama'nın çalıştığından emin olun."));
        }
    }

    [HttpPost("reindex")]
    public async Task<ActionResult> Reindex(CancellationToken ct)
    {
        try
        {
            var (docs, chunks, error) = await _documents.ReindexAsync(ct);
            if (error is not null)
                return BadRequest(new ApiError(error));
            return Ok(new { message = "Reindex tamamlandı.", documents = docs, chunks });
        }
        catch (Exception)
        {
            return StatusCode(503, new ApiError("Embedding oluşturulurken bir hata oluştu."));
        }
    }
}
