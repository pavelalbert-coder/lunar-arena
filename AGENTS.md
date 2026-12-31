# Lunar Arena

Follow [Development](Docs/DEVELOPMENT.md), [Coding standards](Docs/CODING_STANDARDS.md) and [Rights](Docs/RIGHTS.md).

## Development modes

### Small change (default)

- Read only the relevant code and documentation. Make the requested change, compile affected code and run focused tests.
- Reuse the active Unity Library and valid intermediate results. Avoid unnecessary clean copies. Prioritize quick feedback and iteration.
- Run full regression, performance or distribution tests only when the change warrants them. Do not build installers or distribution packages.

### Larger change

- Review affected modules and their dependencies. Compile affected code and run regression and integration tests proportionate to the risks.
- Check performance, data compatibility, networking and UI where relevant. Update the affected documentation.

### Release

- Enter release mode only at the owner's explicit request. Follow the full release checklist. Update the version, documentation, CHANGELOG.md and release notes.
- Verify restoration, produce clean builds and run all prescribed tests. Package only on explicit request. Validate both distribution formats, installation, repair and removal. Test upgrades from the previous public version when one exists.
- Verify privacy, licenses and checksums. Prepare and verify a final release backup.

## Git and publication

- Keep routine development local. Do not change the version or send work in progress to GitHub. Do not automatically back up, checkpoint or archive work in progress.
- Create branches, commits or tags only when the owner explicitly requests each action.
- Keep public `main` limited to released versions. Use one commit per public release covering all approved changes to source, assets, tests and documentation.
- Publication requires explicit owner approval separate from release preparation. This approval must cover each push and GitHub Release.
- Before publishing, inspect every included file and verify the destination. Exclude private notes, local paths, working outputs and sensitive data.
- Never rewrite published history, force-push or discard work in progress.

## Testing safeguards

Keep builds, benchmarks, screenshots, automated checks and all child processes silent from startup. A hidden window alone does not mute audio. Isolate test data. Preserve system volume, saved games and player settings. Give advance notice before a dedicated listening test.

## Cleanup

- After each task, automatically remove your own unneeded temporary files, including redundant working copies, auxiliary builds, temporary exports, extracted archives, raw screenshots and bulky logs.
- Keep the active project's usable Unity Library, the latest working build for personal testing, outputs awaiting review and diagnostics needed to investigate failures. Preserve release evidence and rollback data.
- You may automatically remove temporary outputs from earlier tasks only if they are over seven days old, demonstrably created by automation, no longer needed and safe to delete.
- Restrict cleanup to verified paths in clearly identified working directories. Never follow symbolic links or junctions during recursive deletion.
- Never automatically remove source files, Git metadata, user data, backups, released versions, saved experiments or unknown files.
- Keep cleanup lightweight for small changes. For larger operations, briefly report the amounts of working data removed and retained.

## Conversation context

- At the start of each conversation, verify the actual state on disk, current branch, working tree and relevant documentation. Respect existing work in progress, including when resuming from a handoff.
- Avoid repeating a full project review for each task. Save detailed diagnostics in local working files. Include long logs or complete source listings in chat only when needed.
- If context usage is available, alert the owner at about 70% capacity. Never invent usage figures.
- When context is nearly exhausted, prepare a brief handoff covering current state, completed work, changed files, test results, open issues and recommended next steps. Do not automatically save it in the public repository.

## Communication and language

- Reply in the language of the request. Be concise and clear. Distinguish verified facts from assumptions. Report errors, risks and material limitations. Never report unrun tests as passed.
- Write source code, comments, shared documentation, diagnostics, commit messages, release notes and installer text in English.
- Maintain English and Czech game translations. Default to English on first use and preserve existing language choices.
- Avoid unnecessary administrative steps.
