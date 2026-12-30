---
name: implement
description: "Plans and then implements a change described by the user: prepares git, gathers the requirements and settles their gaps with the user, writes the plan, delegates the code to a subagent, and runs the review."
disable-model-invocation: true
---

Input: a plain description of the change.

---

## Purpose

Given a plain description of the change - plan it and then implement it. The plan must be grounded in *all* available context: the requirement text, the comments, the codebase, the repo docs. Gathering that context and settling what it leaves open is the first step.

## Run folder

Everything this skill saves goes in `~/.claude/implement/<change title>/` - outside the worktree, so a saved file never dirties it. It holds one `trace-<area>.md` per analysis subagent, `requirements.md` and `plan.md`.

## Fixed configuration

| Setting | Value |
|---|---|
| Code and docs analysis | Delegated to multiple `general-purpose` subagents, `model: "opus"`, `effort: "medium"` - one per area, and no two areas share a file |
| Plan synthesis | Main agent, never delegated |
| File lookup - where something is, what references it | Delegated to a `general-purpose` subagent, `model: "haiku"`, `effort: "medium"` |
| Code execution | Delegated to one `general-purpose` subagent, `model: "sonnet"` (`"haiku"` when every plan step is a rename, boilerplate, a simple unit test or a doc edit), `effort: "low"`, continued with `SendMessage` for each later plan step. A step that fails the build or the tests goes to a fresh subagent of the same model at `effort: "high"` |
| Review | Delegated to `general-purpose` subagents (one per review skill the diff calls for, plus one for the guidelines - see the review round in Step 4), `model: "opus"`, `effort: "high"` |

## Rules that apply to every step

- **Keep it clean** - Do not paste repo files into briefs. The project `CLAUDE.md` and the files it imports are already in every agent's context, so never restate them - cite the section. For anything else, the saved requirements included, give *paths plus one line on why the file matters* and tell the subagent to read them. Hand searching to subagents rather than grepping in the main thread, and read whole files only when a subagent's report or trace is not enough.
- **Search the sources before asking.** A question carries a proposed answer and its evidence when the sources give one. A question with no proposal is allowed only after the search found none - a question asked without searching hands back work this skill could have done.
- **Do not invent a gap to have one.** Nothing open is a valid result, and saying so takes one line. Drop the gap when the reply shows it was never one.

## Major decisions

The user makes every major decision. A decision is major when it changes any of these:
- which project owns a responsibility
- dependencies between projects, or packages
- API, file format or database schema
- a codebase-wide pattern
- security or performance limits

All else is minor.

If the code or docs already do it one way, follow that and cite the file in the plan. Ask only when a major decision has no precedent or departs from one.

## Progress checklist

Keep this list current as the run proceeds. Do not print it to the user - a status dump is filler.

```
- [ ] Step 1: worktree ready, main up to date
- [ ] Step 2: requirements gathered
- [ ] Step 3: the plan's open questions answered, plan.md written
- [ ] Step 4: steps confirmed by the user, feature branch created if there is more than one
- [ ] Step 4: code written, build green, unit tests green, review round done
```

## Step 1 - Git prep

On any failure or unexpected state report what was found, stop and wait for the user to confirm before continuing. Do not "fix" a dirty tree, do not stash, do not force.

1. Current worktree must be clean: `git status --porcelain` returns nothing. Untracked files count as dirty.
2. `git fetch origin main`.
3. Update the local `main` ref:
   - `git worktree list --porcelain` - find whether `main` is checked out in another worktree (in this repo it normally is, at `../main`).
   - If it is: that tree must be clean (`git -C <path> status --porcelain` empty) - stop if not - then `git -C <path> merge --ff-only origin/main`. Stop if the fast-forward is refused.
   - If it is not checked out anywhere: `git fetch origin main:main`.
4. Confirm `git merge-base --is-ancestor origin/main main` exits 0: every remote commit is in local `main`. Local commits not yet pushed are fine. Stop if not.

## Step 2 - Gather the requirements

Organize initial list of requirements.

