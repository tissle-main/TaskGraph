# TaskGraph

Формат файлу для задач проєкту та їхніх залежностей (**taskgraph/1**) і сайт, який читає такий файл, обчислює розклад і малює об'єднану діаграму Ганта й залежностей.

- **Без дат.** Файл описує лише послідовність, залежності й відносні оцінки; позиції, критичний шлях і запаси обчислюються.
- **Одна картинка.** Рядок — потік (виконавець), блок — одиниця роботи, стрілка — «не почати без неї», пунктир — «можна з тестовою заміною».
- **Аналіз впливу.** Виберіть вимогу — видно, які задачі вона зачіпає і чи потрапляє зміна на критичний шлях.

Специфікація формату: [spec/SPEC.md](spec/SPEC.md) · схема: [spec/taskgraph.schema.json](spec/taskgraph.schema.json) · приклад: [samples/roombooking.taskgraph.yaml](samples/roombooking.taskgraph.yaml).

## Структура

| Проєкт | Що робить |
| --- | --- |
| `src/TaskGraph.Core` | Модель формату, перевірка, розрахунок розкладу (CPM). Лише BCL, без пакетів. |
| `src/TaskGraph.Yaml` | Читання YAML (YamlDotNet → JSON → `TaskGraph.Core`). |
| `src/TaskGraph.Web` | Сайт на Blazor WebAssembly: відкриття файлу, редагування тексту, діаграма, деталі, підсвітка вимог. |
| `tests/TaskGraph.Core.Tests` | xUnit: план RoomBooking має збігатися з ручним планом; правила перевірки. |

## Запуск

```bash
dotnet test
dotnet run --project src/TaskGraph.Web
```

Потрібен .NET 10 SDK.

## Публікація

`.github/workflows/pages.yml` публікує сайт на GitHub Pages при кожному push у `main`. Один раз увімкніть: Settings → Pages → Source: **GitHub Actions**.
