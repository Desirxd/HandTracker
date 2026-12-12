using HandTracker.UiTests.Infrastructure;
using OpenQA.Selenium;

namespace HandTracker.UiTests;

// Базові сценарії: одна функція застосунку, позитивні й негативні перевірки.

public class NavigationUiTests : UiTestBase
{
    public NavigationUiTests(AppServerFixture app) : base(app) { }

    [Fact]
    public void NavMenu_AllSectionsReachable_AndHomeShowsStats()
    {
        // Arrange
        var sections = new (string LinkId, string Heading, string Path)[]
        {
            ("nav-studio", "Студія", "/Studio"),
            ("nav-filters", "Фільтри", "/Filters"),
            ("nav-bindings", "Жести → фільтри", "/Bindings"),
            ("nav-snapshots", "Знімки", "/Snapshots"),
        };
        Open("/");

        // Act + Assert: кожен пункт меню відкриває свій розділ
        foreach (var (linkId, heading, path) in sections)
        {
            Click(linkId);
            Wait.Until(d => d.Url.EndsWith(path, StringComparison.OrdinalIgnoreCase));
            Assert.Equal(heading, Heading());
        }

        // Повернення на головну: статистика з початковими даними
        Click("nav-home");
        Assert.True(int.Parse(Find(By.Id("stat-filters")).Text) >= 6);
        Assert.True(int.Parse(Find(By.Id("stat-bindings")).Text) >= 4);
        Assert.True(Find(By.Id("open-studio")).Displayed);
    }

    [Theory]
    [InlineData("/Filters/Details/99999")]
    [InlineData("/Snapshots/Edit/99999")]
    [InlineData("/no-such-page")]
    public void NotExistingPage_Shows404_WithWayBack(string path)
    {
        // Act
        Open(path);

        // Assert: власна сторінка помилки, меню працює далі
        Assert.Equal("404", Heading());
        Click("nav-filters");
        Assert.Equal("Фільтри", Heading());
    }
}

public class FilterUiTests : UiTestBase
{
    public FilterUiTests(AppServerFixture app) : base(app) { }

    [Fact]
    public void Create_Valid_AppearsInListAndDetails()
    {
        // Arrange
        var name = Unique("Фільтр");

        // Act
        CreateFilter(name, "Розмиття", "50");

        // Assert: повідомлення, рядок у таблиці, сторінка деталей з CSS
        Assert.Contains(name, FlashMessage());
        var row = Find(By.CssSelector($"#filters-table tr[data-name='{name}']"));
        Assert.Contains("Розмиття", row.Text);
        Assert.Contains("50%", row.Text);

        ClickInRow("filters-table", "data-name", name, name);
        Assert.Equal(name, Find(By.Id("filter-name")).Text);
        Assert.Equal("blur(10px)", Find(By.Id("filter-css")).Text);
    }

    [Fact]
    public void Create_InvalidInput_ShowsErrors_ThenBoundaryValueAccepted()
    {
        // Arrange
        var name = Unique("Межа");
        Open("/Filters/Create");
        SelectByText("Type", "Розмиття");

        // Act 1: порожня назва та інтенсивність 0 (на 1 нижче межі)
        Fill("Name", "");
        Fill("Intensity", "0");
        Click("submit-btn");

        // Assert 1
        Assert.Equal("Вкажіть назву фільтра", ValidationMessage("Name"));
        Assert.Equal("Інтенсивність має бути від 1 до 100", ValidationMessage("Intensity"));
        Assert.EndsWith("/Filters/Create", Driver.Url);

        // Act 2: 101 — на 1 вище межі
        Fill("Name", name);
        Fill("Intensity", "101");
        Click("submit-btn");
        Assert.Equal("Інтенсивність має бути від 1 до 100", ValidationMessage("Intensity"));

        // Act 3: рівно 100 — верхня межа приймається
        Fill("Intensity", "100");
        SubmitAndWaitForSuccess();

        // Assert 3
        Assert.Contains("100%", Find(By.CssSelector($"#filters-table tr[data-name='{name}']")).Text);
    }

    [Fact]
    public void Create_DuplicateNameIgnoringCase_ShowsServerError_NotSaved()
    {
        // Arrange: «Ретро» вже є в початкових даних
        Open("/Filters/Create");
        Fill("Name", "РЕТРО");
        SelectByText("Type", "Сепія");
        Fill("Intensity", "50");

        // Act
        Click("submit-btn");

        // Assert: серверна валідація, введені дані збережено у формі, дубля немає
        Assert.Equal("Фільтр з такою назвою вже існує", ValidationMessage("Name"));
        Assert.Equal("РЕТРО", Find(By.Id("Name")).GetAttribute("value"));
        Open("/Filters");
        Assert.Single(Driver.FindElements(By.CssSelector("#filters-table tbody tr")),
            r => string.Equals(r.GetAttribute("data-name"), "ретро", StringComparison.CurrentCultureIgnoreCase));
    }

