using HandTracker.UnitTests.Helpers;
using HandTracker.Web.Controllers.Api;
using HandTracker.Web.Models;
using HandTracker.Web.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using Moq;

namespace HandTracker.UnitTests.Controllers;

public class StudioApiControllerTests
{
    private readonly Mock<IBindingService> _bindings = new();
    private readonly Mock<ISnapshotService> _snapshots = new();
    private readonly StudioApiController _sut;

    public StudioApiControllerTests()
    {
        // Справжній HandAnalyzer (чиста логіка), сервіси з БД — моки.
        _sut = new StudioApiController(new HandAnalyzer(), _bindings.Object, _snapshots.Object)
        {
            Url = Mock.Of<IUrlHelper>(u => u.Action(It.IsAny<UrlActionContext>()) == "/Snapshots/Details/5")
        };
    }

    private static AnalyzeRequest Request(params List<Landmark>[] hands) =>
        new() { Hands = hands.Select(h => new HandInput { Landmarks = h }).ToList() };

    private static AnalyzeResponse Ok(ActionResult<AnalyzeResponse> result) =>
        Assert.IsType<AnalyzeResponse>(Assert.IsType<OkObjectResult>(result.Result).Value);

    [Fact]
    public async Task Analyze_TwoLHands_ReturnsActiveFrame()
    {
        // Arrange
        var request = Request(HandBuilder.LPose(0.32, 0.85, 0.15), HandBuilder.LPose(0.68, 0.15, 0.15, 180));

        // Act
        var response = Ok(await _sut.Analyze(request));

        // Assert
        Assert.True(response.FrameActive);
        Assert.Equal(2, response.Hands.Count);
        Assert.All(response.Hands, h => Assert.True(h.IsFramePose));
        Assert.Null(response.Pinch);
    }

    [Fact]
    public async Task Analyze_OneLHand_NoFrame()
    {
        var response = Ok(await _sut.Analyze(Request(HandBuilder.LPose(0.4, 0.8, 0.15))));

        Assert.False(response.FrameActive);
        Assert.Single(response.Hands);
    }

    [Fact]
    public async Task Analyze_NoHands_EmptyResponse()
    {
        var response = Ok(await _sut.Analyze(Request()));

        Assert.Empty(response.Hands);
        Assert.False(response.FrameActive);
    }

    [Fact]
    public async Task Analyze_BoundPinch_ReturnsFilterWithCss()
    {
        // Arrange
        _bindings.Setup(b => b.GetFilterForPinchAsync(PinchFinger.Middle))
            .ReturnsAsync(new FilterPreset { Id = 2, Name = "Розмиття", Type = FilterType.Blur, Intensity = 40 });

        // Act
        var response = Ok(await _sut.Analyze(Request(HandBuilder.Pinch(PinchFinger.Middle, 0.6, 0.85, 0.15))));

        // Assert
        Assert.Equal(PinchFinger.Middle, response.Pinch);
        Assert.NotNull(response.PinchFilter);
        Assert.Equal(2, response.PinchFilter!.Id);
        Assert.Equal("blur(8px)", response.PinchFilter.Css);
    }

    [Fact]
    public async Task Analyze_UnboundPinch_ReturnsPinchWithoutFilter()
    {
        _bindings.Setup(b => b.GetFilterForPinchAsync(It.IsAny<PinchFinger>())).ReturnsAsync((FilterPreset?)null);

        var response = Ok(await _sut.Analyze(Request(HandBuilder.Pinch(PinchFinger.Pinky))));

        Assert.Equal(PinchFinger.Pinky, response.Pinch);
        Assert.Null(response.PinchFilter);
    }

    [Fact]
    public async Task Analyze_NoPinch_DoesNotQueryBindings()
    {
        await _sut.Analyze(Request(HandBuilder.FromPattern("11111")));

        _bindings.Verify(b => b.GetFilterForPinchAsync(It.IsAny<PinchFinger>()), Times.Never);
    }

    [Fact]
    public async Task Analyze_ThreeHands_ReturnsBadRequest()
    {
        var hand = HandBuilder.LPose();

        var result = await _sut.Analyze(Request(hand, hand, hand));

        Assert.IsType<BadRequestObjectResult>(result.Result);
    }

    [Fact]
    public async Task Analyze_WrongLandmarkCount_ReturnsBadRequest()
    {
        var result = await _sut.Analyze(Request(new List<Landmark> { new(0, 0) }));

        Assert.IsType<BadRequestObjectResult>(result.Result);
    }

    [Fact]
    public async Task Analyze_NaNCoordinates_ReturnsBadRequest()
    {
        var hand = HandBuilder.LPose();
        hand[3] = new Landmark(double.NaN, 0);

        var result = await _sut.Analyze(Request(hand));

        Assert.IsType<BadRequestObjectResult>(result.Result);
    }

    [Fact]
    public async Task CreateSnapshot_ValidDataUrl_PassesBytesToService()
    {
        // Arrange
        var request = new CreateSnapshotRequest
        {
            Title = "Кадр", FilterPresetId = 1,
            ImageDataUrl = "data:image/jpeg;base64," + Convert.ToBase64String(TestImages.Jpeg)
        };
        _snapshots.Setup(s => s.CreateAsync("Кадр", It.Is<byte[]>(b => b.SequenceEqual(TestImages.Jpeg)), 1, null))
            .ReturnsAsync(ServiceResult.Ok(5));

        // Act
        var result = await _sut.CreateSnapshot(request);

        // Assert
        Assert.IsType<OkObjectResult>(result);
        _snapshots.VerifyAll();
    }

    [Fact]
    public async Task CreateSnapshot_InvalidDataUrl_ReturnsBadRequestWithoutCallingService()
    {
        var result = await _sut.CreateSnapshot(new CreateSnapshotRequest { Title = "Кадр", ImageDataUrl = "not-an-image" });

        Assert.IsType<BadRequestObjectResult>(result);
        _snapshots.Verify(s => s.CreateAsync(It.IsAny<string>(), It.IsAny<byte[]>(), It.IsAny<int?>(), It.IsAny<string?>()), Times.Never);
    }

    [Fact]
    public async Task CreateSnapshot_ServiceFails_ReturnsBadRequest()
    {
        _snapshots.Setup(s => s.CreateAsync(It.IsAny<string>(), It.IsAny<byte[]>(), It.IsAny<int?>(), null))
            .ReturnsAsync(ServiceResult.Fail("Title", "Назва має містити від 2 до 80 символів"));

        var result = await _sut.CreateSnapshot(new CreateSnapshotRequest
        {
            Title = "x", ImageDataUrl = "data:image/png;base64," + Convert.ToBase64String(TestImages.Png)
        });

        Assert.IsType<BadRequestObjectResult>(result);
    }
}
