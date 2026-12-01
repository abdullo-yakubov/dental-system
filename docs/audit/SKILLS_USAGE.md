# Навыки и инструменты — DentalLocal V2.0

Дата: 01.12.2026. Указаны только фактически прочитанные и применённые руководства; доступность других установленных пакетов сама по себе не означает их использование.

| Навык | Путь | Применение | Доказательство |
|---|---|---|---|
| `agent-skills:code-review-and-quality` | `C:/Users/user/.codex/plugins/cache/agent-skills/agent-skills/0.6.15/skills/code-review-and-quality/SKILL.md` | Проверка корректности, безопасности и размера изменений в платёжных обработчиках | Проверены оба пути ошибки и добавлены тесты в `RegisterPaymentCommandHandlerTests.cs` и `ReversePaymentCommandHandlerTests.cs`; 11 профильных тестов прошли |
| `agent-skills:security-and-hardening` | `C:/Users/user/.codex/plugins/cache/agent-skills/agent-skills/0.6.15/skills/security-and-hardening/SKILL.md` | Аудит границы HTTP → платёж и путей резервных копий | Находка DL2-001; серверная проверка `Visit.PatientId`; `BackupPathPolicy` отклоняет выход за пределы `Backups` |
| `agent-skills:documentation-and-adrs` | `C:/Users/user/.codex/plugins/cache/agent-skills/agent-skills/0.6.15/skills/documentation-and-adrs/SKILL.md` | Фиксация причин и проверяемых критериев без заявления о готовности V2 | `docs/audit/PROJECT_AUDIT.md` с ID, статусами, путями и критериями |
| `ecc:agentic-engineering` | `C:/Users/user/.codex/plugins/cache/ecc/ecc/2.2.3/skills/agentic-engineering/SKILL.md` | Базовая проверка до исправления и повторная проверка выбранного среза | Сборка и полный набор тестов зафиксированы в журнале, затем запущены 11 тестов платежей и шесть тест-кейсов пути резервной копии |

`mcp__cua_repl` ранее не смог подключиться к browser access host; браузерная проверка в этом этапе не проведена. `Testcontainers` не смог подключиться к Docker endpoint. Остальные навыки, перечисленные в приложенном master prompt, не отмечены как применённые без фактического использования.
