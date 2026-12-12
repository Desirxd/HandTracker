using System.Globalization;
using HandTracker.Web.Data;
using HandTracker.Web.Services;
using Microsoft.EntityFrameworkCore;

// Єдина культура для чисел (крапка як роздільник) — щоб клієнтська та серверна валідація збігалися.
CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.InvariantCulture;

var builder = WebApplication.CreateBuilder(args);

// Enum у JSON — рядком ("Pinky"): клієнт studio.js шукає назву жесту за цим ключем.
builder.Services.AddControllersWithViews()
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter()));
builder.Services.AddDbContext<AppDbContext>(o =>
    o.UseSqlite(builder.Configuration.GetConnectionString("Default") ?? "Data Source=handtracker.db"));

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<IHandAnalyzer, HandAnalyzer>();
builder.Services.AddScoped<IFilterService, FilterService>();
builder.Services.AddScoped<IBindingService, BindingService>();
builder.Services.AddScoped<ISnapshotService, SnapshotService>();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.EnsureCreated();
    DbSeeder.Seed(db);
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
    app.UseHttpsRedirection();
}

app.UseStatusCodePagesWithReExecute("/Home/StatusCode/{0}");
app.UseStaticFiles();
app.UseRouting();
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();

public partial class Program { }