1. Analyse the docs and the code - identify documentation, standards or readme files that bear on each requirement from the list. Do thorough analysis what the code does today in the area the requirement touches, plus the tests that cover it, the consumers of any DTO or contract it touches, and migrations, returning a table of `path | behaviour today | which part of the requirement it bears on`. The question is what the behaviour is now, not what should change. One subagent per area, and no two areas share a file. Each writes its table to `trace-<area>.md` in the run folder and reports the path and what it did not find.

When the reports come back, read the trace files and spot-check the two or three files the gaps depend on most. If a trace does not match the code, re-run the search with a narrower question rather than trusting it. Read further only where a gap needs detail the traces do not give.

2. List the gaps

What the requirements, and code or docs do not settle:
- a sentence that reads two ways;
- two statements that contradict each other;
- an expected value named nowhere - a message, a status, a boundary, what a second run of the same input does, which states must stay untouched;
- a requirement the code contradicts, where the code is open. The business intent is the requirement and the described mechanics are design space, so a mechanic the code refutes is a gap in the mechanics, not in the intent.

A requirement that defers to behaviour already in the system is settled by that deferral and is not a gap. It names no new value, and the wording it needs comes from wherever that existing behaviour is already written down, never from the user. Asking the user to name a value the requirement deliberately left to the system is the failure this paragraph exists to stop.

3. Find answers

Try to find an answer for every gap first. A source - code, test or doc - that plainly settles a gap closes it: take the value, cite the file and do not ask. Only a gap the sources leave open goes to the user, with a proposal when the sources point to one. One pass, all gaps together - no second sweep for a value the first pass did not find, no wider search, no further subagent. The user answers in one line what a long hunt would not find at all. Each proposal must be grounded in sound reasoning. Failing to identify a valid proposal is an accepted result - the user can provide decision without being presented a proposal.

4. Ask the user

Every gap the sources leave open. Wait for the answer.

A pick between the readings offered is an answer; no reply is not. A reply that is not a pick - a question back, a challenge to the question, a correction - is answered first, in one line, before anything else leaves this skill; never send the next gap's question in place of that answer.

5. Re-check each answer against the sources of the identified gap. An answer a source contradicts is a new gap: raise it once. Repeat until nothing is unresolved.

6. Save and hand back

Write `requirements.md` in the run folder - the whole point is that a later run, or a subagent, reads it instead of repeating this:

```markdown
---
requirement: <the user's description, verbatim>
title: <title>
generated_at: <ISO 8601>
---

## Acceptance criteria
<one line per criterion, `AC<n> - <the criterion, verbatim>`, or "none">

## Identifiers

## Docs and decisions

## Codebase trace
<the trace file paths, one per line - the tables stay in those files>

## Gaps
| gap | answer | source |
|---|---|---|
```

Then give the user the compact list - each gap, its answer, and the file that settled it or stood behind the proposal, or "nothing in the sources" - and the path to `requirements.md`.

Treat an answer as requirement text from here on - a legitimate source, and one that now exists on disk, so a brief can point a subagent at the file instead of pasting it.

## Step 3 - Write the plan

Write the plan yourself, from `requirements.md`, the trace files and the docs its "Docs and decisions" section names. The answers in its "Gaps" table override the user's description wherever they differ. Do not repeat the analysis of Step 2; open a file only for detail the traces do not give.

**Open questions.** Planning can raise a question Step 2 did not: a business decision that no code, test, doc or `requirements.md` entry settles, or a major decision that has no precedent or departs from one. Settle each through Step 2, sub-steps 3 to 5, and add it to the "Gaps" table. For a major decision only a precedent is an answer (see "Major decisions"); never pick one yourself. The finished plan carries no open question.

Write the plan to `plan.md` in the run folder, with file paths relative to the repo root and these sections:

1. Summary - what changes, in one paragraph
2. Scope - in-scope / out-of-scope, explicit
3. Affected files - table with full paths, layer, change type (add/edit/delete), 1-line purpose; DI and config included
4. Implementation steps - ordered, each with file refs (`path:line`), pseudocode or code sketches where helpful
5. Data / DB changes - migrations, seed data (or "none")
6. Tests - new unit tests (with method names following the convention), updated tests, existing Playwright specs at risk. Do not propose new Playwright specs.
7. Rollout / Risks - deployment order, backwards compatibility, feature flags if needed
8. References - ADR paths, related PRs

