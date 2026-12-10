# Cycle status: gh-issue-3 / cycle 1

## Current state

- task: `gh-issue-3` · form: `cycle` · specialized skill: `pdca-dotnet`
- mode: `autonomous`
- cycle: `N=1` · revision: `r=1` · attempt: `n=1`
- scope: исправление генерации схемы по тикету #3 (MySQL/MariaDB display width) · status path: `.pdca/status/gh-issue-3-1.md`
- evidence_root: `.pdca/gh-issue-3/rv1/` · baseline_ref: `457c983a2ecf98dc7c9a0013d9525eaf0c1029ba`
- goal: ширина отображения не меняет тип и допустимость `NULL` и не блокирует генерацию; новые продуктовые изменения после принятого CHECK фиксируются локальным коммитом — §PLAN record и §Original task являются авторитетными
- phase: `ACT` · record: `completed` · outcome: `EXIT accepted` — CHECK verdict `accepted` (report 3, `.pdca/gh-issue-3/rv1/check-reports/check-3.md` sha256 `fb78f9ffbbd1b0d59b5ca60dc7d98cc6029062830011b2f4ce9dc08ad9df9d45`), route CHECK → ACT; `C-05` fulfilled by authorized autocommit `c829aad25a2f73347cc33ac7dd907c74ada67576` (see §Git state); retrospective recorded in §Lessons learned; ACT closed
- plan_state: `ready` — PLAN r=1 persisted, plan pin sha256 02ec4362897dfcaa4db3a84cdb965d52798a2ec2d3941f1177593f6f38f42baf verified at DO start; DO attempt 1 candidate complete, план-одобрения в автономном режиме нет; counters unchanged `N=1` · `r=1` · `n=1/3`, defect history empty
- blocker: none — cycle closed: CHECK accepted for the unchanged candidate, authorized autocommit done (`c829aad25a2f73347cc33ac7dd907c74ada67576`, only the 4 item-3 product files, no push), retrospective recorded, ACT closed with outcome `EXIT accepted`
- next allowed step: none for this cycle (closed, kept as durable record); any further work requires a new authorized PLAN; no push
- source: коллекция `open-github-tickets`, элемент `item-3`, тикет #3 · context refs: `.pdca/collection-open-github-tickets/input/issue-3.md`, `.pdca/collection-open-github-tickets/items/item-3/plan-r1.md`, `.pdca/status/collection-open-github-tickets.md`
- criteria: `C-01`, `C-05`, `I3-R`, `I3-01`, `I3-02` — точный текст в §PLAN record `r1` (source: `.pdca/collection-open-github-tickets/items/item-3/plan-r1.md`), здесь не перепечатывается

## Original task

`.pdca/collection-open-github-tickets/input/issue-3.md` · https://github.com/AlexeyShirshov/nextorm.extensions/issues/3

## PLAN record

### r1

- path: `.pdca/collection-open-github-tickets/items/item-3/plan-r1.md`
- sha256: `02ec4362897dfcaa4db3a84cdb965d52798a2ec2d3941f1177593f6f38f42baf`

## Approval record

`not applicable: autonomous mode` — в автономном режиме план-одобрения нет

## DO result

