using HandTracker.UiTests.Infrastructure;
using OpenQA.Selenium;

namespace HandTracker.UiTests;

/// <summary>
/// Комплексні сценарії: кілька сторінок і сутностей в одному користувацькому шляху.
/// Кожен тест створює власні дані (унікальні назви) і повертає змінені спільні дані назад.
/// </summary>
public class ComplexScenarioUiTests : UiTestBase
{
    // Справжній PNG 1×1 — сервер перевіряє сигнатуру файлу.
    private static readonly byte[] TinyPng = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==");

    public ComplexScenarioUiTests(AppServerFixture app) : base(app) { }

    private void RebindPinky(string filterName)
    {
        Open("/Bindings");
        ClickInRow("bindings-table", "data-finger", "Pinky", "Змінити");
        SelectByText("FilterPresetId", filterName);
        SubmitAndWaitForSuccess();
    }

    private string UploadSnapshot(string title, string? filterName)
    {
        var file = Path.Combine(Path.GetTempPath(), $"handtracker-{Guid.NewGuid():N}.png");
        File.WriteAllBytes(file, TinyPng);
        try
        {
            Open("/Snapshots");
            Click("upload-snapshot");
            Fill("Title", title);
            Find(By.Id("Image")).SendKeys(file);
            if (filterName is not null) SelectByText("FilterPresetId", filterName);
            Fill("Notes", "завантажено тестом");
            SubmitAndWaitForSuccess();
            return Driver.Url; // редирект на сторінку деталей
        }
        finally
        {
            File.Delete(file);
        }
    }

    private int Stat(string id)
    {
        Open("/");
        return int.Parse(Find(By.Id(id)).Text);
    }

    /// <summary>Новий фільтр → прив'язка до жесту → застосування в студії → знімок → галерея.</summary>
    [Fact]
    public void NewFilter_BoundToGesture_AppliedInStudio_SnapshotSavedWithIt()
    {
        // Arrange: власний фільтр і прив'язка мізинця до нього
        var filterName = Unique("Сепія");
        var title = Unique("Кадр");
        CreateFilter(filterName, "Сепія", "100");
        RebindPinky(filterName);
        Assert.Contains(filterName, Find(By.CssSelector("#bindings-table tr[data-finger='Pinky']")).Text);

        try
        {
            // Act 1: щипок мізинцем вмикає новий фільтр
            Open("/Studio");
            Assert.NotNull(Find(By.CssSelector($".filter-chip[data-name='{filterName}']")));
            Demo("demo-pinch-pinky");
            Wait.Until(_ => Find(By.Id("active-filter")).Text == filterName);
            Assert.Equal("sepia(1)", Find(By.Id("active-css")).Text);

            // Act 2: рамка двома руками — фільтр змінює колір центру кадру
            var before = CenterPixel();
            Demo("demo-frame");
            Wait.Until(_ => !CenterPixel().SequenceEqual(before));
            Assert.Equal("активна", Find(By.Id("frame-status")).Text);

            // Act 3: знімок
            Fill("snapshot-title", title);
            Click("snapshot-btn");
            Find(By.Id("saved-snapshot-link")).Click();

            // Assert: знімок з цим фільтром, видно в галереї при фільтрації
            Assert.Equal(title, Find(By.Id("snapshot-title")).Text);
            Assert.Equal(filterName, Find(By.Id("snapshot-filter")).Text);
            Assert.True((bool)Js.ExecuteScript("return document.getElementById('snapshot-image').naturalWidth === 640;"));

            Open("/Snapshots");
            SelectByText("filter-select", filterName);
            Wait.Until(d => d.Url.Contains("filterId="));
            var cards = Driver.FindElements(By.CssSelector(".snapshot-card"));
            Assert.Single(cards);
            Assert.Equal(title, cards[0].GetAttribute("data-title"));
        }
        finally
        {
            RebindPinky("Ретро"); // повертаємо початкову прив'язку для інших тестів
        }
    }

