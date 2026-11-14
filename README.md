# HandTracker — фільтри жестами двох рук

ASP.NET Core MVC (.NET 8). Камера бачить дві руки; обидві руки в позі «L» утворюють рамку,
а відео всередині рамки обробляється фільтром. Фільтр обирається «щипком» — з'єднанням
великого пальця з іншим пальцем.

## Нейромережа
**MediaPipe Hand Landmarker** (Google), попередньо навчена, працює в браузері (TensorFlow Lite → WebAssembly + WebGL):
1. **BlazePalm** — детектор долонь (одна згорткова мережа на весь кадр);
2. **Hand landmark model** — згорткова мережа-регресор: 21 точка руки в 3D + ліва/права рука.

Параметр `numHands: 2`. Власна логіка (C#, `HandAnalyzer`) інтерпретує точки: шаблон пальців, щипок, поза «L», рамка.

## Структура
```
HandTracker.sln
├── src/HandTracker.Web          — MVC + EF Core (SQLite) + JSON API студії
│   ├── Models: FilterPreset, GestureBinding, Snapshot (CRUD)
│   ├── Services: HandAnalyzer, FilterService, BindingService, SnapshotService, ImageValidator
│   └── wwwroot/js/studio.js     — MediaPipe, рендер canvas, демо-режим
├── tests/HandTracker.UnitTests  — xUnit + Moq (AAA), SQLite у пам'яті
└── tests/HandTracker.UiTests    — Selenium WebDriver + xUnit
```

## Жести
| Жест | Дія |
|---|---|
| Обидві руки «L» (великий + вказівний випрямлені) | рамка між кінчиками пальців |
| Великий + вказівний | Чорно-білий |
| Великий + середній | Розмиття |
| Великий + безіменний | Негатив |
| Великий + мізинець | Ретро |

Прив'язки змінюються на сторінці «Жести».

## Запуск
```bash
dotnet run --project src/HandTracker.Web
```
У Rider оберіть конфігурацію **HandTracker.Web** (не IIS Express). Відкриється http://localhost:5085.

## Тести
```bash
dotnet test tests/HandTracker.UnitTests
dotnet test tests/HandTracker.UiTests
```
UI-тести самі запускають застосунок з окремою тимчасовою БД і headless Chrome. Камеру замінює демо-режим:
синтетичні руки (ті самі 21 точка) проходять увесь ланцюжок UI → API → аналізатор → canvas.
- `HANDTRACKER_HEADLESS=false` — показати вікно браузера;
- `HANDTRACKER_BASE_URL=http://localhost:5085` — тестувати вже запущений застосунок.

Скриншоти: `tests/HandTracker.UiTests/bin/Debug/net8.0/screenshots`.
