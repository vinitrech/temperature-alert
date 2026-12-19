# Project Instructions

## Documentation

- Feature specs, test plans, and indexes live under `docs/`:
  - Feature index: `docs/FEATURES.md`
  - Features: `docs/features/system-temperature-alert/spec.md` and `docs/features/temperature-dashboard/spec.md` (each with a `test-plan.md`)
- Follow the spec-first workflow: resolve open questions in the spec before implementing dependent behavior; update the spec before code when requirements change.
- Decisions and lessons go in `docs/DECISIONS.md` / `docs/LESSONS.md` once entries exist.

## Testing

- Unit tests use xUnit and FluentAssertions.
- Run `dotnet test` (and build with warnings as errors) before considering work complete.
