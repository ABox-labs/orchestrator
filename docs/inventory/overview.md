# Overview

This page is the input for the domain model of the new orchestrator repository. Ten agents each documented one module of the current project, from the code, the git history, the PRs, the docs and the local session transcripts. An eleventh agent measured two real runs from the real store (read-only). I checked the main claims against the code.

Limits of the sources: the sessions that built most modules ran on the first computer. Their transcripts are not here, so the history comes from git, `docs/plan.md`, `docs/decisions.md` and the PRs.

## Module map

```mermaid
flowchart LR
  U([User]) --> UI["UI and tray"]
  U --> CLI["CLI and setup"]
  U --> APP["Claude Code app"]
  APP --> PL["Plugin, skills, agents"]
  PL --> ST[("Store and event stream")]
  CLI --> ST
  UI --> API["HTTP API"]
  API --> ST
  ST -.-> NO[("Notion backend")]
  SUP["Supervisor"] --> ST
  SUP --> LC["Sessions and lifecycle"]
  SUP --> MSG["Messages and delivery"]
  SUP --> Q["Questions and policy"]
  SUP --> WF["Workflows and runs"]
  SUP --> PR["Providers"]
  PR --> APP
```

| Tab | Module | State in one line |
|---|---|---|
| Evidence | Two real runs (O1 and O3) | 153 prompts to the O3 root; 30 % had no new fact |
| Store | Store and event stream | Messages use the stream; lifecycle state stays in side files |
| Lifecycle | Sessions, lease, archive | 5 of 13 archive attempts worked on the first call |
| Messages | Envelopes, notices, delivery | One model turn for each envelope; many notices repeat known facts |
| Questions | Questions, policy, defaults, stacks | The default timer failed in real use and is now off |
| Workflows | Runs and templates | Runs never ran in real use; the template system is solid |
| Plugin | Hooks, MCP tools, skills, agents | Most of the workflow lives in prompts, not in code |
| Providers | Claude Code app, CLI, cloud | The app decides which spawn and archive paths work |
| CLI and setup | `orch`, install, settings | The worst permission cause is fixed; some causes remain |
| Notion and API | Remote store backends | Tested, but no real remote session used them |
| UI and tray | Web UI, tray, voice, Android | The V2 UI restart stopped at step 2 of 4 |

## The 8 concerns of the user, with the evidence

| # | Concern | What the evidence shows | Main cause | Tabs |
|---|---|---|---|---|
| 1 | Default policy values | Low was 60 s, medium 600 s. The policy answered 3 questions within 2 min 21 s, one while the user still asked about it. All 3 final user decisions were the opposite of the default. The real store now has all timeouts off | The timer starts at the ask time and never pauses. The supervisor reads the policy only at start | Questions, Evidence |
| 2 | Too many messages, low value | O3 root: 153 prompts, 62 % not from the user, 46 with no new fact (16 "Question closed", 16 app "finished a turn", 6 responding flaps, 5 "is archived", 3 duplicates) | Each envelope starts one model turn. `FollowQuestions` sends "Question closed" to the parent also when the parent sent the answer (`Supervisor.cs:137`) | Messages, Evidence |
| 3 | Question order | FIFO lives only in the memory of the root, not in code. 16 of 21 O3 questions were approvals. Children also asked decisions in `blocked` reports, outside the queue | No question queue in the domain. Each question reaches the root as its own turn | Questions |
| 4 | Policy setup at start | One `policy.json` for the whole store. The session setting `permissions.mode` (`auto`, `bypass`) is stored but no code reads it | Policy is global, not per run | Questions, CLI and setup |
| 5 | Permission prompts | 53 of 54 refusals came before the settings fix of 2026-11-30 (PR #115). Some remain: Remote Control off before each archive, folder trust, compound git commands, the auto mode classifier on `archive_session` and `orch merge` | `claude -p` turns had no mode. The app and auto mode refuse some calls whatever the rules say | CLI and setup, Providers |
| 6 | Spawn and archive | 5 of 13 archive attempts worked at once. The store and the app disagree for 5 sessions (R1 to R3, D1, U2). `start_session` refuses over Remote Control | The app archive exists only as a model tool in a live app turn. Code can only send a notice and wait | Lifecycle, Providers |
| 7 | Open questions after a done item | Questions came as a short list with no context; the user had to ask to go through them | No rule for what follows a done item | Questions, Plugin |
| 8 | Archive blocked by default PRs | One run made 18 stacked default PRs (#84 to #102). The user merged all of them in one batch (PR #112) | The stacked-PR review flow does not match how the user reviews | Questions |

## Cross-cutting findings

1. **Bookkeeping lives in prompts.** Status blocks, closed questions, archive, Remote Control, sidebar groups and review steps go to a model as text. Code then waits for the model. This is the main cause of concerns 2, 6 and 7.
2. **The app is a partner with its own rules.** Spawn, archive and Remote Control work only in some kinds of turn. A new design must model the app as an external party with known refusals, not as a function call.
3. **The design and the code drifted.** The `IProvider` of the code has no `Create`, `Archive` or `Caps`, unlike the design. `permissions.mode` is not read. Workflow runs do not keep their definition version. Several docs are stale.
4. **Three places check the same rules.** The MCP input schema, the plugin TypeScript and the C# `EventStream` each check the envelopes.
5. **Some parts are worth keeping.** These are the template system (schema, render, example for each message kind), the `IStoreTransport` seam with one contract test suite for Local, Http and Notion, the lease and heartbeat model, and the first-answer-wins claim.

## Corrections to earlier claims

- The normal supervisor turn uses `--setting-sources user`. It drops the project rules, not the user rules. Only the dev path with `--plugin-dir` drops the user rules (`ClaudeCodeProvider.cs:40`).
- The FIFO question queue is not in a skill or in code. It is only a memory note of the root.

## Next steps

1. Read `handover.md` and `versions.md` in the `abox-labs/orchestrator` repository.
2. Write the domain model, then the use cases, then the API.
