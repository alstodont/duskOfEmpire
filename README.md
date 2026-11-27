# duskOfEmpire

Техномагический постапокалиптический top-down шутер с ограниченным восприятием (память / сектор / шум). PvPvE.

## Документы

- [Концепт v1.1](docs/CONCEPT.md) — геймдизайн и архитектурные locks
- [План боевого технодемо «Подстанция»](docs/TECH_DEMO.md) — сценарий, этапы и критерии приёмки v0.2
- [ТЗ Phase 0](docs/PHASE0.md) — фундамент MonoGame / sim·render / host·client
- [Движок](docs/ENGINE.md) — контракт шага, авторитета и кадра
- [AGENTS.md](AGENTS.md) — brief для Cursor-агентов

## Сборка (Windows)

Нужен .NET 8 SDK.

```
dotnet build DuskOfEmpire.sln
dotnet run --project src/DuskOfEmpire.Client
```

Двойной щелчок по `run-client.bat` или по ярлыку «duskOfEmpire» на рабочем столе делает то же самое и сам подставляет SDK из `%USERPROFILE%\.dotnet`.

Окно 1920×1080. WASD двигает куб. Мышь сразу поворачивает взгляд, прицел с оружием догоняет его. ЛКМ стреляет лучом на дальность выбранного оружия, Q бьёт пинком, `1` и `2` меняют основное (12 м) и второстепенное (6 м). Esc закрывает окно. Квартал берётся из `data/maps/test_city.json`.

`dotnet run --project tools/map_inspector` открывает редактор той же карты. ЛКМ по ребру дома переключает дверь, окно и щель, ЛКМ снаружи ставит спавн, ПКМ красит клетку, `+`/`-` меняют размер клетки, `S` сохраняет, `L` читает файл заново. Файл, который загрузчик отвергает, не записывается.

`data/config.json` заполняет правила матча. `data/client.json` хранит громкость, чувствительность мыши, яркость и качество постэффектов. Кнопка в окне ImGui перечитывает только `client.json` рядом с запущенным exe (`bin/Debug/net8.0/data/client.json`). Правила матча эта кнопка не меняет.

## Стек

MonoGame DesktopGL · Arch ECS · своя kinematic-физика · LiteNetLib (LAN) · HLSL (memory + light RT)
