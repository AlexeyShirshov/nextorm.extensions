# Agent instructions — scope guards

## Repository scope is mandatory

- Work only on issues and PRs in this repository (`AlexeyShirshov/nextorm.extensions`) unless the user's instruction explicitly names another repository **and** the exact action to perform there.
- Discussing an upstream dependency, contract, milestone, or version is not authorization to work in that upstream repository.
- Ambiguous phrases such as "add it to 1.1.6", "create a bug in milestone X", or "fix the contract" must never be interpreted as permission to implement changes in another repository.
- Creating a GitHub issue is not authorization to implement it. Creating a branch or worktree is not authorization to push it. Opening a PR is not authorization to merge it.
- Each cross-repository action needs its own explicit authorization: issue creation, implementation, branch/worktree creation, commit, push, PR creation, merge, and issue closure are separate actions.

## External package contracts

- If a ticket in this repository depends on an external package contract, first verify the actually published API: check the package index/feed and inspect the consumed package contents or local cache.
- Use only the published API shape. Do not invent an anticipated API shape and do not implement the upstream contract yourself from this repository's work.
- Never bump a `PackageReference` to a version that does not exist in the selected feed/cache. A milestone name is not a published package version.
- If the required contract is absent from the published package, record that blocker precisely instead of creating the missing contract in another repository.

## Containers

- The container supervisor is `wslc` on the Windows host. Run container work — the `docker …` steps in `scripts/scaffold-upstream.sh` and live-database smokes — through the existing `wslc` containers (server databases for local probes are already running there); a missing local `docker`/`podman` in the WSL session is the expected state, not a blocker. Keep `wslc` credentials private. Use Podman only on explicit request.

## State verification and honesty

- Before acting, check the current GitHub state of the relevant issue/PR (open/closed/merged) and the local/remote divergence. Do not continue work on a closed task.
- An issue being CLOSED and a PR being OPEN are different states; report them separately. A linked PR does not prove the issue is open or closed.
- A plain reference such as `(#4)` does not auto-close an issue. Do not claim a ticket is closed unless its verified state is CLOSED or an intentional closing keyword is used.
- PDCA/status pins refer to exact commit SHAs at acceptance time. If rebasing or integrating changes those SHAs, state that explicitly; never present stale pins as current HEADs.

## Git workflow defaults

- The user pushes and merges himself unless explicitly instructed otherwise for a named repository, branch, and action.
- Do not move the session, create worktrees, create branches, commit, push, open PRs, merge, or close issues in another repository based on inference.
- Keep changes in this repository limited to the named ticket's owned files. Separate product commits and status-record commits clearly.
