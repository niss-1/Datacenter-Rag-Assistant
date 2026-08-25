using DatacenterRag.Api.Configuration;
using DatacenterRag.Api.Models;
using DatacenterRag.Api.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace DatacenterRag.Api.Controllers;

[ApiController]
[Route("api/ollama")]
public class OllamaController : ControllerBase
{
    private readonly OllamaService _ollama;
    private readonly RagOptions _options;

    public OllamaController(OllamaService ollama, IOptions<RagOptions> options)
    {
        _ollama = ollama;
        _options = options.Value;
    }

    [HttpGet("status")]
    public async Task<ActionResult<OllamaStatusDto>> Status(CancellationToken ct)
    {
        var (connected, models) = await _ollama.GetStatusAsync(ct);
        if (!connected)
        {
            return Ok(new OllamaStatusDto(
                false,
                _options.OllamaModel,
                _options.OllamaEmbeddingModel,
                false,
                false,
                "Ollama Offline"));
        }

        var modelOk = _ollama.HasModel(models, _options.OllamaModel);
        var embOk = _ollama.HasModel(models, _options.OllamaEmbeddingModel);

        return Ok(new OllamaStatusDto(
            true,
            _options.OllamaModel,
            _options.OllamaEmbeddingModel,
            modelOk,
            embOk,
            "Ollama Connected"));
    }
}
