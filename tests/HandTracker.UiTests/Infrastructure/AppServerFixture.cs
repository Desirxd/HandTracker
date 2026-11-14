using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace HandTracker.UiTests.Infrastructure;

/// <summary>
/// Запускає зібраний HandTracker.Web на вільному порту з окремою тестовою БД.
/// Якщо задано змінну HANDTRACKER_BASE_URL — тести йдуть проти вже запущеного застосунку.
/// </summary>
public sealed class AppServerFixture : IAsyncLifetime
{
    private Process? _process;
    private string? _dbPath;
    private readonly StringBuilder _log = new();

    public string BaseUrl { get; private set; } = string.Empty;

    public async Task InitializeAsync()
    {
        var external = Environment.GetEnvironmentVariable("HANDTRACKER_BASE_URL");
        if (!string.IsNullOrWhiteSpace(external))
        {
            BaseUrl = external.TrimEnd('/');
            return;
        }

        var webDir = Path.Combine(FindSolutionDir(), "src", "HandTracker.Web");
#if DEBUG
        const string configuration = "Debug";
#else
        const string configuration = "Release";
#endif
        var dll = Path.Combine(webDir, "bin", configuration, "net8.0", "HandTracker.Web.dll");
        if (!File.Exists(dll)) throw new FileNotFoundException("Веб-застосунок не зібрано", dll);

        BaseUrl = $"http://127.0.0.1:{GetFreePort()}";
        _dbPath = Path.Combine(Path.GetTempPath(), $"handtracker-uitests-{Guid.NewGuid():N}.db");

        var psi = new ProcessStartInfo("dotnet", $"\"{dll}\"")
        {
            WorkingDirectory = webDir, // content root -> wwwroot та Views
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        psi.Environment["ASPNETCORE_URLS"] = BaseUrl;
        psi.Environment["ASPNETCORE_ENVIRONMENT"] = "Development";
        psi.Environment["ConnectionStrings__Default"] = $"Data Source={_dbPath}";

        _process = Process.Start(psi) ?? throw new InvalidOperationException("Не вдалося запустити веб-застосунок");
        _process.OutputDataReceived += (_, e) => { lock (_log) _log.AppendLine(e.Data); };
        _process.ErrorDataReceived += (_, e) => { lock (_log) _log.AppendLine(e.Data); };
        _process.BeginOutputReadLine();
        _process.BeginErrorReadLine();

        await WaitUntilReadyAsync(TimeSpan.FromSeconds(60));
    }

    public Task DisposeAsync()
    {
        if (_process is { HasExited: false })
        {
            _process.Kill(entireProcessTree: true);
            _process.WaitForExit(5000);
        }
        _process?.Dispose();

        if (_dbPath is not null)
        {
            try { File.Delete(_dbPath); } catch (IOException) { /* файл ще може бути зайнятий */ }
        }
        return Task.CompletedTask;
    }

    private async Task WaitUntilReadyAsync(TimeSpan timeout)
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
        var deadline = DateTime.UtcNow + timeout;
        while (DateTime.UtcNow < deadline)
        {
            if (_process!.HasExited)
                throw new InvalidOperationException($"Веб-застосунок завершився з кодом {_process.ExitCode}:\n{_log}");
            try
            {
                var response = await http.GetAsync(BaseUrl);
                if (response.IsSuccessStatusCode) return;
            }
            catch (HttpRequestException) { }
            catch (TaskCanceledException) { }
            await Task.Delay(300);
        }
        throw new TimeoutException($"Веб-застосунок не запустився за {timeout.TotalSeconds} с:\n{_log}");
    }

    private static int GetFreePort()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }

    private static string FindSolutionDir()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "HandTracker.sln")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new DirectoryNotFoundException("Не знайдено HandTracker.sln");
    }
}

[CollectionDefinition(Name)]
public class UiCollection : ICollectionFixture<AppServerFixture>
{
    public const string Name = "UI";
}
