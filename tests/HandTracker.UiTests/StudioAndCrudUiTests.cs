using HandTracker.UiTests.Infrastructure;
using OpenQA.Selenium;

namespace HandTracker.UiTests;

public class NavigationUiTests : UiTestBase
{
    public NavigationUiTests(AppServerFixture app) : base(app) { }

    [Theory]
    [InlineData("nav-studio", "Студія")]
    [InlineData("nav-filters", "Фільтри")]
    [InlineData("nav-bindings", "Жести → фільтри")]
    [InlineData("nav-snapshots", "Знімки")]
    public void NavMenu_OpensSection(string linkId, string heading)
    {
        Open("/");
        Click(linkId);
        Assert.Equal(heading, Heading());
    }

    [Theory]
    [InlineData("/Filters/Details/99999")]
    [InlineData("/Snapshots/Details/99999")]
    [InlineData("/no-such-page")]
    public void NotExisting_Shows404(string path)
    {
        Open(path);
        Assert.Equal("404", Heading());
    }
}

public class FilterUiTests : UiTestBase
{
    public FilterUiTests(AppServerFixture app) : base(app) { }

    private void FillFilter(string name, string intensity)
    {
        Open("/Filters/Create");
        Fill("Name", name);
        SelectByText("Type", "Розмиття");
        Fill("Intensity", intensity);
    }

    [Fact]
    public void Create_Valid_AppearsInList()
    {
        var name = Unique("Фільтр");
        FillFilter(name, "50");
        Click("submit-btn");

        Assert.Contains(name, FlashMessage());
        Assert.Contains("Розмиття", Find(By.CssSelector($"#filters-table tr[data-name='{name}']")).Text);
    }

    [Fact]
    public void Create_EmptyName_ShowsValidationError()
    {
        FillFilter("", "50");
        Click("submit-btn");
        Assert.Equal("Вкажіть назву фільтра", ValidationMessage("Name"));
    }

    [Theory]
    [InlineData("0")]
    [InlineData("150")]
    public void Create_IntensityOutOfRange_ShowsValidationError(string intensity)
    {
        FillFilter(Unique("Фільтр"), intensity);
        Click("submit-btn");
        Assert.Equal("Інтенсивність має бути від 1 до 100", ValidationMessage("Intensity"));
    }

    [Fact]
    public void Create_DuplicateName_ShowsServerError()
    {
        FillFilter("РЕТРО", "50");
        Click("submit-btn");
        Assert.Equal("Фільтр з такою назвою вже існує", ValidationMessage("Name"));
    }

    [Fact]
    public void Delete_BoundFilter_ShowsError()
    {
        Open("/Filters");
        Find(By.CssSelector("#filters-table tr[data-name='Чорно-білий']")).FindElement(By.LinkText("Видалити")).Click();
        Click("confirm-delete");
        Assert.Contains("прив'язаний до жесту", Find(By.Id("delete-error")).Text);
    }
}

public class BindingUiTests : UiTestBase
{
    public BindingUiTests(AppServerFixture app) : base(app) { }

    [Fact]
    public void Create_FingerAlreadyBound_ShowsServerError()
    {
        Open("/Bindings/Create");
        SelectByText("Finger", "Великий + вказівний");
        SelectByText("FilterPresetId", "Контраст");
        Click("submit-btn");
        Assert.Equal("Цей жест уже прив'язано до іншого фільтра", ValidationMessage("Finger"));
    }

    [Fact]
    public void Create_WithoutFilter_ShowsValidationError()
    {
        Open("/Bindings/Create");
        SelectByText("Finger", "Великий + мізинець");
        Click("submit-btn");
        Assert.Equal("Оберіть фільтр", ValidationMessage("FilterPresetId"));
    }
}

/// <summary>Студія: демо-режим надсилає синтетичні руки (21 точка) — весь ланцюжок UI → API → аналізатор → canvas.</summary>
public class StudioUiTests : UiTestBase
{
    public StudioUiTests(AppServerFixture app) : base(app) { }

    private IJavaScriptExecutor Js => (IJavaScriptExecutor)Driver;

    private void Demo(string id)
    {
        var button = Find(By.Id(id));
        // behavior:'instant' — Bootstrap вмикає плавну прокрутку, і клік інакше потрапляє в рухому сторінку
        Js.ExecuteScript("arguments[0].scrollIntoView({block:'center', behavior:'instant'});", button);
        button.Click();
        Wait.Until(_ => button.Enabled);
    }

    /// <summary>Чи сірий піксель у центрі canvas (r ≈ g ≈ b).</summary>
    private bool CenterIsGray() => (bool)Js.ExecuteScript(
        "const d = document.getElementById('stage').getContext('2d').getImageData(320, 240, 1, 1).data;" +
        "return Math.abs(d[0]-d[1]) < 6 && Math.abs(d[1]-d[2]) < 6;");

    [Fact]
    public void TwoLHands_ActivateFrame_OneHandDoesNot()
    {
        Open("/Studio");

        Demo("demo-one-l");
        Assert.Equal("немає", Find(By.Id("frame-status")).Text);

        Demo("demo-frame");
        Assert.Equal("активна", Find(By.Id("frame-status")).Text);
        Assert.Equal("2", Find(By.Id("hands-count")).Text);
    }

    [Theory]
    [InlineData("demo-pinch-index", "Чорно-білий")]
    [InlineData("demo-pinch-middle", "Розмиття")]
    [InlineData("demo-pinch-ring", "Негатив")]
    [InlineData("demo-pinch-pinky", "Ретро")]
    public void Pinch_SelectsBoundFilter(string demoId, string filterName)
    {
        Open("/Studio");
        Demo(demoId);
        Assert.Equal(filterName, Find(By.Id("active-filter")).Text);
    }

    [Fact]
    public void PinchThenFrame_AppliesGrayscaleInsideFrame()
    {
        Open("/Studio");
        Assert.False(CenterIsGray()); // демо-сцена кольорова

        Demo("demo-pinch-index");     // ч/б
        Demo("demo-frame");

        Wait.Until(_ => CenterIsGray());
        Screenshot("studio-grayscale-frame");
    }

    [Fact]
    public void ClearHands_RemovesFrame_FilterNotApplied()
    {
        Open("/Studio");
        Demo("demo-pinch-index");
        Demo("demo-frame");
        Demo("demo-clear");

        Assert.Equal("немає", Find(By.Id("frame-status")).Text);
        Wait.Until(_ => !CenterIsGray());
    }

    [Fact]
    public void Snapshot_SavedAndShownInGallery()
    {
        Open("/Studio");
        Demo("demo-pinch-index");
        Demo("demo-frame");
        var title = Unique("Знімок");
        Fill("snapshot-title", title);

        Click("snapshot-btn");
        Find(By.Id("saved-snapshot-link")).Click();

        Assert.Equal(title, Find(By.Id("snapshot-title")).Text);
        Assert.Equal("Чорно-білий", Find(By.Id("snapshot-filter")).Text);
        Assert.True((bool)Js.ExecuteScript("return document.getElementById('snapshot-image').naturalWidth === 640;"));
    }

    [Fact]
    public void AnalyzeApi_ThreeHands_ReturnsBadRequest()
    {
        Open("/Studio");
        var status = Js.ExecuteScript(
            "const h = window.studio.syntheticHand({pattern:'11000'});" +
            "return fetch('/api/studio/analyze',{method:'POST',headers:{'Content-Type':'application/json'}," +
            "body:JSON.stringify({hands:[{landmarks:h},{landmarks:h},{landmarks:h}]})}).then(r=>r.status);");
        Assert.Equal(400L, status);
    }
}
