# JitDex

## Private credentials

- Do not read, list, search, print, copy, or modify the user's .NET User Secrets store or its secret values.
- Do not run `dotnet user-secrets list`, inspect credential-bearing environment variables, or access `.private`, `.env`, or other files holding private credentials.
- When configuring integrations, use placeholder values and configuration key names. Leave entering actual credentials to the user.
- Do not copy secrets into client code, browser assets, build output, logs, or source control.

These instructions guide agent behavior; they do not enforce operating-system access restrictions.