    [Fact]
    public void Delete_BoundFilter_ShowsError_FilterStays()
    {
        // Arrange
        Open("/Filters");
        ClickInRow("filters-table", "data-name", "Чорно-білий", "Видалити");

        // Act
        Click("confirm-delete");

        // Assert
        Assert.Contains("прив'язаний до жесту", Find(By.Id("delete-error")).Text);
        Open("/Filters");
        Assert.Contains("Великий + вказівний", Find(By.CssSelector("#filters-table tr[data-name='Чорно-білий']")).Text);
    }
}

public class BindingUiTests : UiTestBase
{
    public BindingUiTests(AppServerFixture app) : base(app) { }

    [Fact]
    public void Create_InvalidBinding_ShowsErrors_NothingAdded()
    {
        // Arrange
        Open("/Bindings");
        var rowsBefore = Driver.FindElements(By.CssSelector("#bindings-table tbody tr")).Count;
        Click("create-binding");

        // Act 1: жест без фільтра — клієнтська валідація
        SelectByText("Finger", "Великий + мізинець");
        Click("submit-btn");
        Assert.Equal("Оберіть фільтр", ValidationMessage("FilterPresetId"));

        // Act 2: жест, який уже прив'язано, — серверна валідація
        SelectByText("Finger", "Великий + вказівний");
        SelectByText("FilterPresetId", "Контраст");
        Click("submit-btn");
        Assert.Equal("Цей жест уже прив'язано до іншого фільтра", ValidationMessage("Finger"));

        // Assert: кількість прив'язок не змінилась
        Open("/Bindings");
        Assert.Equal(rowsBefore, Driver.FindElements(By.CssSelector("#bindings-table tbody tr")).Count);
    }
}

/// <summary>Студія: демо-режим надсилає синтетичні руки (21 точка) — весь ланцюжок UI → API → аналізатор → canvas.</summary>
public class StudioUiTests : UiTestBase
{
    public StudioUiTests(AppServerFixture app) : base(app) { }

    [Fact]
    public void Frame_RequiresTwoLHands()
    {
        // Arrange
        Open("/Studio");
        Assert.Equal("немає", Find(By.Id("frame-status")).Text);

        // Act 1: лише одна рука в позі «L» — рамки немає
        Demo("demo-one-l");
        Assert.Equal("1", Find(By.Id("hands-count")).Text);
        Assert.Equal("немає", Find(By.Id("frame-status")).Text);

        // Act 2: дві руки — рамка активна
        Demo("demo-frame");

        // Assert
        Assert.Equal("2", Find(By.Id("hands-count")).Text);
        Assert.Equal("активна", Find(By.Id("frame-status")).Text);
        // Бейдж статусу видно: у нього непрозорий фон (білий текст на прозорому фоні не прочитати)
        Assert.NotEqual("rgba(0, 0, 0, 0)", Find(By.Id("frame-status")).GetCssValue("background-color"));
    }

    [Theory]
    [InlineData("demo-pinch-index", "великий + вказівний", "Чорно-білий", "grayscale(1)")]
    [InlineData("demo-pinch-middle", "великий + середній", "Розмиття", "blur(8px)")]
    [InlineData("demo-pinch-ring", "великий + безіменний", "Негатив", "invert(1)")]
    [InlineData("demo-pinch-pinky", "великий + мізинець", "Ретро", "sepia(0.9)")]
    public void Pinch_SelectsBoundFilter_AndHighlightsChip(string demoId, string pinchName, string filterName, string css)
    {
        // Arrange
        Open("/Studio");

        // Act
        Demo(demoId);

        // Assert: розпізнаний жест, назва, CSS і підсвічений чип саме цього фільтра
        Assert.Equal(pinchName, Find(By.Id("pinch-status")).Text);
        Wait.Until(_ => Find(By.Id("active-filter")).Text == filterName);
        Assert.Equal(css, Find(By.Id("active-css")).Text);
        var active = Driver.FindElements(By.CssSelector(".filter-chip.active"));
        Assert.Single(active);
        Assert.Equal(filterName, active[0].GetAttribute("data-name"));
    }

    [Theory]
    [InlineData(3, 21)] // забагато рук
    [InlineData(1, 20)] // неправильна кількість точок
    public void AnalyzeApi_InvalidInput_ReturnsBadRequest(int hands, int points)
    {
        // Arrange
        Open("/Studio");

        // Act: прямий запит до API з браузера
        var status = Js.ExecuteScript(
            "const [n, k] = arguments;" +
            "const h = window.studio.syntheticHand({pattern:'11000'}).slice(0, k);" +
            "return fetch('/api/studio/analyze',{method:'POST',headers:{'Content-Type':'application/json'}," +
            "body:JSON.stringify({hands:Array.from({length:n},()=>({landmarks:h}))})}).then(r=>r.status);", hands, points);

        // Assert
        Assert.Equal(400L, status);
    }
}
