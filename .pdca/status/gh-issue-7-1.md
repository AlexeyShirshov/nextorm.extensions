# Cycle status: gh-issue-7 / cycle 1

## Current state

- task: `gh-issue-7` · form: `cycle` · specialized skill: `pdca-dotnet`
- mode: `autonomous`
- cycle: `N=1` · revision: `r=1` · attempt: `n=2/3`
- scope: issue #7 update to `odata-models` — preserve CSDL keys, entity-set names and decimal facets in generated C#, valid empty CSDL generates header-only source; bounded to `src/Generators/Nextorm.Generators.OData/ODataModelGenerator.cs`, `tests/ODataSmoke` fixtures and program, generator README (+ scaffold docs if applicable), and the PDCA record · status path: `.pdca/status/gh-issue-7-1.md`
- evidence_root: `.pdca/gh-issue-7-1/rv1/` · baseline_ref: `dd387ff6dec5deab901e843901f73feeef232fd5`
- goal: generated C# preserves CSDL keys, entity-set names, and decimal facets as specified by issue #7, and valid empty CSDL generates header-only source — §PLAN record and §Original task are authoritative
- phase: `ACT` · record: `completed` · outcome: `EXIT accepted` (CHECK-2 `accepted`, A1–A6 + D1–D4 met; product commit `b6d2b8b50e1509534c5a55ee590e1dac62172756`, status commit `699964984da80a433e2262da377f0b8fb9915e73`, no push; retrospective recorded verbatim in §Lessons learned)
- plan_state: `ready` — PLAN r1 persisted (pin in §PLAN record); compatibility mode `backward-compatible` outside the behavior changes explicitly requested by issue #7, which authorizes the corresponding `ODataSmoke` fixture/program updates (not weakening existing refusals); baseline `tests/ODataSmoke` at `dd387ff`
- source: GitHub issue AlexeyShirshov/nextorm.extensions#7 (verified `OPEN` at DO start, read-only `gh issue view`, no comment/closure) · context refs: `.pdca/gh-issue-7-1/rv1/issue-7.json`, `.pdca/gh-issue-7-1/rv1/plan-r1.md`
- criteria: `A1`–`A6`, `D1`–`D4` — exact text in §PLAN record `r1` (source: `.pdca/gh-issue-7-1/rv1/plan-r1.md`), not retyped here

## Original task

Issue #7 «OData scaffold (odata-models): preserve CSDL keys, entity sets and decimal facets in generated models» — complete persisted original: `.pdca/gh-issue-7-1/rv1/issue-7.json` (sha256 `e169fc9c94e2191bcf3700dfef647e489e04e21ef48ce1db28905ed27cce3623`) · https://github.com/AlexeyShirshov/nextorm.extensions/issues/7

Dispatch verbatim key refs: Repo `/home/alex/sources/nextorm.extensions`; gaps in `src/Generators/Nextorm.Generators.OData/ODataModelGenerator.cs`: `<Key>`, `EntityContainer`/`EntitySet`, decimal `Precision`/`Scale`, empty-doc refusal; out of scope: nextorm.odata `EnumType/@UnderlyingType`, EDM→CLR widening unchanged; owned areas: that generator source, `tests/ODataSmoke/Metadata.xml` + `Models.g.cs` + `Program.cs`, generator README (+ scaffold docs if applicable), `.pdca` evidence/status; authorization: autonomous, auto-commit ONLY after accepted CHECK (product-only commit + status-only commit, messages reference `(#7)`, no push); hard limits: no push/PR/merge/issue close-comment/other-repo/NuGet/CI; verify `NextORM.Core.DecimalPrecisionAttribute (precision, scale)` in actually-consumed published Nextorm 1.1.6 before emitting, use only the published shape, absent → record blocker precisely.

## PLAN record

### r1

