# TaskGraph

Формат файлу для User Stories, їхніх задач і залежностей (**taskgraph/1**) і сайт, який читає такий файл, обчислює порядок виконання і малює діаграму кроків і залежностей.

- **Без дат і тривалостей.** Файл описує лише, що від чого залежить; кроки, паралельність і найдовший ланцюг обчислюються.
- **Одна картинка.** Рядок — User Story (або технічна група), колонка — крок виконання, задачі в одній колонці можна робити паралельно; стрілка — «не почати без неї», пунктир — «можна з тестовою заміною».
- **Аналіз впливу.** Виберіть вимогу — видно, які задачі вона зачіпає і чи потрапляє зміна на критичний шлях.

Специфікація формату: [spec/SPEC.md](spec/SPEC.md) · схема: [spec/taskgraph.schema.json](spec/taskgraph.schema.json) · приклад: [samples/roombooking.taskgraph.yaml](samples/roombooking.taskgraph.yaml).

## Структура

| Проєкт | Що робить |
| --- | --- |
| `src/TaskGraph.Core` | Модель формату, перевірка, розрахунок кроків, запасу й найдовшого ланцюга. Лише BCL, без пакетів. |
| `src/TaskGraph.Yaml` | Читання YAML (YamlDotNet → JSON → `TaskGraph.Core`). |
| `src/TaskGraph.Web` | Сайт на Blazor WebAssembly: відкриття файлу, редагування тексту, діаграма, деталі, підсвітка вимог. |
| `tests/TaskGraph.Core.Tests` | xUnit: кроки й ланцюги прикладу RoomBooking; правила перевірки. |

## Запуск

```bash
dotnet test
dotnet run --project src/TaskGraph.Web
```

Потрібен .NET 10 SDK.

## Публікація

`.github/workflows/pages.yml` публікує сайт на GitHub Pages при кожному push у `main`. Один раз увімкніть: Settings → Pages → Source: **GitHub Actions**.
