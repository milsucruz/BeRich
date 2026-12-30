---
name: implement-step
description: Implement one step of a spec's "Build order", test first, with approval stops and an independent review.
argument-hint: "<spec> <step>, e.g. 01 2"
arguments: [spec, step]
disable-model-invocation: true
---

Implement step **$step** of spec **$spec** (`docs/specs/$spec-*.md`), and only that step. If either value is missing or matches nothing, ask.

Files are written in English; talk to the user in Brazilian Portuguese. **STOP** means end the turn and wait for the user's answer.

## Flow

1. **Prepare.** Read `docs/context.md`, the spec, the requirements listed for the step, and the documents they depend on. Check:
   - the branch is not `main`, and which changes are already pending; never discard them;
   - earlier steps are done and this one is not;
   - the tools the step needs actually run (SDK, Docker).

   If something is missing, say what and STOP. Otherwise record the baseline tree, which leaves the index and the files untouched:

   ```bash
   GIT_INDEX_FILE="$(mktemp -u)" sh -c 'git add -A && git write-tree'
   ```

2. **Ask once:** "Quer explicações durante este passo?" (Sim / Não). On yes, use the `teacher` skill at the points marked 🎓. The user can change this at any time.

3. **Reread the spec.** Point out ambiguities and contradictions, including with other documents. If the spec must change, propose the exact text and STOP.

4. **Plan.** List the files, the tests, the risks, any new package, and the acceptance criteria the step covers. Name the criteria that belong to the step but cannot be proven yet. 🎓 STOP for approval.

5. **Test first.** Write the tests for the criteria and run them. Each must fail on its assertion, not on compilation or setup; add empty stubs if the code needs them to compile. Show the failures. If a test already passes, explain why it still proves something, or fix it.

6. **Implement** the minimum that makes them pass. 🎓 after each relevant part.

7. **Verify** and show the real output:

   ```bash
   dotnet build
   dotnet format --verify-no-changes
   dotnet test --output Detailed
   ```

8. **Review.** Record a second tree with the command from step 1 and run `git diff <baseline> <second>`; this includes new files. Call the `spec-reviewer` agent with only the spec, the step, the changed files, that diff and the output of step 7 (paths to temporary files if long). Do not explain or defend the implementation. Wait for its report.

   Fix the valid findings, repeat step 7, and review again: two reviews at most. Show what is still open, and why you rejected any finding.

9. **Close.** Update the status in the spec, `docs/roadmap.md` and `docs/context.md`, and the README if setup changed. Mark the step done only if step 7 passes and no valid finding is open; otherwise ask. When it is done, put a ✅ in the spec in front of every item the step concluded, as described in [Marking progress](../../../docs/roadmap.md#specs): the step itself, its requirements, the acceptance criteria whose tests now pass, and any "Done when" item that now holds. Summarize the changes and suggest a commit message in English. 🎓 STOP: commit, push and pull request only with the user's ok.

## Rules

- Never start the next step.
- Every concluded item of the spec gets a ✅; never mark one that is unfinished or not proven by a test.
- Never loosen, skip or delete a test to make it pass. If a test is wrong, show why and ask.
- Ask before adding a package or a feature the spec does not mention.
- Cite the requirement or rule code (B7, G2) in the tests when there is one.
- If the approved plan stops matching reality, say so and STOP instead of improvising.
