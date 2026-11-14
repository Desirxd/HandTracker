using HandTracker.UnitTests.Helpers;
using HandTracker.Web.Controllers;
using HandTracker.Web.Models;
using HandTracker.Web.Models.ViewModels;
using HandTracker.Web.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Moq;

namespace HandTracker.UnitTests.Controllers;

internal static class ControllerExtensions
{
    public static T WithTempData<T>(this T controller) where T : Controller
    {
        controller.TempData = new TempDataDictionary(new DefaultHttpContext(), Mock.Of<ITempDataProvider>());
        return controller;
    }
}

public class FiltersControllerTests
{
    private readonly Mock<IFilterService> _service = new();
    private readonly FiltersController _sut;

    public FiltersControllerTests() => _sut = new FiltersController(_service.Object).WithTempData();

    [Fact]
    public async Task Index_ReturnsViewWithFilters()
    {
        // Arrange
        var filters = new List<FilterPreset> { new() { Id = 1, Name = "Ч/б" } };
        _service.Setup(s => s.GetAllAsync()).ReturnsAsync(filters);

        // Act
        var result = await _sut.Index();

        // Assert
        Assert.Same(filters, Assert.IsType<ViewResult>(result).Model);
    }

    [Fact]
    public async Task Details_NotExisting_ReturnsNotFound()
    {
        _service.Setup(s => s.GetByIdAsync(7)).ReturnsAsync((FilterPreset?)null);

        Assert.IsType<NotFoundResult>(await _sut.Details(7));
    }

    [Fact]
    public async Task Create_InvalidModel_ReturnsViewWithoutCallingService()
    {
        // Arrange
        var filter = new FilterPreset();
        _sut.ModelState.AddModelError(nameof(FilterPreset.Name), "Вкажіть назву фільтра");

        // Act
        var result = await _sut.Create(filter);

        // Assert
        Assert.Same(filter, Assert.IsType<ViewResult>(result).Model);
        _service.Verify(s => s.CreateAsync(It.IsAny<FilterPreset>()), Times.Never);
    }

    [Fact]
    public async Task Create_Valid_RedirectsWithSuccessMessage()
    {
        var filter = new FilterPreset { Name = "Ретро", Intensity = 80 };
        _service.Setup(s => s.CreateAsync(filter)).ReturnsAsync(ServiceResult.Ok(3));

        var result = await _sut.Create(filter);

        Assert.Equal("Index", Assert.IsType<RedirectToActionResult>(result).ActionName);
        Assert.Contains("Ретро", (string)_sut.TempData["Success"]!);
        _service.Verify(s => s.CreateAsync(filter), Times.Once);
    }

    [Fact]
    public async Task Create_DuplicateName_AddsErrorToNameField()
    {
        var filter = new FilterPreset { Name = "Ретро" };
        _service.Setup(s => s.CreateAsync(filter))
            .ReturnsAsync(ServiceResult.Fail(nameof(FilterPreset.Name), "Фільтр з такою назвою вже існує"));

        var result = await _sut.Create(filter);

        Assert.IsType<ViewResult>(result);
        Assert.Equal("Фільтр з такою назвою вже існує", _sut.ModelState[nameof(FilterPreset.Name)]!.Errors.Single().ErrorMessage);
    }

    [Fact]
    public async Task Edit_IdMismatch_ReturnsBadRequest()
    {
        Assert.IsType<BadRequestResult>(await _sut.Edit(1, new FilterPreset { Id = 2 }));
    }

    [Fact]
    public async Task Edit_NotFoundFromService_ReturnsNotFound()
    {
        var filter = new FilterPreset { Id = 4, Name = "X1" };
        _service.Setup(s => s.UpdateAsync(filter)).ReturnsAsync(ServiceResult.NotFound("Фільтр"));

        Assert.IsType<NotFoundResult>(await _sut.Edit(4, filter));
    }

    [Fact]
    public async Task DeleteConfirmed_BoundFilter_ShowsDeleteViewWithError()
    {
        // Arrange
        _service.Setup(s => s.DeleteAsync(1)).ReturnsAsync(ServiceResult.Fail("", "Фільтр прив'язаний до жесту"));
        _service.Setup(s => s.GetByIdAsync(1)).ReturnsAsync(new FilterPreset { Id = 1, Name = "Ч/б" });

        // Act
        var result = await _sut.DeleteConfirmed(1);

        // Assert
        Assert.Equal("Delete", Assert.IsType<ViewResult>(result).ViewName);
        Assert.False(_sut.ModelState.IsValid);
    }

    [Fact]
    public async Task DeleteConfirmed_NotFound_ReturnsNotFound()
    {
        _service.Setup(s => s.DeleteAsync(9)).ReturnsAsync(ServiceResult.NotFound("Фільтр"));

        Assert.IsType<NotFoundResult>(await _sut.DeleteConfirmed(9));
    }
}

public class BindingsControllerTests
{
    private readonly Mock<IBindingService> _bindings = new();
    private readonly Mock<IFilterService> _filters = new();
    private readonly BindingsController _sut;

    public BindingsControllerTests()
    {
        _filters.Setup(f => f.GetAllAsync()).ReturnsAsync(new List<FilterPreset> { new() { Id = 1, Name = "Ч/б" } });
        _sut = new BindingsController(_bindings.Object, _filters.Object).WithTempData();
    }

    [Fact]
    public async Task Create_Get_FillsFilterSelectList()
    {
        await _sut.Create();

        var list = Assert.IsType<SelectList>(_sut.ViewData["Filters"]);
        Assert.Contains(list, i => i.Text == "Ч/б");
    }