Candidate ready for CHECK (no verdict). Attempt `n=1`, criteria in scope `I3-01`, `I3-02`, `I3-R`, `C-01` (`C-05` autocommit is an ACT condition after an accepted CHECK; not a DO/CHECK precondition).
Fix: `StripDisplayWidth` removes a digits-only display width before the supported-type lookup, only for already-supported integer base types — MySQL generator (`int`/`bigint`/`smallint`, incl. `unsigned` suffix preserved by the lookup) and MariaDB generator (`int`/`mediumint`/`bigint`, replacing the literal width arms). Catalog declaration is still emitted verbatim as `TypeName`; declared nullability flow untouched. Significant length/precision (`varchar(n)`, `decimal(m,d)`, `datetime(p)`) and unsupported base types (`tinyint` in MySQL path, `smallint` in MariaDB path) are not stripped and remain refused. `clrType` override precedence unchanged; no signature change.
Regression tests added (baseline Cases 1–2 unchanged; only the summary count line updated): MySqlSmoke Case 3 = ticket #3 scenario (`id int(11) NOT NULL`, `quantity int(11) NULL`, `label TEXT NOT NULL`) plus `bigint(20)`, `bigint(20) unsigned`, `smallint(6)`, `smallint(5) unsigned`, `int(10) unsigned` width variants; Case 4 refuses `tinyint(4)` and `datetime(6)` with reason-specific messages and byte-identical prior output. MariaDbSmoke Case 3 adds non-canonical widths (`int(5)`, `bigint(19)`) beside canonical ones; Case 4 refuses `smallint(6)`.
Runs (all `DOTNET_GCHeapHardLimit=0x80000000 DOTNET_gcServer=0 timeout 600 … 2>&1 | tee <log>`, logs under `.pdca/gh-issue-3/rv1/attempts/1/`):
- `run-do1-baseline-build-mysql`, `run-do1-baseline-build-mariadb`: `dotnet build <smoke> -c Release -warnaserror` exit 0, 0 warnings/errors.
- `run-do1-baseline-mysql`, `run-do1-baseline-mariadb`: `dotnet run --project <smoke> -c Release -f net10.0 --no-build -- <out>` exit 0, Selected 2, completed 2, failed 0, skipped 0.
- `run-do1-red-build-*` exit 0; `run-do1-red-mysql` exit 134 (unhandled `InvalidDataException … unsupported schema type "int(11)"` after Cases 1–2 complete); `run-do1-red-mariadb` exit 134 (`unsupported schema type "int(5)"`). Red↔green pair established.
- `run-do1-green-build-mysql`, `run-do1-green-build-mariadb`, `run-do1-green-build-livecatalog`, `run-do1-green-build-mysqlkeyless`: build exit 0, 0 warnings/errors (declared CI form, affected projects only).
- `run-do1-green-mysql`, `run-do1-green-mariadb` (net10.0) and `run-do1-green11-mysql`, `run-do1-green11-mariadb` (net11.0): exit 0, Selected 4, completed 4, failed 0, skipped 0.
- `run-do1-green10-mysqlkeyless`: exit 0, Selected 2, completed 2, failed 0, skipped 0 (baseline consumer of the MySQL generator preserved).
Not run in DO: live MariaDB 11.4 container scenario — `.github/workflows/checks.yml` declares no such lane (builds all projects, runs Sqlite/OData smokes only), so per overlay boundary it is left for CHECK; the ticket catalog declarations/nullability were exercised through the offline `Generate` path sharing the same `AppendMapping` lookup as `ScaffoldMariaDb`. Unverified by DO: `C-05` (ACT), any live-server run, `zerofill` suffixed declarations (unchanged behavior: still refused, as before).

## CHECK record

Verdict: `accepted` — CHECK report 3 for the unchanged candidate (4 files, 146+/8− vs baseline `457c983a2ecf98dc7c9a0013d9525eaf0c1029ba`). Сквозной сценарий #3 подтверждён на MariaDB 11.4.13. Прежний блокер доступности снят; дефектов кандидата не выявлено. `N=1`, `r=1`, `n=1/3`; история дефектов пуста. Findings: none (прежний блокирующий пробел `I3-01` закрыт прямым запуском; перебои WSL подтверждены, но не блокируют приёмку: успешный запуск завершён, временный контейнер удалён, `r10-cleanup.log`; исключения не применялись). Route: CHECK → ACT — зафиксировать принятые изменения локальным коммитом с номером #3 и проверить `C-05`: без чужих изменений, журналов проверки и секретов. Push не выполнять.

Per-criterion matrix (CHECK report 3):

- `I3-01` — `met` (`r7-container-up.log:34–46` подтверждает версию сервера, точную схему и каталог: `id int(11) NOT NULL`, `quantity int(11) NULL`, `label text NOT NULL`; запуск `Nextorm.Scaffold.dll scaffold --provider mariadb` завершился с кодом 0 и создал 2 файла, `mariadb-live-scenario-resume.md:46–69`, `r9-scaffold-mariadb-live.log`; в `ScaffoldInventory.g.cs:3–15` проверены `int` с `[Key]`, `int?` и non-nullable `string` соответственно)
- `C-01` — `met` (аудит семейств и `rg5-family-probe.log`: 105/105, exit 0; поддерживаемые формы сохраняют базовый CLR-тип, nullable и `unsigned`)
- `I3-R` — `met` (`family-audit.md` подтверждает нормализацию до поиска поддерживаемого типа и охват родственных семейств; результаты probe и red→green применимы к неизменному кандидату)
- `I3-02` — `met` (`baseline-test-comparison.md` и `rg5` подтверждают сохранность исходных проверок, прежнего отображения и обработки значимой длины и точности; неподдерживаемые базовые типы по-прежнему отклоняются)
- `C-05` — `unverified` at CHECK — ACT condition (коммит ещё не создан на момент CHECK; это условие финализации, а не предварительное условие CHECK; статус после autocommit — §Git state)

