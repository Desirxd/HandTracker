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
    }

    protected static string Unique(string prefix) => $"{prefix} {Guid.NewGuid().ToString("N")[..6]}";

    protected void Open(string path) => Driver.Navigate().GoToUrl(BaseUrl + path);

    protected IWebElement Find(By by) => Wait.Until(d => d.FindElement(by));

    protected void Fill(string id, string value)
    {
        var input = Find(By.Id(id));
        input.Clear();
        input.SendKeys(value);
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
