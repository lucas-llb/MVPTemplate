# Contributing

MVPTemplate is a reusable foundation. Keep changes small, reproducible and
independent of a cloud provider.

## Workflow

1. Create a branch from `main` using a short purpose-based name such as
   `feature/cache-example` or `fix/health-timeout`.
2. Keep configuration external and never commit secrets or generated artifacts.
3. Add or update behavior tests before implementation changes.
4. Run the affected checks and then the complete local checks from the README.
5. Open a pull request with the behavior change, verification output and any
   migration or operational impact.

Pull requests must pass the required CI checks: backend, frontend, integration,
E2E and security. CodeQL is an additional required security signal when enabled
by branch protection. Do not bypass checks or force-push over an active review.

## Definition of done

- Behavior is covered by an appropriate unit, integration or E2E test.
- Configuration has a safe example and clear failure behavior.
- Logs and errors do not expose secrets, tokens, personal data or stack traces.
- Documentation and runbooks describe changed commands, ports and dependencies.
- `git diff --check` and all affected verification commands pass.
- Database migrations are reviewed separately and are never implicit in startup.

## Style and maintenance

Use the versions in `global.json` and `.nvmrc`, format files according to
`.editorconfig`, and preserve the existing layer boundaries. Update NuGet, npm
and GitHub Actions dependencies through their lockfiles/manifests and review the
weekly Dependabot pull requests. Pin GitHub Actions to full commit SHAs.

## Commit and pull request content

Use an imperative subject and explain why the change is needed. A pull request
description should identify affected acceptance criteria or requirements, tests
run, documentation changes and known risks. Release tags are created only by
maintainers after the default branch is green.
