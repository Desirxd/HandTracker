using HandTracker.UnitTests.Helpers;
using HandTracker.Web.Models;
using HandTracker.Web.Services;
using Microsoft.EntityFrameworkCore;

namespace HandTracker.UnitTests.Services;

public class SnapshotServiceTests : IDisposable
{
    private static readonly DateTime Now = new(2026, 11, 15, 12, 0, 0);

    private readonly TestDb _db = new();
    private readonly SnapshotService _sut;
    private readonly FilterPreset _gray;

    public SnapshotServiceTests()
    {
        _sut = new SnapshotService(_db.Context, new FixedTimeProvider(Now));
        _gray = _db.AddFilter("Ч/б");
    }

    public void Dispose() => _db.Dispose();

    [Fact]
    public async Task CreateAsync_ValidJpeg_SavesWithDetectedTypeAndTime()
    {
        // Act
        var result = await _sut.CreateAsync("  Мій кадр ", TestImages.Jpeg, _gray.Id, "нотатка");

        // Assert
        Assert.True(result.Success);
        var saved = await _db.Context.Snapshots.SingleAsync();
        Assert.Equal("Мій кадр", saved.Title);
        Assert.Equal("image/jpeg", saved.ContentType);
        Assert.Equal(Now, saved.CreatedAt);
        Assert.Equal(_gray.Id, saved.FilterPresetId);
    }

    [Fact]
    public async Task CreateAsync_WithoutFilter_IsAllowed()
    {
        var result = await _sut.CreateAsync("Кадр", TestImages.Png, null, null);

        Assert.True(result.Success);
        Assert.Equal("image/png", (await _db.Context.Snapshots.SingleAsync()).ContentType);
    }

    [Fact]
    public async Task CreateAsync_NotAnImage_Fails()
    {
        var result = await _sut.CreateAsync("Кадр", TestImages.Gif, null, null);

        Assert.False(result.Success);
        Assert.Equal("Image", result.Field);
        Assert.Empty(_db.Context.Snapshots);
    }

    [Fact]
    public async Task CreateAsync_NoImage_Fails()
    {
        var result = await _sut.CreateAsync("Кадр", null, null, null);

        Assert.False(result.Success);
        Assert.Equal("Image", result.Field);
    }

    [Fact]
    public async Task CreateAsync_TooLarge_Fails()
    {
        var huge = new byte[ImageValidator.MaxBytes + 1];
        TestImages.Png.CopyTo(huge, 0);

        var result = await _sut.CreateAsync("Кадр", huge, null, null);

        Assert.False(result.Success);
        Assert.Contains("5 МБ", result.Error);
    }

    [Fact]
    public async Task CreateAsync_ImageExactlyMaxSize_Succeeds()
    {
        // Arrange: рівно 5 МБ — ще дозволено
        var image = new byte[ImageValidator.MaxBytes];
        TestImages.Png.CopyTo(image, 0);

        // Act
        var result = await _sut.CreateAsync("Кадр", image, null, null);

        // Assert
        Assert.True(result.Success);
        Assert.Equal(ImageValidator.MaxBytes, (await _db.Context.Snapshots.SingleAsync()).ImageData.Length);
    }

    [Theory]
    [InlineData(2)]  // нижня межа
    [InlineData(80)] // верхня межа
    public async Task CreateAsync_TitleLengthOnBoundary_Succeeds(int length)
    {
        var result = await _sut.CreateAsync(new string('к', length), TestImages.Png, null, null);

        Assert.True(result.Success);
        Assert.Equal(length, (await _db.Context.Snapshots.SingleAsync()).Title.Length);
    }

    [Fact]
    public async Task CreateAsync_TitleOneOverMax_Fails()
    {
        var result = await _sut.CreateAsync(new string('к', 81), TestImages.Png, null, null);

        Assert.False(result.Success);
        Assert.Equal(nameof(Snapshot.Title), result.Field);
        Assert.Empty(_db.Context.Snapshots);
    }

    [Fact]
    public async Task UpdateAsync_TitleOneOverMax_FailsAndKeepsOldTitle()
    {
        // Arrange
        var created = await _sut.CreateAsync("Старий", TestImages.Png, null, null);

        // Act
        var result = await _sut.UpdateAsync(created.Id!.Value, new string('к', 81), null, null);

        // Assert
        Assert.False(result.Success);
        Assert.Equal("Старий", (await _db.Context.Snapshots.AsNoTracking().SingleAsync()).Title);
    }

