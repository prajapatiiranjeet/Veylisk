# Contributing to Veylisk

Start with the [build guide](docs/build.md). Use a short-lived branch and keep each change focused. Run `.\build.ps1 -Test` from a writable checkout before opening a pull request.

## Changes to cleanup or removal

- Use disposable fixtures for tests. Never use personal files or real installed software as test targets.
- Keep explicit confirmation before removal. Include a refusal case, such as a changed file or ambiguous app path, with each new eligibility rule.
- Keep user data and shared components out of automatic selection. Explain what is measured, what is eligible and what is skipped.
- Preserve cancellation and report partial outcomes. A change in registration alone cannot establish reclaimed space.

## Changes to the interface

Check both themes at 1030 × 680 and 1270 × 820. Use the sample renderer for public screenshots. Avoid sharing personal paths, real app inventories or account details.

## Pull requests

Describe the user-visible change, the tests you ran and any untested Windows versions. Keep binaries and logs out of commits. By contributing, you agree to distribute your contribution under this repository’s [MIT license](LICENSE).
