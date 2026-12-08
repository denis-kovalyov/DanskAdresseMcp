# Security policy

## Reporting a vulnerability

Please **don't open a public issue** for a security problem. Report it privately through
[GitHub's private vulnerability reporting](https://github.com/denis-kovalyov/DanskAdresseMcp/security/advisories/new)
instead. I'll reply as soon as I can and keep you informed until it is fixed.

Examples of what to report: the server leaking the DanskAdresseAPI key (in logs, errors or tool output), a way to make
it send requests to a host other than DanskAdresseAPI, or a problem in the published NuGet packages.

## Supported versions

Only the latest released version receives fixes.

## Your API key

The server reads the key from the `DkOpenData__DanskAdresseApi__ApiKey` environment variable and sends it only to
DanskAdresseAPI. Never paste your key into an issue, a pull request or a log you share. If you have exposed it, create a
new key in the [DanskAdresseAPI dashboard](https://danskadresseapi.dk/dashboard/noegler) and delete the old one.
