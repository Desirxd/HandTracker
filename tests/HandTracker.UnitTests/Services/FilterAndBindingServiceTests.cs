using HandTracker.UnitTests.Helpers;
using HandTracker.Web.Models;
using HandTracker.Web.Services;
using Microsoft.EntityFrameworkCore;

namespace HandTracker.UnitTests.Services;

public class FilterServiceTests : IDisposable
{
    private readonly TestDb _db = new();
    private readonly FilterService _sut;

    public FilterServiceTests() => _sut = new FilterService(_db.Context);

    public void Dispose() => _db.Dispose();

    [Fact]
    public async Task CreateAsync_Valid_SavesTrimmed()
    {
        // Arrange
        var filter = new FilterPreset { Name = "  Розмиття  ", Type = FilterType.Blur, Intensity = 40, Description = " " };

        // Act
        var result = await _sut.CreateAsync(filter);

        // Assert
        Assert.True(result.Success);
        var saved = await _db.Context.Filters.SingleAsync();
        Assert.Equal("Розмиття", saved.Name);
        Assert.Null(saved.Description);
        Assert.Equal(FilterType.Blur, saved.Type);
    }

    [Theory]
    [InlineData("Ретро")]
    [InlineData("РЕТРО")]
    [InlineData(" ретро ")]
    public async Task CreateAsync_DuplicateNameIgnoringCase_Fails(string name)
    {
        _db.AddFilter("Ретро", FilterType.Sepia);

        var result = await _sut.CreateAsync(new FilterPreset { Name = name, Intensity = 50 });

        Assert.False(result.Success);
        Assert.Equal(nameof(FilterPreset.Name), result.Field);
        Assert.Equal(1, await _db.Context.Filters.CountAsync());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(101)]
    public async Task CreateAsync_IntensityOutOfRange_Fails(int intensity)
    {
        var result = await _sut.CreateAsync(new FilterPreset { Name = "Тест", Intensity = intensity });

        Assert.False(result.Success);
        Assert.Equal(nameof(FilterPreset.Intensity), result.Field);
    }

    [Theory]
    [InlineData(1)]   // нижня межа
    [InlineData(100)] // верхня межа
    public async Task CreateAsync_IntensityExactlyOnBoundary_Succeeds(int intensity)
    {
        // Arrange
        var filter = new FilterPreset { Name = "Межа", Type = FilterType.Sepia, Intensity = intensity };

        // Act
        var result = await _sut.CreateAsync(filter);

        // Assert
        Assert.True(result.Success);
        Assert.Equal(intensity, (await _db.Context.Filters.SingleAsync()).Intensity);
    }

    [Fact]
    public async Task CreateAsync_UnknownType_Fails()
    {
        var result = await _sut.CreateAsync(new FilterPreset { Name = "Тест", Type = (FilterType)42, Intensity = 50 });

        Assert.False(result.Success);
        Assert.Equal(nameof(FilterPreset.Type), result.Field);
    }

    [Fact]
    public async Task GetAllAsync_OrderedByNameWithBindings()
    {
        var b = _db.AddFilter("Б-фільтр");
        _db.AddFilter("А-фільтр");
        _db.AddBinding(PinchFinger.Index, b.Id);

        var result = await _sut.GetAllAsync();

        Assert.Equal(new[] { "А-фільтр", "Б-фільтр" }, result.Select(f => f.Name));
        Assert.Single(result[1].Bindings);
    }

    [Fact]
    public async Task UpdateAsync_ChangesTypeAndIntensity()
    {
        var f = _db.AddFilter("Фільтр");

        var result = await _sut.UpdateAsync(new FilterPreset { Id = f.Id, Name = "Фільтр", Type = FilterType.Invert, Intensity = 70 });

        Assert.True(result.Success);
        _db.Context.ChangeTracker.Clear();
        var saved = await _db.Context.Filters.FindAsync(f.Id);
        Assert.Equal(FilterType.Invert, saved!.Type);
        Assert.Equal(70, saved.Intensity);
    }

    [Fact]
    public async Task UpdateAsync_NotExisting_ReturnsNotFound()
    {
        var result = await _sut.UpdateAsync(new FilterPreset { Id = 99, Name = "Х", Intensity = 10 });

        Assert.True(result.IsNotFound);
    }

    [Fact]
    public async Task DeleteAsync_BoundFilter_FailsAndKeepsIt()
    {
        // Arrange
        var f = _db.AddFilter("Ч/б");
        _db.AddBinding(PinchFinger.Index, f.Id);

        // Act
        var result = await _sut.DeleteAsync(f.Id);

        // Assert
        Assert.False(result.Success);
        Assert.False(result.IsNotFound);
        Assert.Contains("прив'язаний", result.Error);
        Assert.Equal(1, await _db.Context.Filters.CountAsync());
    }

