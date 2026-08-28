# Security policy

## Reporting a vulnerability

Report suspected vulnerabilities privately to the repository maintainers through
the repository's GitHub Security Advisories page. If that channel is unavailable,
open a private contact request to the repository owner before creating a public
issue. Include a concise description, affected path or component, reproduction
steps, impact assessment and a safe proof of concept when available.

Do not disclose the issue publicly until maintainers confirm coordinated
disclosure. We will acknowledge receipt, investigate, and coordinate a fix and
release timeline with the reporter.

## Do not include

Never attach passwords, API keys, access tokens, private certificates, production
connection strings, personal data, customer data, complete environment files or
unredacted logs. Replace sensitive values with placeholders and rotate any secret
that was accidentally exposed before reporting.

## Scope and supported versions

The current `main` branch and the latest published release are in scope. Reports
about intentionally local defaults are useful only when they can affect a shared
or production environment. The template does not provide authentication,
authorization or cloud deployment; report security issues in the template's
configuration, dependencies, containers, workflows, API and documentation.

## Dependency reports

Dependency findings should include the package, affected version, advisory
identifier and a reproducible command or scanner result. Do not paste a secret
from a CI or deployment environment into an issue or pull request.
