using HandTracker.Web.Models;
using HandTracker.Web.Services;
using Microsoft.AspNetCore.Mvc;

namespace HandTracker.Web.Controllers.Api;

/// <summary>JSON API, яке викликає сторінка студії.</summary>
[ApiController]
[Route("api/studio")]
public class StudioApiController : ControllerBase
{
    public const int MaxHands = 2;

    private readonly IHandAnalyzer _analyzer;
    private readonly IBindingService _bindings;
    private readonly ISnapshotService _snapshots;

    public StudioApiController(IHandAnalyzer analyzer, IBindingService bindings, ISnapshotService snapshots)
    {
        _analyzer = analyzer;
        _bindings = bindings;
        _snapshots = snapshots;
    }

    /// <summary>
    /// POST api/studio/analyze — аналіз 0..2 рук: щипки, поза «L», рамка між руками
    /// та фільтр, прив'язаний до щипка.
    /// </summary>
    [HttpPost("analyze")]
    public async Task<ActionResult<AnalyzeResponse>> Analyze([FromBody] AnalyzeRequest request)
    {
        if (request.Hands.Count > MaxHands)
            return BadRequest(new { error = $"Підтримується не більше {MaxHands} рук" });
        if (request.Hands.Any(h => h.Landmarks.Count != HandAnalyzer.LandmarkCount))
            return BadRequest(new { error = $"Для кожної руки очікується {HandAnalyzer.LandmarkCount} точок" });

        try
        {
            var response = new AnalyzeResponse
            {
                Hands = request.Hands.Select(h => _analyzer.Analyze(h.Landmarks)).ToList()
            };

            if (request.Hands.Count == 2)
                response.Frame = _analyzer.BuildFrame(request.Hands[0].Landmarks, request.Hands[1].Landmarks);

            response.Pinch = response.Hands.Select(h => h.Pinch).FirstOrDefault(p => p is not null);
            if (response.Pinch is { } pinch)
            {
                var filter = await _bindings.GetFilterForPinchAsync(pinch);
                if (filter is not null)
                    response.PinchFilter = new ActiveFilterDto { Id = filter.Id, Name = filter.Name, Css = filter.ToCss() };
            }

            return Ok(response);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    /// <summary>POST api/studio/snapshots — зберегти кадр з canvas.</summary>
    [HttpPost("snapshots")]
    [RequestSizeLimit(10 * 1024 * 1024)]
    public async Task<IActionResult> CreateSnapshot([FromBody] CreateSnapshotRequest request)
    {
        var image = ImageValidator.ParseDataUrl(request.ImageDataUrl);
        if (image is null) return BadRequest(new { error = "Некоректне зображення", field = "Image" });

        var result = await _snapshots.CreateAsync(request.Title, image, request.FilterPresetId, null);
        if (!result.Success) return BadRequest(new { error = result.Error, field = result.Field });

        return Ok(new { id = result.Id, url = Url.Action("Details", "Snapshots", new { id = result.Id }) });
    }
}