CHECK reports (verbatim, pinned):

- `.pdca/gh-issue-3/rv1/check-reports/check-1.md` sha256 `26ac26d6331329243e9904a8505472a915855865f0c23273e8b910f71c4d954a`
- `.pdca/gh-issue-3/rv1/check-reports/check-2.md` sha256 `64b2c6d66bea5ad37ec6669d51af9c5547762817398bf6c31a0f2b7dfb2f0ea3`
- `.pdca/gh-issue-3/rv1/check-reports/check-3.md` sha256 `fb78f9ffbbd1b0d59b5ca60dc7d98cc6029062830011b2f4ce9dc08ad9df9d45`

## ACT record

Outcome: `EXIT` — accepted result. CHECK verdict `accepted` (report 3, `.pdca/gh-issue-3/rv1/check-reports/check-3.md` sha256 `fb78f9ffbbd1b0d59b5ca60dc7d98cc6029062830011b2f4ce9dc08ad9df9d45`) for the unchanged candidate: `I3-01`/`C-01`/`I3-R`/`I3-02` met, findings none, counters `N=1` · `r=1` · `n=1/3`, defect history empty. `C-05` met — authorized local autocommit `c829aad25a2f73347cc33ac7dd907c74ada67576` `Fix MySQL/MariaDB display-width type lookup (#3)` (message references #3, only the 4 item-3 owned product files staged, no `.pdca/` staged, no push). ACT retrospective recorded in §Lessons learned (verbatim from `pdca-check` retrospective mode, handoff `.pdca/gh-issue-3/rv1/retrospective-handoff.5df599748e2450d29d69c5acfbf386087f6238045ff17c6710539fc3f0b94f0b.md` sha256 `5df599748e2450d29d69c5acfbf386087f6238045ff17c6710539fc3f0b94f0b`); ACT closed. Remaining work: none for this cycle; further work requires a new authorized PLAN. Handoff: collection item-3/G1 closed `done` in `.pdca/status/collection-open-github-tickets.md`.

## Lessons learned

## ACT-ретроспектива — `gh-issue-3-1`

1. **Регрессии — сохранять red→green и заранее собирать доказательства совместимости.** Оба smoke-теста воспроизвели отказ до исправления и прошли после него на `net10.0` и `net11.0`. Но этих прогонов не хватило, чтобы показать охват родственных типов и сохранность прежних проверок. Дополнительный прогон дал 105/105, а сравнение подтвердило, что исходные утверждения не ослабли. В аналогичной задаче стоит приложить к первой передаче перечень семейств, сравнение форм с шириной и без неё и проверки границ: `NULL`, суффиксы, значимая длина и точность. Источники: `.pdca/status/gh-issue-3-1.md:33–45`, `family-audit.md:81–98`, `baseline-test-comparison.md:16–34`.

2. **Сквозная проверка — различать путь CLI и офлайн-генератор.** `--provider mariadb` использует `MySqlSchemaGenerator.ScaffoldMariaDb`, а офлайн-проверка `MariaDbSchemaGenerator.Generate` проходит по другой ветви. Полезно фиксировать это различие в плане доказательств и отдельно сохранять версию сервера, объявления из каталога и результат CLI. Здесь только прямой запуск подтвердил, что точная схема тикета дала `int` с `[Key]`, `int?` и `string` без `?`. Источники: `family-audit.md:27–30`, `mariadb-live-scenario-resume.md:26–69`.

3. **Инфраструктура — рано выяснять, где доступна нужная версия сервера.** Первый запуск остановился на подключении, до чтения каталога: тайм-аут не свидетельствовал о дефекте исправления. После подтверждения разрешённого пути через `wslc.exe` сквозной сценарий прошёл на неизменном кандидате, а временный контейнер был удалён. На будущее: заранее определить разрешённую среду для обязательного live-прогона и сохранять точную диагностику недоступности. Источники: `check-2.md:3–17`, `mariadb-live-scenario-resume.md:3–24,71–75`.

**Пределы:** прямой прогон относится к MariaDB 11.4.13 и схеме тикета, а проверки семейств — к испытанным формам. Не установлено, был ли путь через `wslc.exe` доступен раньше. Использованы только сохранённые отчёты; SHA‑256 из квитанции совпадает с именем handoff и записью статуса, байты повторно не хешировались.

**Ретроспектива завершена.**

## Revision history

`2026-12-10T16:59:08Z | r0 → r1 | PLAN r1 persisted, plan_state=ready`

## Defect history

`none`

## Changed files

`git show --stat --oneline -1 HEAD` (commit `c829aad25a2f73347cc33ac7dd907c74ada67576` vs baseline `457c983a2ecf98dc7c9a0013d9525eaf0c1029ba`): 4 files changed, 146 insertions(+), 8 deletions(-); product files committed, tracked-clean.

- `src/Generators/Nextorm.Generators.MySql/MySqlSchemaGenerator.cs` → `StripDisplayWidth` for `int`/`bigint`/`smallint` before the supported-type lookup in `AppendMapping`, helper beside `IsVarchar`
- `src/Generators/Nextorm.Generators.MariaDb/MariaDbSchemaGenerator.cs` → `StripDisplayWidth` for `int`/`mediumint`/`bigint` replacing literal width switch arms, helper beside `IsVarchar`
- `tests/MySqlSmoke/Program.cs` → added Case 3 (ticket #3 display-width scenario + sibling widths) and Case 4 (boundary refusals); baseline Cases 1–2 unchanged
- `tests/MariaDbSmoke/Program.cs` → added Case 3 (canonical + non-canonical display widths) and Case 4 (boundary refusal); baseline Cases 1–2 unchanged
- touched-file ledger (same cycle): the four files above plus `.pdca/status/gh-issue-3-1.md`, `.pdca/status/collection-open-github-tickets.md`, evidence under `.pdca/gh-issue-3/rv1/`

## Git state

- status path: `.pdca/status/gh-issue-3-1.md` — created this cycle, modified in DO attempt 1, the Recovery blocker record, and this accepted-CHECK/ACT packaging · untracked (durable on disk, not committed)
- baseline_ref: `457c983a2ecf98dc7c9a0013d9525eaf0c1029ba` · HEAD after authorized autocommit: `c829aad25a2f73347cc33ac7dd907c74ada67576`
- `C-05`: `met` — commit created with issue #3 reference: `c829aad25a2f73347cc33ac7dd907c74ada67576` `Fix MySQL/MariaDB display-width type lookup (#3)`; staged ONLY the 4 item-3 owned product files (`git diff --cached --name-only` verified before commit; `git show --stat --oneline -1 HEAD` = 4 files, 146+/8−); no unrelated changes, no `.pdca/` staged, no push
- product files now committed/tracked-clean (§Changed files); `git status --porcelain` after commit shows no product changes (only untracked `.pdca/status/*.md` entries)
- `.pdca/` untracked/ignored, durable on disk only; evidence under `.pdca/gh-issue-3/rv1/` is git-ignored (`/.pdca/*`), durable on disk only

## Progress log

2026-12-10T16:59:08Z | PLAN | revision r1 | attempt n0 | PLAN r=1 persisted, plan_state=ready | .pdca/collection-open-github-tickets/items/item-3/plan-r1.md sha256 02ec4362897dfcaa4db3a84cdb965d52798a2ec2d3941f1177593f6f38f42baf
2026-12-10T17:18:56Z | DO | revision r1 | attempt n1 | DO started | .pdca/gh-issue-3/rv1/
2026-12-10T17:22:17Z | DO | revision r1 | attempt n1 | candidate ready for CHECK: display-width normalization in MySQL+MariaDB generators, regression Cases 3-4 added; red exit 134 both smokes, green exit 0 Selected 4/4 both smokes net10.0+net11.0, builds exit 0, keyless smoke exit 0 Selected 2/2; no commit | .pdca/gh-issue-3/rv1/attempts/1/run-do1-green-mysql.log, .pdca/gh-issue-3/rv1/check-b7647d27b1625239dd862ae5a90bcc98398dcc157c26fea2abb90b056c20d9b7.md sha256 b7647d27b1625239dd862ae5a90bcc98398dcc157c26fea2abb90b056c20d9b7
2026-12-10T17:30:06Z | DO | revision r1 | attempt n1 | CHECK-directed evidence re-gather (counters N=1 r=1 n=1/3 unchanged, no product change, no commit): rg1 env probe exit 0 — no docker/podman/mysqld, apt candidate MariaDB 10.6.23 only; rg6 Windows podman.exe interop exit 1 (UtilAcceptVsock 110); rg2 scaffold build exit 0 0 warnings; rg3 exact --provider mariadb run vs 127.0.0.1:3306 exit 1 Connect Timeout expired, no 11.4 server available (I3-01 live sub-task stopped honestly); rg4 family-probe build exit 0; rg5 family-probe exit 0 Selected 105 passed 105 failed 0 (mysql-gen 58, mariadb-gen 47) — base-vs-width equivalence, unsigned preserved, zerofill/precision/unsupported refused; family-audit.md + baseline-test-comparison.md (no baseline assertion weakened, only Selected 2→4 summary) + mariadb-live-scenario.md persisted | .pdca/gh-issue-3/rv1/regather-20261210T172456Z/rg5-family-probe.log, .pdca/gh-issue-3/rv1/regather-20261210T172456Z/family-audit.md, .pdca/gh-issue-3/rv1/regather-20261210T172456Z/baseline-test-comparison.md, .pdca/gh-issue-3/rv1/regather-20261210T172456Z/mariadb-live-scenario.md
2026-12-10T17:34:34Z | DO | revision r1 | attempt n1 | re-gather evidence recorded for re-CHECK (counters N=1 r=1 n=1/3 unchanged, no product change, no commit): rg5 exit 0 105/105, family-audit and baseline-test-comparison met offline criteria, rg1/rg3/rg6 diagnostics show no MariaDB 11.4 runtime available | .pdca/gh-issue-3/rv1/regather-20261210T172456Z/mariadb-live-scenario.md, .pdca/gh-issue-3/rv1/regather-20261210T172456Z/rg1-env-probe.log, .pdca/gh-issue-3/rv1/regather-20261210T172456Z/rg3-scaffold-mariadb-unreachable.log, .pdca/gh-issue-3/rv1/regather-20261210T172456Z/rg6-wsl-podman-probe.log
2026-12-10T17:34:34Z | CHECK | revision r1 | attempt n1 | re-CHECK verdict not accepted, no candidate defect found: C-01 met, I3-R met, I3-02 met, I3-01 unverified (blocking, exact MariaDB 11.4 scenario unavailable), C-05 unverified ACT-only; counters and defect history unchanged, no commit | .pdca/gh-issue-3/rv1/check-reports/check-2.md sha256 64b2c6d66bea5ad37ec6669d51af9c5547762817398bf6c31a0f2b7dfb2f0ea3, .pdca/gh-issue-3/rv1/check-reports/check-1.md sha256 26ac26d6331329243e9904a8505472a915855865f0c23273e8b910f71c4d954a
2026-12-10T17:34:34Z | CHECK | revision r1 | attempt n1 | Recovery blocker recorded, no phase transition: CHECK stays pending under Recovery (external verification unavailable, no MariaDB 11.4 runtime), product candidate uncommitted, next step resume CHECK only after authorized availability confirmation | .pdca/gh-issue-3/rv1/regather-20261210T172456Z/mariadb-live-scenario.md, .pdca/gh-issue-3/rv1/check-reports/check-2.md sha256 64b2c6d66bea5ad37ec6669d51af9c5547762817398bf6c31a0f2b7dfb2f0ea3
2026-12-10T17:50:00Z | DO | revision r1 | attempt n1 | resumed-verification evidence round via authorized wslc.exe route (counters N=1 r=1 n=1/3 unchanged, no product change, no commit, no verdict): `ps` proven alias of `list`; WSL interop `UtilAcceptVsock 110` intermittent per call (first round all exit 1), identical-call retries succeed; own isolated mariadb:11.4 container on 127.0.0.1:13316, server 11.4.13-MariaDB-ubu2404, exact fixture `main.scaffold_inventory` created, catalog id int(11) NO PRI / quantity int(11) YES / label text NO; scaffold build exit 0 0 warnings; exact `--provider mariadb` run exit 0 Generated 2 files — id `int` non-nullable [Key], quantity `int?` nullable, label `string` non-nullable, TypeName verbatim int(11)/int(11)/text; container stopped/removed, foreign containers untouched; CHECK stays pending | .pdca/gh-issue-3/rv1/resume-wslc-20261210T174330Z/mariadb-live-scenario-resume.md, .pdca/gh-issue-3/rv1/resume-wslc-20261210T174330Z/r9-scaffold-mariadb-live.log, .pdca/gh-issue-3/rv1/resume-wslc-20261210T174330Z/r7-container-up.log, .pdca/gh-issue-3/rv1/resume-wslc-20261210T174330Z/scaffold-out/Models/ScaffoldInventory.g.cs, .pdca/gh-issue-3/rv1/resume-wslc-20261210T174330Z/r10-cleanup.log
2026-12-10T17:52:36Z | CHECK | revision r1 | attempt n1 | CHECK verdict accepted for the unchanged candidate (route CHECK → ACT): I3-01 met, C-01 met, I3-R met, I3-02 met, C-05 unverified ACT condition; findings none; counters N=1 r=1 n=1/3 unchanged, defect history empty; ACT in progress (retrospective pending), C-05 pending commit | .pdca/gh-issue-3/rv1/check-reports/check-3.md sha256 fb78f9ffbbd1b0d59b5ca60dc7d98cc6029062830011b2f4ce9dc08ad9df9d45, .pdca/gh-issue-3/rv1/check-reports/check-1.md sha256 26ac26d6331329243e9904a8505472a915855865f0c23273e8b910f71c4d954a, .pdca/gh-issue-3/rv1/check-reports/check-2.md sha256 64b2c6d66bea5ad37ec6669d51af9c5547762817398bf6c31a0f2b7dfb2f0ea3
2026-12-10T17:52:57Z | ACT | revision r1 | attempt n1 | authorized autocommit done after accepted CHECK (C-05 met): staged only the 4 item-3 owned product files, commit c829aad25a2f73347cc33ac7dd907c74ada67576 subject Fix MySQL/MariaDB display-width type lookup (#3), 4 files 146+/8− vs baseline 457c983a2ecf98dc7c9a0013d9525eaf0c1029ba; git status --porcelain shows no product changes, .pdca/ untracked/ignored, no push; ACT stays open pending retrospective | .pdca/status/gh-issue-3-1.md §Git state, git show --stat --oneline -1 HEAD c829aad
2026-12-10T17:54:19Z | ACT | revision r1 | attempt n1 | ACT retrospective handoff packaged content-addressed (check_handoff.py retrospective; complete check.md + act.md Retrospective contract inlined, brief with plan/CHECK pins, commit and evidence pointers; .sha256 sidecar verified sha256sum -c OK); ACT stays open, retrospective pending, item not done | .pdca/gh-issue-3/rv1/retrospective-handoff.5df599748e2450d29d69c5acfbf386087f6238045ff17c6710539fc3f0b94f0b.md sha256 5df599748e2450d29d69c5acfbf386087f6238045ff17c6710539fc3f0b94f0b
2026-12-10T17:56:21Z | ACT | revision r1 | attempt n1 | ACT retrospective recorded verbatim in Lessons learned; ACT closed, outcome EXIT accepted (CHECK accepted report 3, C-05 met by commit c829aad25a2f73347cc33ac7dd907c74ada67576 referencing #3, owned files only, no push); no product changes in this finalization | .pdca/status/gh-issue-3-1.md §ACT record, §Lessons learned, .pdca/gh-issue-3/rv1/check-reports/check-3.md sha256 fb78f9ffbbd1b0d59b5ca60dc7d98cc6029062830011b2f4ce9dc08ad9df9d45