- path: `.pdca/gh-issue-7-1/rv1/plan-r1.md`
- sha256: `edb250e820973c69f233bedfefe337fa3b4b9656672dacffda1d55f0a4c3f204`
- source: pdca-planner, session `ses_d86f08017ffefY4NP0OWuSvKd2`, state completed (per DO dispatch); recorded as returned in the dispatch, persisted verbatim above

## Approval record

`not applicable: autonomous mode`

## DO result

Candidate ready for re-CHECK (corrective attempt `n=2/3`, `N=1`, `r=1`; no verdict/PASS/STOP, no commit/push in DO). DO reports: attempt 1 `.pdca/gh-issue-7-1/rv1/do-report.md` (history), attempt 2 `.pdca/gh-issue-7-1/rv1/do-report-n2.md`.

Attempt-2 corrective summary (supersedes the attempt-1 summary below where they differ; generator gate/baseline facts unchanged):

- **Scope fix (blocking CHECK-1 defect):** `tests/ODataSmoke/ODataSmoke.csproj` reverted to baseline (attempt-1 `Nextorm` PackageReference removed; file absent from diff vs `dd387ff`). The compiled `Models.g.cs` fixture now uses only BCL DataAnnotations (`[Key]`/`[Table]`); decimal-facet emission is asserted on generated text by owned Program probes. Attempt-1-only faceted fixture properties (`Line.Amount`/`Tax`) removed from `Metadata.xml` (never baseline); facet-less `Fee` remains. Test diffs vs baseline remain additions-only (zero deleted lines: Program +195/−0, Models +17/−0, Metadata +14/−0).
- **D1 ordering fix:** key properties emitted first in CSDL `<PropertyRef>` order, remaining members in declaration order (README updated); reversed-declaration probe red rc=134 (`attempts/2/run10-red-net10.log`) → green rc=0.
- **Evidence-gap closure (attempts/2/):** green runs bound without `--no-build` (`dotnet run` build+run, net10/net11 rc=0, `run11-*`); key/set discrimination probes (inherited `Item.Id` only, exact-type counting, zero/one/multi, set-name literal `Ord"ers\X` → `"Ord\u0022ers\u005cX"`); decimal endpoints (1,0)/(38,38)/(38,0)/(5,0) accepted + retained invalid refusals naming the property; mapping-table in-place diff rc=0 (`run13-mapping-compare.log`); README observation of both files (`run14-readme-probe.log`); scaffold warnaserror + CI diff rc=0 (`run12-*`).
- **Candidate:** 6 owned files, 387 insertions / 5 deletions vs baseline; csproj unchanged. Handoff: `.pdca/gh-issue-7-1/rv1/check-handoff-n2.md` sha256 `5b0e8dae1ffaa6569a4d549c0ae9f3b2e952415db0a714047f59d7b57295e99a` (+ `check-handoff-n2.md.sha256` receipt, `sha256sum -c` rc=0); producer `opencode-go/muse-ember-1.1-free`, judge `openai/gpt-6.2-sol` per driver (distinct).

