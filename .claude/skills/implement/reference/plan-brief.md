# Plan subagent brief

Fill the placeholders and pass the result as the prompt to `Agent({subagent_type: "general-purpose", ...})`.

```
# Goal
<one sentence stating what the user is asking for>

# Read these first
- <requirements.md path> - the settled requirement: the user's description, the gaps and the answers, the doc pointers, the trace file paths; read the docs its "Docs and decisions" section names and the trace files its "Codebase trace" section lists
- <standards or coding guidelines documentation path> - coding standards
- .claude/skills/implement/SKILL.md, section "Major decisions" only - which decisions are the user's

# Requirements clarified with the user
See the "Gaps" table in requirements.md - those answers override the user's description wherever they differ.

# Codebase touchpoints
See the trace files that the "Codebase trace" section of requirements.md lists; the notes below add what they do not cover.
## DI / config impact
<list or "none">
## DB / migration impact
<list or "none">
## Existing Playwright specs that cover this area
<list or "none">

# Your task
Produce a detailed implementation plan with these sections:
1. Summary - what changes, in one paragraph
2. Scope - in-scope / out-of-scope, explicit
3. Affected files - table with full paths, layer, change type (add/edit/delete), 1-line purpose
4. Implementation steps - ordered, each with file refs (path:line), pseudocode or code sketches where helpful
5. Data / DB changes - migrations, seed data (or "none")
6. Tests - new unit tests (with method names following convention), updated tests, existing Playwright specs at risk. Do NOT propose new Playwright specs.
7. Rollout / Risks - deployment order, backwards compatibility, feature flags if needed
8. Open questions - business decisions that no code, test, doc or requirements.md entry settles, and major decisions that have no precedent or depart from one, with options and a recommendation. Never pick one yourself. Each lists the files read.
9. References - ADR paths, related PRs

Write the plan as a single markdown document to <run folder>/plan.md and change no other file. Keep file paths relative to the repo root. Report in at most 15 lines: the step titles, their commit messages and the open questions.

Break the work into steps that stand on their own: each one builds, leaves the unit tests green, and is reviewable by itself. Step should be a logical split of the solution, not the code. Give each step a one-line title, the files it touches, and a short lowercase commit message with no task number. Order them so no step depends on a later one.

Every step follows every section of GUIDELINES.md. A step that cannot follow a rule names the section and rule and says why; such a step goes to Open questions.
```
