## Summary

Describe what changed and why.

## Type of Change

- [ ] Documentation
- [ ] Workflow or automation
- [ ] Script update
- [ ] Agent skill or Cursor rule update
- [ ] SDK code
- [ ] Other

## Checklist

- [ ] I reviewed related docs and updated them where needed
- [ ] I kept changes scoped and avoided unrelated edits
- [ ] I preserved label strategy alignment with [plan/LABEL_STRATEGY.md](plan/LABEL_STRATEGY.md)
- [ ] `bash scripts/verify-no-em-dash.sh` passes (or I deleted `.github/workflows/no-em-dash.yml` if this repo does not use that rule)
- [ ] `dotnet format OctopusEnergy.slnx --verify-no-changes` passes (or I ran `dotnet format` and committed the result)
- [ ] `dotnet clean` → `restore` → `build -warnaserror` → `test --solution OctopusEnergy.slnx --no-build` passes (Release)
- [ ] I did not commit API keys, JWTs, or live account identifiers
- [ ] I did not add partner-only endpoints

## Related Issues

Link related issues here (e.g. Closes #123)
