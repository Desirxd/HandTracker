using HandTracker.UnitTests.Helpers;
using HandTracker.Web.Models;
using HandTracker.Web.Services;

namespace HandTracker.UnitTests.Analysis;

public class FilterCssTests
{
    [Theory]
    [InlineData(FilterType.Grayscale, 100, "grayscale(1)")]
    [InlineData(FilterType.Grayscale, 50, "grayscale(0.5)")]
    [InlineData(FilterType.Sepia, 90, "sepia(0.9)")]
    [InlineData(FilterType.Invert, 1, "invert(0.01)")]
    [InlineData(FilterType.Blur, 40, "blur(8px)")]
    [InlineData(FilterType.Blur, 100, "blur(20px)")]
    [InlineData(FilterType.Brightness, 50, "brightness(1.5)")]
    [InlineData(FilterType.Contrast, 60, "contrast(2.2)")]
    [InlineData(FilterType.Saturate, 25, "saturate(2)")]
    [InlineData(FilterType.HueRotate, 50, "hue-rotate(180deg)")]
    public void BuildCss_ReturnsExpectedCssFilter(FilterType type, int intensity, string expected)
    {
        Assert.Equal(expected, FilterPreset.BuildCss(type, intensity));
    }

    [Fact]
    public void ToCss_UsesTypeAndIntensityOfPreset()
    {
        var preset = new FilterPreset { Type = FilterType.Blur, Intensity = 10 };

        Assert.Equal("blur(2px)", preset.ToCss());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(101)]
    public void BuildCss_IntensityOutOfRange_Throws(int intensity)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => FilterPreset.BuildCss(FilterType.Grayscale, intensity));
    }

    [Fact]
    public void BuildCss_UnknownType_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => FilterPreset.BuildCss((FilterType)99, 50));
    }

    [Fact]
    public void GetDisplayName_ReturnsUkrainianName()
    {
        Assert.Equal("Розмиття", FilterType.Blur.GetDisplayName());
        Assert.Equal("Великий + мізинець", PinchFinger.Pinky.GetDisplayName());
    }
}

public class ImageValidatorTests
{
    [Fact]
    public void DetectContentType_Png() => Assert.Equal("image/png", ImageValidator.DetectContentType(TestImages.Png));

    [Fact]
    public void DetectContentType_Jpeg() => Assert.Equal("image/jpeg", ImageValidator.DetectContentType(TestImages.Jpeg));

    [Fact]
    public void DetectContentType_Gif_ReturnsNull() => Assert.Null(ImageValidator.DetectContentType(TestImages.Gif));

    [Fact]
    public void DetectContentType_Empty_ReturnsNull() => Assert.Null(ImageValidator.DetectContentType(Array.Empty<byte>()));

    [Fact]
    public void ParseDataUrl_ValidJpeg_ReturnsBytes()
    {
        // Arrange
        var dataUrl = "data:image/jpeg;base64," + Convert.ToBase64String(TestImages.Jpeg);

        // Act
        var bytes = ImageValidator.ParseDataUrl(dataUrl);

        // Assert
        Assert.Equal(TestImages.Jpeg, bytes);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("hello")]
    [InlineData("data:text/plain;base64,SGVsbG8=")]
    [InlineData("data:image/png,raw")]
    [InlineData("data:image/png;base64,@@not-base64@@")]
    public void ParseDataUrl_Invalid_ReturnsNull(string? dataUrl)
    {
        Assert.Null(ImageValidator.ParseDataUrl(dataUrl));
    }
}