    [Fact]
    public async Task Create_FingerTaken_ReturnsViewWithError()
    {
        var binding = new GestureBinding { Finger = PinchFinger.Index, FilterPresetId = 1 };
        _bindings.Setup(b => b.CreateAsync(binding))
            .ReturnsAsync(ServiceResult.Fail(nameof(GestureBinding.Finger), "Цей жест уже прив'язано до іншого фільтра"));

        var result = await _sut.Create(binding);

        Assert.IsType<ViewResult>(result);
        Assert.True(_sut.ModelState.ContainsKey(nameof(GestureBinding.Finger)));
        Assert.NotNull(_sut.ViewData["Filters"]);
    }

    [Fact]
    public async Task Create_Valid_Redirects()
    {
        var binding = new GestureBinding { Finger = PinchFinger.Ring, FilterPresetId = 1 };
        _bindings.Setup(b => b.CreateAsync(binding)).ReturnsAsync(ServiceResult.Ok(5));

        Assert.IsType<RedirectToActionResult>(await _sut.Create(binding));
    }

    [Fact]
    public async Task Edit_Get_NotExisting_ReturnsNotFound()
    {
        _bindings.Setup(b => b.GetByIdAsync(3)).ReturnsAsync((GestureBinding?)null);

        Assert.IsType<NotFoundResult>(await _sut.Edit(3));
    }
}

public class SnapshotsControllerTests
{
    private readonly Mock<ISnapshotService> _snapshots = new();
    private readonly Mock<IFilterService> _filters = new();
    private readonly SnapshotsController _sut;

    public SnapshotsControllerTests()
    {
        _filters.Setup(f => f.GetAllAsync()).ReturnsAsync(new List<FilterPreset>());
        _sut = new SnapshotsController(_snapshots.Object, _filters.Object).WithTempData();
    }

    [Fact]
    public async Task Index_PassesFilterToService()
    {
        _snapshots.Setup(s => s.GetAllAsync(2)).ReturnsAsync(new List<Snapshot>());

        await _sut.Index(2);

        _snapshots.Verify(s => s.GetAllAsync(2), Times.Once);
    }

    [Fact]
    public async Task Image_Existing_ReturnsFileWithContentType()
    {
        _snapshots.Setup(s => s.GetImageAsync(1)).ReturnsAsync((TestImages.Png, "image/png"));

        var file = Assert.IsType<FileContentResult>(await _sut.Image(1));

        Assert.Equal("image/png", file.ContentType);
        Assert.Equal(TestImages.Png, file.FileContents);
    }

    [Fact]
    public async Task Image_NotExisting_ReturnsNotFound()
    {
        _snapshots.Setup(s => s.GetImageAsync(1)).ReturnsAsync(((byte[], string)?)null);

        Assert.IsType<NotFoundResult>(await _sut.Image(1));
    }

    [Fact]
    public async Task Create_UploadedFile_PassesBytesToServiceAndRedirectsToDetails()
    {
        // Arrange
        var file = new FormFile(new MemoryStream(TestImages.Jpeg), 0, TestImages.Jpeg.Length, "Image", "photo.jpg");
        var model = new SnapshotUploadViewModel { Title = "Фото", Image = file, FilterPresetId = 1 };
        _snapshots.Setup(s => s.CreateAsync("Фото", It.Is<byte[]>(b => b.SequenceEqual(TestImages.Jpeg)), 1, null))
            .ReturnsAsync(ServiceResult.Ok(10));

        // Act
        var result = await _sut.Create(model);

        // Assert
        var redirect = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal("Details", redirect.ActionName);
        Assert.Equal(10, redirect.RouteValues!["id"]);
    }

    [Fact]
    public async Task Create_NoFile_ServiceErrorShownOnImageField()
    {
        var model = new SnapshotUploadViewModel { Title = "Фото" };
        _snapshots.Setup(s => s.CreateAsync("Фото", null, null, null))
            .ReturnsAsync(ServiceResult.Fail("Image", "Оберіть зображення"));

        var result = await _sut.Create(model);

        Assert.IsType<ViewResult>(result);
        Assert.Equal("Оберіть зображення", _sut.ModelState["Image"]!.Errors.Single().ErrorMessage);
    }

    [Fact]
    public async Task DeleteConfirmed_Success_RedirectsToIndex()
    {
        _snapshots.Setup(s => s.DeleteAsync(1)).ReturnsAsync(ServiceResult.Ok(1));

        Assert.Equal("Index", Assert.IsType<RedirectToActionResult>(await _sut.DeleteConfirmed(1)).ActionName);
    }
}

public class HomeAndStudioControllerTests
{
    [Fact]
    public async Task Home_Index_ReturnsDashboard()
    {
        var dashboard = new DashboardViewModel { SnapshotsCount = 3 };
        var snapshots = new Mock<ISnapshotService>();
        snapshots.Setup(s => s.GetDashboardAsync()).ReturnsAsync(dashboard);

        var result = await new HomeController(snapshots.Object).Index();

        Assert.Same(dashboard, Assert.IsType<ViewResult>(result).Model);
    }

    [Fact]
    public async Task Studio_Index_ContainsFiltersAndBindings()
    {
        // Arrange
        var filters = new Mock<IFilterService>();
        filters.Setup(f => f.GetAllAsync()).ReturnsAsync(new List<FilterPreset> { new() { Id = 1, Name = "Ч/б" } });
        var bindings = new Mock<IBindingService>();
        bindings.Setup(b => b.GetAllAsync()).ReturnsAsync(new List<GestureBinding> { new() { Finger = PinchFinger.Index, FilterPresetId = 1 } });

        // Act
        var result = await new StudioController(filters.Object, bindings.Object).Index();

        // Assert
        var model = Assert.IsType<StudioViewModel>(Assert.IsType<ViewResult>(result).Model);
        Assert.Single(model.Filters);
        Assert.Single(model.Bindings);
    }
}
