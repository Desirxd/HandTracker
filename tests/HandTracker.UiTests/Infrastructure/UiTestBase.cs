using OpenQA.Selenium;
using OpenQA.Selenium.Chrome;
using OpenQA.Selenium.Support.UI;

namespace HandTracker.UiTests.Infrastructure;

/// <summary>Базовий клас: новий браузер Chrome на кожен тест + допоміжні методи.</summary>
[Collection(UiCollection.Name)]
public abstract class UiTestBase : IDisposable
{
    protected readonly IWebDriver Driver;
    protected readonly WebDriverWait Wait;
    protected readonly string BaseUrl;

    protected UiTestBase(AppServerFixture app)
    {
        BaseUrl = app.BaseUrl;

        var options = new ChromeOptions();
        if (Environment.GetEnvironmentVariable("HANDTRACKER_HEADLESS") != "false")
            options.AddArgument("--headless=new");
        options.AddArgument("--window-size=1400,1000");
        options.AddArgument("--lang=uk");
        // Фейкова камера: сторінка трекінгу не чекає дозволу і не потребує реального пристрою.
        options.AddArgument("--use-fake-ui-for-media-stream");
        options.AddArgument("--use-fake-device-for-media-stream");

        Driver = new ChromeDriver(options); // Selenium Manager сам підбирає chromedriver
        Wait = new WebDriverWait(Driver, TimeSpan.FromSeconds(10));
        // Після серверної валідації сторінка перезавантажується: елемент, знайдений до цього, стає «застарілим».
        Wait.IgnoreExceptionTypes(typeof(StaleElementReferenceException));
    }

    protected static string Unique(string prefix) => $"{prefix} {Guid.NewGuid().ToString("N")[..6]}";

    protected void Open(string path) => Driver.Navigate().GoToUrl(BaseUrl + path);

    protected IWebElement Find(By by) => Wait.Until(d => d.FindElement(by));

    protected void Fill(string id, string value)
    {
        var input = Find(By.Id(id));
        input.Clear();
        input.SendKeys(value);
        // Знімаємо фокус одразу: інакше валідація на blur спрацює під час кліку по кнопці,
        // повідомлення про помилку зсуне кнопку вниз і клік загубиться.
        input.SendKeys(Keys.Tab);
    }

    protected void Click(string id) => Find(By.Id(id)).Click();

    protected void SelectByText(string id, string text) => new SelectElement(Find(By.Id(id))).SelectByText(text);

    protected string Heading() => Find(By.TagName("h1")).Text;

    /// <summary>Текст помилки валідації для поля (клієнтської або серверної).</summary>
    protected string ValidationMessage(string field) =>
        Wait.Until(d =>
        {
            var text = d.FindElement(By.CssSelector($"span[data-valmsg-for='{field}']")).Text;
            return string.IsNullOrWhiteSpace(text) ? null : text;
        })!;

    protected string FlashMessage() => Find(By.Id("flash-success")).Text;

    /// <summary>Відправляє форму й чекає на успішний редирект (повідомлення про успіх).</summary>
    protected void SubmitAndWaitForSuccess()
    {
        Click("submit-btn");
        FlashMessage();
    }

    protected IJavaScriptExecutor Js => (IJavaScriptExecutor)Driver;

    /// <summary>Натискає кнопку демо-режиму студії й чекає, поки запит до API завершиться.</summary>
    protected void Demo(string id)
    {
        var button = Find(By.Id(id));
        // behavior:'instant' — Bootstrap вмикає плавну прокрутку, і клік інакше потрапляє в рухому сторінку
        Js.ExecuteScript("arguments[0].scrollIntoView({block:'center', behavior:'instant'});", button);
        button.Click();
        Wait.Until(_ => button.Enabled);
    }

    /// <summary>Колір пікселя в центрі canvas студії [r, g, b].</summary>
    protected long[] CenterPixel() => ((IReadOnlyCollection<object>)Js.ExecuteScript(
            "const d = document.getElementById('stage').getContext('2d').getImageData(320, 240, 1, 1).data;" +
            "return [d[0], d[1], d[2]];"))
        .Select(Convert.ToInt64).ToArray();

    /// <summary>Чи сірий піксель у центрі canvas (r ≈ g ≈ b).</summary>
    protected bool CenterIsGray()
    {
        var p = CenterPixel();
        return Math.Abs(p[0] - p[1]) < 6 && Math.Abs(p[1] - p[2]) < 6;
    }

    /// <summary>Відкриває рядок таблиці за data-атрибутом і натискає в ньому посилання.</summary>
    protected void ClickInRow(string tableId, string dataAttr, string value, string linkText)
    {
        var row = Find(By.CssSelector($"#{tableId} tr[{dataAttr}='{value}']"));
        var link = row.FindElement(By.LinkText(linkText));
        Js.ExecuteScript("arguments[0].scrollIntoView({block:'center', behavior:'instant'});", link);
        link.Click();
    }

    /// <summary>Створює фільтр через форму й чекає повідомлення про успіх.</summary>
    protected void CreateFilter(string name, string type, string intensity)
    {
        Open("/Filters/Create");
        Fill("Name", name);
        SelectByText("Type", type);
        Fill("Intensity", intensity);
        SubmitAndWaitForSuccess();
    }

    /// <summary>Зберігає скриншот у bin/.../screenshots (для звіту).</summary>
    protected void Screenshot(string name)
    {
        var dir = Path.Combine(AppContext.BaseDirectory, "screenshots");
        Directory.CreateDirectory(dir);
        ((ITakesScreenshot)Driver).GetScreenshot().SaveAsFile(Path.Combine(dir, name + ".png"));
    }

    public void Dispose()
    {
        Driver.Quit();
        Driver.Dispose();
        GC.SuppressFinalize(this);
    }
}
