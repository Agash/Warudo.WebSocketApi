# Security Policy

## Supported versions

Only the latest released version of the plugin and of Warudo.Client receives security fixes. This project is pre-1.0, so
fixes land on the current minor rather than being backported.

## Reporting a vulnerability

**Please do not open a public issue for a security problem.**

Report it privately through GitHub Security Advisories:

1. Go to the [Security tab](../../security/advisories/new) of this repository.
2. Choose **Report a vulnerability**.
3. Describe the issue, the affected version, and how to reproduce it.

You should get an acknowledgement within a few days. Once the issue is confirmed, a fix will be
prepared privately and released together with an advisory crediting you, unless you would rather
stay anonymous.

## Scope

The plugin opens a WebSocket server inside Warudo. Reports about pairing, the handling of the token, what an
application can do before it has paired, and messages that stop Warudo are especially welcome. Vulnerabilities in
Warudo itself should go to its developer.
