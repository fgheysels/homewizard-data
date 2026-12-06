---
name: create-issue
description: Draft or create GitHub issues and user stories for the homewizard-data repository, with actionable requirements and acceptance criteria.
---

# Create an issue or user story

Use this skill when asked to draft or create an issue or user story for this
repository. Do not implement the issue unless separately requested.

1. Establish the requested outcome, scope, and affected component. Read
   `AGENTS.md` and the relevant code or documentation when needed. Check related
   GitHub issues when useful, and link them rather than duplicating their scope.
2. Describe the current behavior and the desired outcome accurately. Distinguish
   confirmed facts from assumptions and avoid presenting proposed behavior as
   already implemented. Do not invent requirements or prescribe an implementation
   when the outcome can be stated independently.
3. Consider applicable repository constraints: existing InfluxDB measurements
   and fields, InfluxDB 1.8 compatibility, cumulative readings and missing data,
   time boundaries, API response formats, and Raspberry Pi ARM64 deployment.
   Include only constraints relevant to the request.
4. Write a concise, specific title and use this structure, adapting it to the task:

   ```markdown
   ## Summary

   Describe the problem and desired outcome. For a user story, include who
   benefits and why.

   ## Requirements

   - Describe the required behavior and relevant constraints.

   ## Acceptance criteria

   - [ ] State an observable, independently verifiable outcome.
   - [ ] Cover relevant edge cases and validation.
   ```

5. If asked to create the issue, use the GitHub issue creation tool for
   `fgheysels/homewizard-data`. Only set labels, assignees, milestones, or parent
   issues when requested or supported by established repository conventions.
   If the tool requests user submission, wait for confirmation instead of claiming
   the issue was created. If asked only for a draft, do not create an issue.
6. Report the created issue link, or provide the draft. Mention any unresolved
   decision instead of silently turning an assumption into a requirement.