    [Fact]
    public async Task DeleteAsync_FilterUsedBySnapshot_DeletesAndKeepsSnapshotWithoutFilter()
    {
        // Arrange
        var f = _db.AddFilter("Ч/б");
        var s = _db.AddSnapshot("Фото", f.Id);

        // Act
        var result = await _sut.DeleteAsync(f.Id);

        // Assert
        Assert.True(result.Success);
        _db.Context.ChangeTracker.Clear();
        var snapshot = await _db.Context.Snapshots.FindAsync(s.Id);
        Assert.NotNull(snapshot);
        Assert.Null(snapshot!.FilterPresetId);
    }

    [Fact]
    public async Task DeleteAsync_NotExisting_ReturnsNotFound()
    {
        Assert.True((await _sut.DeleteAsync(5)).IsNotFound);
    }
}

public class BindingServiceTests : IDisposable
{
    private readonly TestDb _db = new();
    private readonly BindingService _sut;
    private readonly FilterPreset _gray;

    public BindingServiceTests()
    {
        _sut = new BindingService(_db.Context);
        _gray = _db.AddFilter("Ч/б");
    }

    public void Dispose() => _db.Dispose();

    [Fact]
    public async Task CreateAsync_Valid_Saves()
    {
        var result = await _sut.CreateAsync(new GestureBinding { Finger = PinchFinger.Ring, FilterPresetId = _gray.Id, Note = " тест " });

        Assert.True(result.Success);
        var saved = await _db.Context.Bindings.SingleAsync();
        Assert.Equal(PinchFinger.Ring, saved.Finger);
        Assert.Equal("тест", saved.Note);
    }

    [Fact]
    public async Task CreateAsync_FingerAlreadyBound_Fails()
    {
        _db.AddBinding(PinchFinger.Index, _gray.Id);
        var other = _db.AddFilter("Інший");

        var result = await _sut.CreateAsync(new GestureBinding { Finger = PinchFinger.Index, FilterPresetId = other.Id });

        Assert.False(result.Success);
        Assert.Equal(nameof(GestureBinding.Finger), result.Field);
    }

    [Fact]
    public async Task CreateAsync_UnknownFilter_Fails()
    {
        var result = await _sut.CreateAsync(new GestureBinding { Finger = PinchFinger.Index, FilterPresetId = 999 });

        Assert.False(result.Success);
        Assert.Equal(nameof(GestureBinding.FilterPresetId), result.Field);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(5)]
    public async Task CreateAsync_UndefinedFinger_Fails(int finger)
    {
        var result = await _sut.CreateAsync(new GestureBinding { Finger = (PinchFinger)finger, FilterPresetId = _gray.Id });

        Assert.False(result.Success);
        Assert.Equal(nameof(GestureBinding.Finger), result.Field);
    }

    [Fact]
    public async Task UpdateAsync_SameFingerOnItself_IsAllowed()
    {
        var b = _db.AddBinding(PinchFinger.Index, _gray.Id);
        var blur = _db.AddFilter("Розмиття", FilterType.Blur, 40);

        var result = await _sut.UpdateAsync(new GestureBinding { Id = b.Id, Finger = PinchFinger.Index, FilterPresetId = blur.Id });

        Assert.True(result.Success);
    }

    [Fact]
    public async Task GetFilterForPinchAsync_Bound_ReturnsFilter()
    {
        _db.AddBinding(PinchFinger.Middle, _gray.Id);

        var filter = await _sut.GetFilterForPinchAsync(PinchFinger.Middle);

        Assert.Equal("Ч/б", filter!.Name);
    }

    [Fact]
    public async Task GetFilterForPinchAsync_NotBound_ReturnsNull()
    {
        Assert.Null(await _sut.GetFilterForPinchAsync(PinchFinger.Pinky));
    }

    [Fact]
    public async Task GetAllAsync_OrderedByFinger()
    {
        _db.AddBinding(PinchFinger.Pinky, _gray.Id);
        _db.AddBinding(PinchFinger.Index, _gray.Id);

        var result = await _sut.GetAllAsync();

        Assert.Equal(new[] { PinchFinger.Index, PinchFinger.Pinky }, result.Select(b => b.Finger));
    }

    [Fact]
    public async Task DeleteAsync_RemovesBinding()
    {
        var b = _db.AddBinding(PinchFinger.Index, _gray.Id);

        Assert.True((await _sut.DeleteAsync(b.Id)).Success);
        Assert.Empty(_db.Context.Bindings);
    }
}