    [Theory]
    [InlineData("")]
    [InlineData("x")]
    [InlineData("   ")]
    public async Task CreateAsync_InvalidTitle_Fails(string title)
    {
        var result = await _sut.CreateAsync(title, TestImages.Png, null, null);

        Assert.False(result.Success);
        Assert.Equal(nameof(Snapshot.Title), result.Field);
    }

    [Fact]
    public async Task CreateAsync_UnknownFilter_Fails()
    {
        var result = await _sut.CreateAsync("Кадр", TestImages.Png, 999, null);

        Assert.False(result.Success);
        Assert.Equal(nameof(Snapshot.FilterPresetId), result.Field);
    }

    [Fact]
    public async Task GetAllAsync_NewestFirst_WithoutImageData_FilteredByFilter()
    {
        // Arrange
        _db.AddSnapshot("Старий", _gray.Id, Now.AddDays(-1));
        _db.AddSnapshot("Новий", _gray.Id, Now);
        _db.AddSnapshot("Без фільтра", null, Now);

        // Act
        var result = await _sut.GetAllAsync(_gray.Id);

        // Assert
        Assert.Equal(new[] { "Новий", "Старий" }, result.Select(s => s.Title));
        Assert.All(result, s => Assert.Empty(s.ImageData)); // список не тягне зображення
        Assert.All(result, s => Assert.Equal("Ч/б", s.Filter!.Name));
    }

    [Fact]
    public async Task GetImageAsync_ReturnsBytesAndType()
    {
        var s = _db.AddSnapshot("Кадр");

        var image = await _sut.GetImageAsync(s.Id);

        Assert.NotNull(image);
        Assert.Equal(TestImages.Png, image!.Value.Data);
        Assert.Equal("image/png", image.Value.ContentType);
    }

    [Fact]
    public async Task GetImageAsync_NotExisting_ReturnsNull()
    {
        Assert.Null(await _sut.GetImageAsync(404));
    }

    [Fact]
    public async Task UpdateAsync_ChangesTitleFilterNotes()
    {
        var s = _db.AddSnapshot("Кадр");

        var result = await _sut.UpdateAsync(s.Id, "Новий заголовок", _gray.Id, "оновлено");

        Assert.True(result.Success);
        _db.Context.ChangeTracker.Clear();
        var saved = await _db.Context.Snapshots.FindAsync(s.Id);
        Assert.Equal("Новий заголовок", saved!.Title);
        Assert.Equal(_gray.Id, saved.FilterPresetId);
        Assert.Equal("оновлено", saved.Notes);
        Assert.Equal(TestImages.Png, saved.ImageData); // зображення не змінюється
    }

    [Fact]
    public async Task UpdateAsync_NotExisting_ReturnsNotFound()
    {
        Assert.True((await _sut.UpdateAsync(1, "Назва", null, null)).IsNotFound);
    }

    [Fact]
    public async Task DeleteAsync_RemovesSnapshot()
    {
        var s = _db.AddSnapshot("Кадр");

        Assert.True((await _sut.DeleteAsync(s.Id)).Success);
        Assert.Empty(_db.Context.Snapshots);
    }

    [Fact]
    public async Task GetDashboardAsync_CountsAndUsageSortedByPopularity()
    {
        // Arrange
        var blur = _db.AddFilter("Розмиття", FilterType.Blur, 40);
        _db.AddBinding(PinchFinger.Index, _gray.Id);
        _db.AddSnapshot("1", blur.Id);
        _db.AddSnapshot("2", blur.Id);
        _db.AddSnapshot("3", _gray.Id);
        _db.AddSnapshot("4");

        // Act
        var dashboard = await _sut.GetDashboardAsync();

        // Assert
        Assert.Equal(2, dashboard.FiltersCount);
        Assert.Equal(1, dashboard.BindingsCount);
        Assert.Equal(4, dashboard.SnapshotsCount);
        Assert.Equal("Розмиття", dashboard.FilterUsage[0].Name);
        Assert.Equal(2, dashboard.FilterUsage[0].SnapshotsCount);
        Assert.Equal("blur(8px)", dashboard.FilterUsage[0].Css);
        Assert.Equal(4, dashboard.RecentSnapshots.Count);
    }
}