Break the work into steps that stand on their own: each one builds, leaves the unit tests green, and is reviewable by itself. A step is a logical split of the solution, not of the code. Give each step a one-line title, the files it touches, and a short lowercase commit message with no task number. Order them so no step depends on a later one.

Every step follows every section of `GUIDELINES.md`. A step that cannot follow a rule is an open question: name the section and rule and say why.

## Step 4 - Implementation

Implementation does not start until all gaps and open questions are settled.
Run the steps in order. Minor decisions are yours; don't ask.

There are no changes outside the plan. If the plan must change, stop and return to Step 3: settle the new open questions and update `plan.md`, then resume the work. Only new major decisions go to the user. Tell the code execution subagent to stop and report when its step needs such a change.

Before the first step, show the user the full list of steps with commit messages as numbered list items. The user might ask to refine the list of steps, split or merge. Wait until the user confirms the list. A plan with a single step is valid - run it as one step and do not split it further.

**Feature branch.** Only when the confirmed list has more than one step, run `git switch -c feature/<task-name> main` before any code is written; `<task-name>` is the change title in kebab-case. If the command fails or the branch already exists, report it, stop and wait for the user. With a single step stay on the current branch. Decide this once, before the first step.

When the branch is created, the unit tests and the review round do not run per plan step. They run once, as the last step (see "Last step on a feature branch"); show it as the last item of every list of steps.

**Per plan step.** Start one code execution subagent for the first plan step and send it each later step with `SendMessage`, so it does not read the same files again; start a fresh one only when it cannot be continued. Give it one plan step at a time - never the whole plan - and after it finishes a step: build and, without a feature branch, run the affected unit tests. If either fails, start a fresh subagent at `effort: "high"` (`SendMessage` cannot raise the effort), give it the plan step and the failure output, and have it correct the code in place; the next plan step goes back to the first subagent, with the list of files changed since it stopped. Once green, run the review round (without a feature branch only), then give the user a short lowercase commit message for that step - no task number, no prefix, one line - followed by the remaining steps as a numbered list of their commit messages, or "no steps remaining" after the last one - and stop. Do not commit, stash, stage or unstage; the user reviews the diff and commits it themselves. If they ask for adjustments instead, apply them, repeat the same checks and give the message again, then wait for the user to approve. Repeat until the user confirms the step is committed; start the next step only then.

**Last step on a feature branch.** Starts once the user confirms the last plan step is committed. Run the unit tests affected by any plan step; if any fail, start one fresh subagent at `effort: "high"`, give it the output of all failures and have it correct them all. Once green, run the review round on the whole branch: `git diff main...HEAD` plus the uncommitted corrections. Give every review subagent that scope, because the plan steps are already committed. If this step changed code, give the user a commit message for it and stop, as after a plan step; if not, report that the tests and the review passed with no changes.

Fix every build or test failure before continuing. Report the actual command output - never claim a pass you did not observe.

**Review round.** Launch one subagent each for `/simplify`, `/code-review` and the guidelines, and one for `/security-review` only when the diff touches an endpoint, authentication or authorization, a query or the parsing of input. Run `/code-review medium` for a diff under about 300 changed lines and `/code-review high` above it. The guidelines subagent checks the whole diff against every section of `GUIDELINES.md` and reports each violation as section and rule, `path:line` and one line on what breaks it; it reports nothing else. `/simplify` edits on its own, so hold it to the plan's scope - revert any edit it made to a file the plan does not name. `/code-review`, `/security-review` and the guidelines subagent only report. Apply a fix that fits the plan. If it doesn't fit, return to Step 3. Fix every guideline violation; only the user can waive one. If the review round changed code, rebuild and rerun the unit tests and fix any failure, so no unverified change is handed back. Then run the guideline check on the lines the fixes changed, and repeat until it finds no violations; do not rerun the other reviews. Move on once build and tests are green and nothing is waiting on the user.

