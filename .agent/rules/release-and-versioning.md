---
trigger: always_on
---

# Release & Versioning Rules

1. **No Automatic Tagging or Releasing Without Explicit User Request**
   - Routine code edits, bug fixes, refactoring, and documentation updates must **only** be committed and pushed to `main`.
   - Never create a Git tag (`git tag v*`) or publish a GitHub Release unless the user explicitly instructs you to release a new version.

2. **Docs-Only Changes Never Bump Versions**
   - Modifying only `README.md`, `docs/i18n/*`, images/SVGs, `LICENSE`, or rule files (`AGENTS.md`, `.agent/rules/*`)—without changing the compiled `.exe` binaries—must **never** bump version numbers or create a new Release.

3. **Semantic Versioning (SemVer)**
   - **`v1.0.x` (Patch)**: Bug fixes, UI text or layout tweaks, and in-app translation improvements.
   - **`v1.x.0` (Minor)**: New features (e.g., new LCU modules) that remain backward-compatible with existing settings.
   - **`vX.0.0` (Major)**: Architectural rewrites or breaking changes to `settings.json`.
   - **Auto-Bump Criteria on Release / Packaging**:
     - **Minor (`X.(Y+1).0`)**: Adding new feature tabs/modules, significant new settings, changing existing behavior, or cross-module updates.
     - **Patch (`X.Y.(Z+1)`)**: Single bug fix, text/default value tweak, build script adjustment, or minor fix that does not alter existing feature behavior.
     - **Sync & Publish**: When bumping, always sync version constants across `.csproj` / `setup.iss`, corresponding channel manifests (`channels/*.json`), and `SHA256SUMS.txt`, rebuild `Setup.exe` with `C:\Program Files\Inno Setup 7\ISCC.exe` when available, summarize the change scope and bump reason (Minor/Patch) to the user before committing, pushing, tagging/creating the Release, and uploading with `gh release upload --clobber`.

4. **Mandatory Version Sync Before Tagging**
   - When the user explicitly requests a new release (e.g., `v1.0.1`), **before** creating any Git tag:
     1. Sync `<Version>`, `<AssemblyVersion>`, and `<FileVersion>` in `src/LoLFocusGuard/LoLFocusGuard.csproj`.
     2. Sync the fallback `MyAppVersion` (`AppVersion`) in `installer/setup.iss`.
     3. Run `.\build.ps1` and verify both `LoL-Focus-Guard-Standard.exe` and `LoL-Focus-Guard-Admin.exe` compile with 0 errors.
     4. Commit and push the version bump to `main`.
     5. Only then create and push the corresponding Git tag (`git tag vX.Y.Z; git push origin vX.Y.Z`) to trigger GitHub Actions.
