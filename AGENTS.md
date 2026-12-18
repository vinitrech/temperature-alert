# Project Instructions

## Documentation

- Feature specs, test plans, and indexes live under `docs/`:
  - Feature index: `docs/FEATURES.md`
  - Current feature: `docs/features/system-temperature-alert/spec.md` and `test-plan.md`
- Follow the spec-first workflow: resolve open questions in the spec before implementing dependent behavior; update the spec before code when requirements change.
- Decisions and lessons go in `docs/DECISIONS.md` / `docs/LESSONS.md` once entries exist.

## Testing

- Unit tests use xUnit and FluentAssertions.
- Run `dotnet test` (and build with warnings as errors) before considering work complete.
