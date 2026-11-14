using HandTracker.UnitTests.Helpers;
using HandTracker.Web.Models;
using HandTracker.Web.Services;

namespace HandTracker.UnitTests.Analysis;

public class HandAnalyzerTests
{
    private readonly HandAnalyzer _sut = new();

    // ---------- шаблон пальців ----------

    [Theory]
    [InlineData("00000")]
    [InlineData("11111")]
    [InlineData("11000")]
    [InlineData("01100")]
    [InlineData("10001")]
    public void GetFingerPattern_SyntheticHand_ReturnsSamePattern(string pattern)
    {
        // Arrange
        var hand = HandBuilder.FromPattern(pattern);

        // Act
        var result = _sut.GetFingerPattern(hand);

        // Assert
        Assert.Equal(pattern, result);
    }

    [Theory]
    [InlineData(0.05, 0.1, 0.1, 0)]
    [InlineData(0.2, 0.5, 0.8, 45)]
    [InlineData(0.15, 0.5, 0.5, 180)]
    [InlineData(0.15, 0.5, 0.5, -90)]
    public void GetFingerPattern_IsInvariantToScalePositionAndRotation(double scale, double x, double y, double rotation)
    {
        var hand = HandBuilder.FromPattern("11000", x, y, scale, rotation);

        Assert.Equal("11000", _sut.GetFingerPattern(hand));
    }

    // ---------- щипок ----------

    [Theory]
    [InlineData(PinchFinger.Index)]
    [InlineData(PinchFinger.Middle)]
    [InlineData(PinchFinger.Ring)]
    [InlineData(PinchFinger.Pinky)]
    public void DetectPinch_ThumbTouchesFinger_ReturnsThatFinger(PinchFinger finger)
    {
        // Arrange
        var hand = HandBuilder.Pinch(finger, 0.5, 0.8, 0.15);

        // Act
        var result = _sut.DetectPinch(hand);

        // Assert
        Assert.Equal(finger, result);
    }

    [Theory]
    [InlineData(90)]
    [InlineData(200)]
    public void DetectPinch_RotatedHand_StillDetected(double rotation)
    {
        var hand = HandBuilder.Pinch(PinchFinger.Ring, 0.5, 0.5, 0.1, rotation);

        Assert.Equal(PinchFinger.Ring, _sut.DetectPinch(hand));
    }

    [Theory]
    [InlineData("11111")] // відкрита долоня
    [InlineData("11000")] // поза «L»
    [InlineData("01100")]
    public void DetectPinch_FingersApart_ReturnsNull(string pattern)
    {
        Assert.Null(_sut.DetectPinch(HandBuilder.FromPattern(pattern)));
    }

    [Fact]
    public void DetectPinch_FistWithThumbNearFingertips_IsNotPinch()
    {
        // Arrange: кулак, кінчик великого пальця притиснутий до зігнутого вказівного
        var hand = HandBuilder.FromPattern("00000");
        hand[HandAnalyzer.ThumbTip] = new Landmark(hand[HandAnalyzer.IndexTip].X + 0.02, hand[HandAnalyzer.IndexTip].Y);

        // Act
        var result = _sut.DetectPinch(hand);

        // Assert: у кулаці інші пальці зігнуті — це не щипок
        Assert.Null(result);
    }

    // ---------- поза «L» і рамка ----------

    [Fact]
    public void IsFramePose_LShape_ReturnsTrue()
    {
        Assert.True(_sut.IsFramePose(HandBuilder.LPose()));
    }

    [Theory]
    [InlineData("11111")]
    [InlineData("01000")]
    [InlineData("11100")]
    public void IsFramePose_OtherShapes_ReturnsFalse(string pattern)
    {
        Assert.False(_sut.IsFramePose(HandBuilder.FromPattern(pattern)));
    }

    [Fact]
    public void BuildFrame_TwoLHands_ReturnsBoundingRectOfThumbAndIndexTips()
    {
        // Arrange: як у демо-режимі — ліва рука знизу, права перевернута зверху
        var left = HandBuilder.LPose(0.32, 0.85, 0.15);
        var right = HandBuilder.LPose(0.68, 0.15, 0.15, 180);

        // Act
        var frame = _sut.BuildFrame(left, right);

        // Assert
        Assert.NotNull(frame);
        Assert.Equal(0.155, frame!.X, 3);
        Assert.Equal(0.30, frame.Y, 3);
        Assert.Equal(0.69, frame.Width, 3);
        Assert.Equal(0.40, frame.Height, 3);
    }

    [Fact]
    public void BuildFrame_OrderOfHands_DoesNotMatter()
    {
        var left = HandBuilder.LPose(0.32, 0.85, 0.15);
        var right = HandBuilder.LPose(0.68, 0.15, 0.15, 180);

        Assert.Equal(_sut.BuildFrame(left, right), _sut.BuildFrame(right, left));
    }

    [Fact]
    public void BuildFrame_OneHandNotInLPose_ReturnsNull()
    {
        var left = HandBuilder.LPose(0.32, 0.85, 0.15);
        var openPalm = HandBuilder.FromPattern("11111", 0.68, 0.15, 0.15, 180);

        Assert.Null(_sut.BuildFrame(left, openPalm));
    }

    [Fact]
    public void BuildFrame_HandsAtSamePlace_TooSmall_ReturnsNull()
    {
        // Обидві руки майже в одній точці — рамка вироджена
        var a = HandBuilder.LPose(0.5, 0.5, 0.01);
        var b = HandBuilder.LPose(0.5, 0.5, 0.01);

        Assert.Null(_sut.BuildFrame(a, b));
    }

    [Fact]
    public void BuildFrame_PointsOutsideImage_AreClampedToFrame()
    {
        var left = HandBuilder.LPose(0.05, 0.95, 0.15);
        var right = HandBuilder.LPose(0.95, 0.05, 0.15, 180);

        var frame = _sut.BuildFrame(left, right)!;

        Assert.True(frame.X >= 0 && frame.Y >= 0);
        Assert.True(frame.X + frame.Width <= 1 && frame.Y + frame.Height <= 1);
    }

    // ---------- Analyze і некоректні дані ----------

    [Fact]
    public void Analyze_PinchHand_FillsAllFields()
    {
        var state = _sut.Analyze(HandBuilder.Pinch(PinchFinger.Middle));

        Assert.Equal(PinchFinger.Middle, state.Pinch);
        Assert.False(state.IsFramePose);
        Assert.Equal(5, state.FingerPattern.Length);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(20)]
    [InlineData(42)]
    public void GetFingerPattern_WrongLandmarkCount_Throws(int count)
    {
        var hand = Enumerable.Range(0, count).Select(_ => new Landmark(0.5, 0.5)).ToList();

        var ex = Assert.Throws<ArgumentException>(() => _sut.GetFingerPattern(hand));
        Assert.Contains("21", ex.Message);
    }

    [Fact]
    public void GetFingerPattern_Null_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => _sut.GetFingerPattern(null!));
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void DetectPinch_InvalidCoordinates_Throws(double bad)
    {
        var hand = HandBuilder.Pinch(PinchFinger.Index);
        hand[8] = new Landmark(bad, 0.3);

        Assert.Throws<ArgumentException>(() => _sut.DetectPinch(hand));
    }
}