- Baseline verified at DO start: HEAD `dd387ff6dec5deab901e843901f73feeef232fd5` on `main`, `git status --porcelain` clean, `origin/main` == HEAD (0/0), issue #7 `OPEN` (read-only).
- Published-contract gate **passed** before any product change: nuget.org index lists `Nextorm 1.1.6`; consumed cache nupkg sha256 `ec6825be5a175faf9bdd675c358fa05569977990d6d99e335ca1355f29241cdf`; net10/net11 XML docs expose `NextORM.Core.DecimalPrecisionAttribute.#ctor(Int32,Int32)`; dll symbol present read-only — evidence `.pdca/gh-issue-7-1/rv1/attempts/1/gate/`.
- Fix `src/Generators/Nextorm.Generators.OData/ODataModelGenerator.cs`: entity-set map across schemas (alias-expanded, per referenced type itself) with `[Table]` iff exactly one set; `<Key>`/`<PropertyRef>` in CSDL order with `[Key]` on declaring properties (undeclared/duplicate refs refuse); decimal facets for effective `Edm.Decimal` (direct or TypeDefinition-over-Decimal) — `Precision` required, `Scale` default 0, domain 1–38 / 0–precision, violations refuse naming the property; valid zero-type documents return header-only source. Mapping table and existing refusals unchanged.
- Tests: `Metadata.xml` +16/−0 (`Line` composite key + decimal facets, keyless `Tag`, two sets for `Line`); `Models.g.cs` +21/−0 (attributes only added); `Program.cs` +119/−0 (all baseline probes verbatim + appended issue-#7 probes); `ODataSmoke.csproj` +1/−0 (`Nextorm` 1.1.6 package reference so the compiled fixture resolves the emitted attribute — flagged for CHECK). Zero deleted test lines vs baseline (in-place comparison in CHECK handoff). READMEs updated (generator + scaffold).
- Runs (evidence `.pdca/gh-issue-7-1/rv1/attempts/1/`, all `DOTNET_GCHeapHardLimit=0x80000000 DOTNET_gcServer=0 timeout 600`): baseline build/smoke rc=0 both TFMs (`run00-*`); RED rc=134 at fixture compare with scaffold diff showing exactly the 7 missing attribute lines (`run01-red-net10.log`, `run01-red-diff.log`); GREEN build rc=0 (`run02-green-build.log`), smoke net10/net11 rc=0 (`run02-green-net10.log`, `run02-green-net11.log`), scaffold warnaserror build rc=0 + CI-form diff byte-identical rc=0 (`run03-*`), NuGet-audit build rc=0 (`run04-build-audit.log`).
- CHECK handoff packaged: `.pdca/gh-issue-7-1/rv1/check-handoff.md` sha256 `3d838991bd9f771d3ec7a653ce8e82bbc45502eb02af075c91873b0439322013` (+ `.sha256` receipt verified `sha256sum -c` rc=0); producer binding `opencode-go/muse-ember-1.1-free`, judge binding not supplied in DO brief (driver to confirm distinct models at dispatch).

## CHECK record

CHECK-1 (attempt `n=1/3`): verdict `not accepted`, route `CHECK → DO` (pdca-check, binding `openai/gpt-6.2-sol` distinct from producer `opencode-go/muse-ember-1.1-free` — independence holds, per driver dispatch). Blocking finding: `tests/ODataSmoke/ODataSmoke.csproj` PackageReference is outside the PLAN-owned file list — scope violation, must be removed within contract or STOP-via-DO→ACT for authorization. Receipt reconciliation: dispatched receipt name `check-handoff.md.sha256` absent; actual receipt is `.pdca/gh-issue-7-1/rv1/check-handoff.sha256` naming digest `3d838991bd9f771d3ec7a653ce8e82bbc45502eb02af075c91873b0439322013` (verified `sha256sum -c` rc=0 in attempt 1). Evidence-only gaps (not defects): smoke artifact binding (`--no-build` runs), key/set discrimination reporting, decimal endpoints/mapping comparison, README observation. Corrective attempt `n=2/3` candidate ready; re-CHECK pending on handoff `.pdca/gh-issue-7-1/rv1/check-handoff-n2.md` sha256 `5b0e8dae1ffaa6569a4d549c0ae9f3b2e952415db0a714047f59d7b57295e99a`; see §DO result / Progress log.

CHECK-2 (attempt `n=2/3`, re-CHECK of the attempt-2 candidate): verdict `accepted`, route `CHECK → ACT` (pdca-check, binding `openai/gpt-6.2-sol` distinct from producer `opencode-go/muse-ember-1.1-free`). Matrix: `A1`–`A6` + `D1`–`D4` all `met` (run11 red 134→green 0 net10/net11, run12 scaffold diff 0, run13 mapping-table diff 0, run14 README probe); ownership violation resolved (csproj unchanged vs baseline, 6 owned files, zero deleted baseline lines). Stated limit: the compiled fixture does not compile faceted output against Nextorm — emission established via output assertions plus the verified published 1.1.6 API. No separate pinned CHECK report file was supplied; verdict recorded as returned via driver dispatch. Counters `N=1`, `r=1`, `n=2/3` unchanged.

## ACT record

`EXIT accepted` — final ACT closure (retrospective recorded verbatim in §Lessons learned, source handoff `.pdca/gh-issue-7-1/rv1/retrospective-handoff.md` sha256 `e39d2519049b7f6b7cdeea312799542dd5d790c283b5dc58aecfa6e7c0bedee6`): CHECK-2 `accepted` (A1–A6 + D1–D4 met), product commit `b6d2b8b50e1509534c5a55ee590e1dac62172756` (6 owned files, 387+/5−, references (#7)), status commit `699964984da80a433e2262da377f0b8fb9915e73`; this closure edit is committed in a second status-only commit containing only this file (SHA reported to the driver, not self-referenced); record `completed`, counters `N=1`, `r=1`, `n=2/3` unchanged; no product/test changes in this closure round; no push/PR/merge/issue write.

## Lessons learned

### Lessons learned — gh-issue-7, N=1, r=1, n=2/3

1. **Scope and dependencies.** Checking the published Nextorm 1.1.6 API before implementation established the attribute’s constructor without upstream work. Adding the dependency to `ODataSmoke.csproj` nevertheless crossed the file-ownership boundary and caused a corrective attempt. Next time, compare the proposed fixture and dependency changes against the owned-file list before editing. Here, asserting the generator’s output separately from verifying the published API kept the proof within scope. Evidence: `attempts/1/gate/`, `do-report-n2.md`, and status §CHECK record.
2. **Regression design.** A fixture whose property declaration order matches `<PropertyRef>` order cannot distinguish which order the generator follows. Reversing the two orders exposed a real defect: `run10-red-net10.log` failed at that assertion, and the `run11` build-and-run commands passed on both target frameworks. Next time, start with inputs that distinguish the required behavior from the likely wrong behavior, and record which build the smoke run actually executed.
3. **Evidence traceability.** Attempt 2 made the unchanged mapping table and README claims directly inspectable through focused observations (`run13` and `run14`). The first handoff’s receipt filename mismatch required reconciliation, and no standalone pinned CHECK reports were supplied. Next time, record the actual receipt filename and retain the exact CHECK returns alongside the logs. In this cycle’s summary, the red key-order run is `run10`; `run11` is green.

**Limits:** The final smoke fixture did not compile faceted output against Nextorm; the evidence was executed output assertions plus the published API check. The cycle exercised the generator and CLI offline, not a live OData service round-trip. This retrospective adds no verification.

**Retrospective analysis complete.**

## Revision history

`2026-12-15T09:40:39Z | r0 → r1 | PLAN r1 persisted, plan_state=ready, attempt n=0 at PLAN; DO attempt n=1/3 started under r1`

## Defect history

issue7-dropped-key-tableset-decimalfacets-emptyrefusal | r1 attempt 1 (run01 red rc=134, diff = 7 missing attribute lines) | 1 fix applied (generator parse+emit in ODataModelGenerator.cs) | `.pdca/gh-issue-7-1/rv1/attempts/1/run01-red-net10.log`, `run01-red-diff.log`; green `run02-green-net10.log`/`run02-green-net11.log`, `run03-green-scaffold-diff.log`; re-verified attempt 2 `attempts/2/run11-green-net10.log` | no recurrence in attempt 1/2 green runs
issue7-scoped-csproj-packagereference | r1 CHECK-1 on attempt 1 (blocking: ODataSmoke.csproj outside PLAN-owned files) | 1 fix applied attempt 2 (csproj reverted byte-identical to baseline; facet coverage via Program text probes) | `attempts/2/run10-red-build.log` + `run11-green-build.log` rc=0 with no package reference; `git diff dd387ff` absent for csproj | no recurrence in attempt 2
issue7-key-propertyref-order | r1 attempt 2 evidence gap (run10 red rc=134 at reversed-declaration probe) | 1 fix applied (key properties emitted in PropertyRef order, ahead of other members) | `.pdca/gh-issue-7-1/rv1/attempts/2/run10-red-net10.log`; green `run11-green-net10.log`/`run11-green-net11.log` | no recurrence in attempt 2 green runs

## Changed files

- `src/Generators/Nextorm.Generators.OData/ODataModelGenerator.cs` → entity-set map + `[Table]` (exactly-one rule), `[Key]` from `<Key>`/`<PropertyRef>` with key properties emitted in PropertyRef order, decimal-precision facets with domain refusals, header-only empty documents (+121/−5; attempt-2 ordering change included)
- `tests/ODataSmoke/Metadata.xml` → `Line` (composite key, facet-less `Fee`) + keyless `Tag` + second `Line` entity set (+14/−0; attempt-1 faceted fixture properties removed, never baseline)
- `tests/ODataSmoke/Models.g.cs` → regenerated expected output with `[Key]`/`[Table]` only (no NextORM reference needed) (+17/−0)
- `tests/ODataSmoke/Program.cs` → appended issue-#7 + attempt-2 discrimination/endpoint probes; baseline probes verbatim (+195/−0)
- `tests/ODataSmoke/ODataSmoke.csproj` → **unchanged vs baseline** (attempt-1 PackageReference reverted per CHECK-1; not in diff)
- `src/Generators/Nextorm.Generators.OData/README.md` → attribute mapping, set-cardinality rule, key emission order, empty-document choice (+33/−0)
- `src/Tools/Nextorm.Scaffold/README.md` → `odata-models` attribute note (+7/−0)
- `.pdca/gh-issue-7-1/rv1/plan-r1.md` → PLAN r1 persisted verbatim (evidence only, not product)
- `.pdca/gh-issue-7-1/rv1/issue-7.json` → issue #7 original fetched read-only at DO start (evidence only, not product)
- `.pdca/gh-issue-7-1/rv1/do-report.md`, `.pdca/gh-issue-7-1/rv1/do-report-n2.md`, `.pdca/gh-issue-7-1/rv1/check-handoff.md` (+ actual receipt `check-handoff.sha256`), `.pdca/gh-issue-7-1/rv1/check-handoff-n2.md` (+ `check-handoff-n2.md.sha256` receipt) → DO reports and CHECK handoffs (evidence only, not product)
- `.pdca/gh-issue-7-1/rv1/attempts/1/` → gate evidence + run00–run04 logs and scaffold outputs (attempt-1 candidate history, evidence only, not product)
- `.pdca/gh-issue-7-1/rv1/attempts/2/` → run10–run14 corrective evidence (evidence only, not product)
- `.pdca/status/gh-issue-7-1.md` → this status record
- product commit `b6d2b8b50e1509534c5a55ee590e1dac62172756` (#7) → the 6 owned product files above, committed in ACT after accepted CHECK-2 (no `.pdca/` included, no push)
- `.pdca/gh-issue-7-1/rv1/retrospective-handoff.md` (+ `.sha256` receipt) → ACT retrospective handoff for `pdca-check` (evidence only, not product; ACT open pending it)

## Git state

- status path: `.pdca/status/gh-issue-7-1.md` — created this cycle · untracked (durable on disk, not committed; evidence under `.pdca/gh-issue-7-1/` is git-ignored)
- baseline_ref: `dd387ff6dec5deab901e843901f73feeef232fd5` — verified at DO start: `git rev-parse HEAD` = baseline, branch `main`, `git status --porcelain` empty, `git log --oneline -3` head `dd387ff Fix scheduled schema refresh failures after CPM migration`, `origin/main...HEAD` = `0/0` (no divergence)
- issue state: #7 `OPEN` at DO start (2026-12-15, read-only `gh issue view 7`); no comment, closure or other GitHub write in DO
- same-cycle touched ledger: the 6 owned product files in §Changed files are now committed in the product commit below (`tests/ODataSmoke/ODataSmoke.csproj` byte-identical to baseline after revert, not in any commit); evidence/status under `.pdca/` not in the product commit
- product commit (ACT, after accepted CHECK-2): `b6d2b8b50e1509534c5a55ee590e1dac62172756` `Preserve CSDL keys, entity sets and decimal facets in OData models (#7)` — exactly the 6 owned files (generator, Metadata.xml, Models.g.cs, Program.cs, both READMEs), 387 insertions / 5 deletions vs baseline `dd387ff`; verified via `git diff --cached --name-only` before commit and `git show --stat --oneline -1 HEAD` after; acceptance-time pin (HEAD was still baseline `dd387ff6dec5deab901e843901f73feeef232fd5` on `main` at commit start — no HEAD move)
- status commit (ACT, this recording): only `.pdca/status/gh-issue-7-1.md` staged, message references `(#7)`; created immediately after this write — its SHA/stat are reported to the driver, not self-referenced here (precedent gh-issue-5-2); no push/PR/issue write anywhere in ACT
- ACT closure status commit: this closure edit (retrospective verbatim in §Lessons learned, record `completed`, outcome `EXIT accepted`) is committed in a second status-only commit containing only `.pdca/status/gh-issue-7-1.md` changes since `699964984da80a433e2262da377f0b8fb9915e73`, message references `(#7)`; SHA reported to the driver, not self-referenced; product commit untouched (no amend)

## Progress log

2026-12-15T09:40:39Z | PLAN | revision r1 | attempt n0 | plan ready r=1 (N=1), plan_state=ready, autonomous mode; PLAN pin sha256 edb250e820973c69f233bedfefe337fa3b4b9656672dacffda1d55f0a4c3f204 | .pdca/gh-issue-7-1/rv1/plan-r1.md
2026-12-15T09:40:39Z | DO | revision r1 | attempt n1/3 | DO started attempt 1/3; baseline verified HEAD dd387ff6dec5deab901e843901f73feeef232fd5 clean on main, origin/main equal, issue #7 OPEN read-only; published-contract gate next | .pdca/status/gh-issue-7-1.md
2026-12-15T09:41:21Z | DO | revision r1 | attempt n1/3 | published-contract gate passed pre-change: nuget.org index lists Nextorm 1.1.6, cached 1.1.6 net10/net11 XML docs expose NextORM.Core.DecimalPrecisionAttribute ctor(Int32,Int32), dll strings contain symbol (read-only); no product change yet | .pdca/gh-issue-7-1/rv1/attempts/1/gate/nuget-versions.json, .pdca/gh-issue-7-1/rv1/attempts/1/gate/hashes.log, .pdca/gh-issue-7-1/rv1/attempts/1/gate/xml-net10-excerpt.log
2026-12-15T10:28:33Z | DO | revision r1 | attempt n1/3 | candidate ready for CHECK (no verdict): baseline green rc=0 both TFMs (run00); RED rc=134 with scaffold diff = exactly 7 missing attribute lines (run01); GREEN smoke net10/net11 rc=0, scaffold warnaserror + CI diff rc=0, audit build rc=0 (run02-run04); gate passed; test diffs additions-only vs baseline; no commit/push | .pdca/gh-issue-7-1/rv1/attempts/1/run01-red-diff.log, .pdca/gh-issue-7-1/rv1/attempts/1/run02-green-net10.log, .pdca/gh-issue-7-1/rv1/do-report.md
2026-12-15T10:28:33Z | DO | revision r1 | attempt n1/3 | CHECK handoff packaged (complete check.md + applicable pdca-coder/pdca-dotnet sections inline + cycle brief, end marker present, read back verified); receipt sha256sum -c rc=0; producer opencode-go/muse-ember-1.1-free, judge binding for driver to confirm distinct | .pdca/gh-issue-7-1/rv1/check-handoff.md sha256 3d838991bd9f771d3ec7a653ce8e82bbc45502eb02af075c91873b0439322013
2026-12-15T10:32:20Z | CHECK | revision r1 | attempt n1/3 | CHECK verdict not accepted, route CHECK → DO: blocking scope defect (ODataSmoke.csproj PackageReference outside PLAN-owned files); receipt-name reconciliation (actual .pdca/gh-issue-7-1/rv1/check-handoff.sha256, digest 3d838991… verified); judge binding openai/gpt-6.2-sol distinct from producer; evidence-only gaps recorded (artifact binding, key/set discrimination, decimal endpoints, README observation) | .pdca/status/gh-issue-7-1.md §CHECK record
2026-12-15T10:32:20Z | DO | revision r1 | attempt n2/3 | DO started corrective attempt 2/3 (CHECK→DO): remove csproj scope violation within owned files, close evidence gaps with attempts/2 runs, repackage handoff | .pdca/gh-issue-7-1/rv1/attempts/2/
2026-12-15T10:34:53Z | DO | revision r1 | attempt n2/3 | candidate ready for re-CHECK (no verdict): csproj reverted to baseline (absent from diff), fixture compiles on BCL refs only; red rc=134 at reversed-key probe (run10) → green build+run net10/net11 rc=0 without --no-build (run11), scaffold diff rc=0 (run12), mapping diff rc=0 (run13), README probe rc=0 (run14); test diffs additions-only; no commit/push | .pdca/gh-issue-7-1/rv1/attempts/2/run10-red-net10.log, .pdca/gh-issue-7-1/rv1/attempts/2/run11-green-net10.log, .pdca/gh-issue-7-1/rv1/do-report-n2.md
2026-12-15T10:35:32Z | DO | revision r1 | attempt n2/3 | CHECK handoff n2 packaged (complete check.md + overlay sections inline + attempt-2 brief, end marker present, read back verified); consistent receipt check-handoff-n2.md.sha256 verified sha256sum -c rc=0; producer opencode-go/muse-ember-1.1-free, judge openai/gpt-6.2-sol per driver dispatch | .pdca/gh-issue-7-1/rv1/check-handoff-n2.md sha256 5b0e8dae1ffaa6569a4d549c0ae9f3b2e952415db0a714047f59d7b57295e99a
2026-12-15T10:38:19Z | CHECK | revision r1 | attempt n2/3 | CHECK-2 verdict accepted, route CHECK → ACT: A1–A6 + D1–D4 all met; scope violation resolved (csproj unchanged, 6 owned files); limit noted (fixture does not compile faceted output vs Nextorm — emission via output assertions + verified 1.1.6 API); counters N=1 r=1 n=2/3 unchanged | .pdca/status/gh-issue-7-1.md §CHECK record
2026-12-15T10:38:19Z | ACT | revision r1 | attempt n2/3 | product commit created after accepted CHECK (only the 6 owned files staged, verified cached name-only + show --stat; no .pdca/, no push); retrospective handoff packaged (only act.md §Retrospective verbatim + inputs, receipt verified rc=0); ACT stays open pending retrospective, no EXIT; status-only commit of this file follows this recording (SHA reported to driver) | commit b6d2b8b50e1509534c5a55ee590e1dac62172756, .pdca/gh-issue-7-1/rv1/retrospective-handoff.md sha256 e39d2519049b7f6b7cdeea312799542dd5d790c283b5dc58aecfa6e7c0bedee6
2026-12-15T10:39:54Z | ACT | revision r1 | attempt n2/3 | ACT closed, outcome EXIT accepted: retrospective recorded verbatim in §Lessons learned (source handoff e39d2519… verified), record completed in same write as ACT record + Lessons learned + this closure row; product b6d2b8b50e1509534c5a55ee590e1dac62172756 + status 699964984da80a433e2262da377f0b8fb9915e73 unchanged; no product/test change in closure, no push; second status-only commit of this file follows (SHA reported to driver) | .pdca/status/gh-issue-7-1.md §ACT record, §Lessons learned, .pdca/gh-issue-7-1/rv1/retrospective-handoff.md sha256 e39d2519049b7f6b7cdeea312799542dd5d790c283b5dc58aecfa6e7c0bedee6