    /// <summary>Завантаження файлу → редагування → фільтрація в галереї → видалення.</summary>
    [Fact]
    public void UploadedSnapshot_Edited_FilteredInGallery_ThenDeleted()
    {
        // Arrange
        var title = Unique("Фото");
        var newTitle = Unique("Оновлене");
        var snapshotsBefore = Stat("stat-snapshots");

        // Act 1: завантаження без фільтра
        UploadSnapshot(title, null);
        Assert.Equal(title, Find(By.Id("snapshot-title")).Text);
        Assert.Equal("без фільтра", Find(By.Id("snapshot-filter")).Text);
        Assert.Equal("завантажено тестом", Find(By.Id("snapshot-notes")).Text);

        // Act 2: редагування — нова назва й фільтр «Негатив»
        Driver.FindElement(By.LinkText("Змінити")).Click();
        Fill("Title", newTitle);
        SelectByText("FilterPresetId", "Негатив");
        SubmitAndWaitForSuccess();
        Assert.Equal(newTitle, Find(By.Id("snapshot-title")).Text);
        Assert.Equal("Негатив", Find(By.Id("snapshot-filter")).Text);

        // Act 3: фільтрація галереї
        Open("/Snapshots");
        SelectByText("filter-select", "Негатив");
        Wait.Until(d => d.Url.Contains("filterId="));
        Assert.Contains(Driver.FindElements(By.CssSelector(".snapshot-card")), c => c.GetAttribute("data-title") == newTitle);
        SelectByText("filter-select", "Розмиття");
        Wait.Until(_ => Driver.FindElements(By.CssSelector($".snapshot-card[data-title='{newTitle}']")).Count == 0);
        Assert.Equal(snapshotsBefore + 1, Stat("stat-snapshots"));

        // Act 4: видалення
        Open("/Snapshots");
        Find(By.CssSelector($".snapshot-card[data-title='{newTitle}'] a")).Click();
        Driver.FindElement(By.LinkText("Видалити")).Click();
        Click("confirm-delete");

        // Assert
        Assert.Equal("Знімок видалено", FlashMessage());
        Assert.Empty(Driver.FindElements(By.CssSelector($".snapshot-card[data-title='{newTitle}']")));
        Assert.Equal(snapshotsBefore, Stat("stat-snapshots"));
    }

    /// <summary>Видалення фільтра, який використано у знімку: знімок лишається «без фільтра», статистика оновлюється.</summary>
    [Fact]
    public void DeletingFilterUsedBySnapshot_KeepsSnapshotWithoutFilter()
    {
        // Arrange: фільтр + знімок з ним
        var filterName = Unique("Тимчасовий");
        CreateFilter(filterName, "Яскравість", "30");
        var filtersBefore = Stat("stat-filters");
        var snapshotUrl = UploadSnapshot(Unique("З фільтром"), filterName);
        Assert.Equal(filterName, Find(By.Id("snapshot-filter")).Text);

        // На головній фільтр має 1 знімок
        Open("/");
        var usageRow = Find(By.XPath($"//table[@id='filter-usage-table']//tr[td/a[text()='{filterName}']]"));
        Assert.Equal("1", usageRow.FindElement(By.CssSelector("td:last-child")).Text);

        // Act: видалення фільтра (він не прив'язаний до жесту — дозволено)
        Open("/Filters");
        ClickInRow("filters-table", "data-name", filterName, "Видалити");
        Click("confirm-delete");

        // Assert
        Assert.Equal("Фільтр видалено", FlashMessage());
        Assert.Empty(Driver.FindElements(By.CssSelector($"#filters-table tr[data-name='{filterName}']")));
        Driver.Navigate().GoToUrl(snapshotUrl);
        Assert.Equal("без фільтра", Find(By.Id("snapshot-filter")).Text);
        Assert.Equal(filtersBefore - 1, Stat("stat-filters"));
        Assert.DoesNotContain(filterName, Find(By.Id("filter-usage-table")).Text);
    }

    /// <summary>Сеанс у студії: зміна фільтрів жестами, поява й зникнення рамки — canvas відповідає стану.</summary>
    [Fact]
    public void StudioSession_SwitchFiltersAndFrame_CanvasFollowsState()
    {
        // Arrange: демо-сцена кольорова, центр — червоне коло (#ff4d4f)
        Open("/Studio");
        Assert.False(CenterIsGray());

        // Act 1: ч/б + рамка → центр сірий
        Demo("demo-pinch-index");
        Demo("demo-frame");
        Wait.Until(_ => CenterIsGray());
        Screenshot("studio-grayscale-frame");

        // Act 2: руки зникли → рамки немає, кадр знову кольоровий, фільтр лишається обраним
        Demo("demo-clear");
        Assert.Equal("немає", Find(By.Id("frame-status")).Text);
        Assert.Equal("0", Find(By.Id("hands-count")).Text);
        Wait.Until(_ => !CenterIsGray());
        Assert.Equal("Чорно-білий", Find(By.Id("active-filter")).Text);

        // Act 3: щипок безіменним → «Негатив», рамка → червоний центр стає блакитним
        Demo("demo-pinch-ring");
        Wait.Until(_ => Find(By.Id("active-filter")).Text == "Негатив");
        Demo("demo-frame");
        Wait.Until(_ => { var p = CenterPixel(); return p[0] < 60 && p[1] > 120 && p[2] > 120; });

        // Act 4: вибір фільтра чипом без жесту
        var chip = Find(By.CssSelector(".filter-chip[data-name='Ретро']"));
        Js.ExecuteScript("arguments[0].scrollIntoView({block:'center', behavior:'instant'});", chip);
        chip.Click();

        // Assert
        Assert.Equal("Ретро", Find(By.Id("active-filter")).Text);
        Assert.Equal("sepia(0.9)", Find(By.Id("active-css")).Text);
        Wait.Until(_ => { var p = CenterPixel(); return p[0] > p[2]; }); // сепія: теплий відтінок
        Screenshot("studio-sepia-frame");
    }
}
