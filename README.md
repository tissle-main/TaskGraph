# TaskGraph

Формат файлу для User Stories, їхніх задач і того, що задачі дають і чого потребують (**taskgraph/1**) і сайт, який читає такий файл, обчислює порядок виконання і малює діаграму кроків і залежностей.

- **Без дат і тривалостей.** Задачі кажуть, що дають (`provides`) і чого потребують (`requires`); хто на кого чекає, кроки й паралельність обчислюються.
- **Одна картинка.** Рядок — User Story (або технічна група), колонка — крок виконання, задачі в одній колонці можна робити паралельно; стрілка — «не почати без неї» з підписом, що саме потрібно, пунктир — «можна з тестовою заміною».
- **Аналіз впливу.** Виберіть вимогу — видно, які задачі вона зачіпає і скільки задач інших історій на них чекає.

Специфікація формату: [spec/SPEC.md](spec/SPEC.md) · схема: [spec/taskgraph.schema.json](spec/taskgraph.schema.json) · приклад: [samples/roombooking.taskgraph.yaml](samples/roombooking.taskgraph.yaml).

## Структура

| Проєкт | Що робить |
| --- | --- |
| `src/TaskGraph.Core` | Модель формату, перевірка, розрахунок кроків виконання. Лише BCL, без пакетів. |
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
