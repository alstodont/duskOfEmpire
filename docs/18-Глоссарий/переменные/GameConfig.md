---
description: "Снимок config.json в памяти после загрузки Phase 0."
---

# GameConfig

## Определение

> [!abstract] Определение
> Снимок config.json в памяти после загрузки Phase 0.

^glossary-def

**Тип записи:** переменная
**Версия:** 1.0
**Дата:** 2026-11-15

## Смысл

[[GameConfig#Определение|GameConfig]] заполняется из `config.json`. Хост читает снимок и отдаёт правила матча через [[IMatchConfig#Определение|IMatchConfig]]. Скаляры снимка: [[FriendlyFirePct#Определение|FriendlyFirePct]], [[RespawnPvpveSec#Определение|RespawnPvpveSec]], [[PlayerHalfM#Определение|PlayerHalfM]], [[MoveSpeedMps#Определение|MoveSpeedMps]], [[PlayerMassKg#Определение|PlayerMassKg]], [[CrateMassKg#Определение|CrateMassKg]], [[RoofHideRadiusM#Определение|RoofHideRadiusM]] и [[PeekRadiusM#Определение|PeekRadiusM]]. Таймеры лута лежат в секции [[GameConfig#^glossary-def-Loot|Loot]].

## Принимаемые типы данных

| Аспект | Значение |
| --- | --- |
| Тип | объект C# |
| Источник | `config.json` через System.Text.Json |
| Обязательность | Обязателен после загрузки Phase 0 |
| Пустое значение | Не допускается |

## Поля

> [!note] Memory
> Секция снимка с константами памяти. Имена полей внутри секции Phase 0 не задаёт.

^glossary-def-Memory

Дальнейшая шкала задана в [[CONCEPT#4. Восприятие и память (LOCKED)]]: уровни 0–4, границы стрелка 20, 30 и 45 с, танк на 5 с раньше. Phase 0 имена полей не задаёт. Фаза 3 кладёт в секцию старые границы [[MemoryClearSec#Определение|MemoryClearSec]], [[MemoryLightSec#Определение|MemoryLightSec]], [[MemoryStrongSec#Определение|MemoryStrongSec]], [[MemorySilhouetteSec#Определение|MemorySilhouetteSec]] и [[MemoryClassShiftSec#Определение|MemoryClassShiftSec]].

> [!note] Pvpve
> Секция снимка с правилами режима PvPvE. Имена полей внутри секции Phase 0 не задаёт.

^glossary-def-Pvpve

> [!note] Womb
> Секция снимка с константами Роженицы. Имена полей внутри секции Phase 0 не задаёт.

^glossary-def-Womb

> [!note] Herder
> Секция снимка с константами Загонщика. Имена полей внутри секции Phase 0 не задаёт.

^glossary-def-Herder

> [!note] Item
> Секция снимка с параметрами предмета. Имена полей внутри секции Phase 0 не задаёт.

^glossary-def-Item

> [!note] Slots
> Секция снимка с параметрами слотов экипировки. Имена полей внутри секции Phase 0 не задаёт.

^glossary-def-Slots

> [!note] Loot
> Секция снимка с таймерами лута. Содержит период очистки земли, окно сильного лута и период расходника стрелка.

^glossary-def-Loot

Секция содержит [[GroundCleanupSec#Определение|GroundCleanupSec]], [[TopLootWindowSec#Определение|TopLootWindowSec]] и [[ShooterConsumableCooldownSec#Определение|ShooterConsumableCooldownSec]].

## Применение — общее упоминание

- [[CONCEPT#Архитектурные locks (из ревью)]] — правила матча загружает хост
- [[CONCEPT#12. NPC]] — константы Роженицы и Загонщика лежат в секциях снимка
- [[PHASE4#6. Роженица]] — период и предел крабиков
- [[PHASE4#7. Загонщик]] — сроки доспавна Зомби
- [[PHASE5.6#3. Кто ставит тело]] — те же сроки, место — точка спавна

## Применение — техническое

- [[ENGINE#7. Конфигурация]] — состав снимка
- [[12-Журнал-решений#DR-008]] — значения по умолчанию
- [[PHASE0#P0.4. Ключевые контракты]] — объявление типа
- [[PHASE1#2. Масштаб]] — полуразмер игрока и скорость в том же снимке
- [[12-Журнал-решений#DR-009]] — значения 0,4 м и 6 м/с
