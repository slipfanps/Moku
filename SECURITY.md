# Security

## Reporting a vulnerability

Please do not open a public issue for security problems. Report them privately through GitHub:
**Security → Report a vulnerability** on this repository. Include the Moku version, steps to reproduce and what an
attacker could do.

You should get a reply within a week. Once a fix is released, the report can be made public.

## What Moku stores

- API keys for cloud assistants and voices are entered by the user in Settings and stored encrypted with Windows DPAPI
  under `%APPDATA%\Moku`. The repository contains no keys.
- Speech commands are recognised on the PC; for open questions, the text goes only to the provider the user picked.
- Phone sharing and the phone deck listen on the local network; notifications from AI agents are received on
  `127.0.0.1` only.
