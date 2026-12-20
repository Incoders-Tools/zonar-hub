#!/bin/sh
# Container start for the Zonar Hub API: apply pending database migrations, then serve.
# A failed migration exits non-zero before the web host starts, so the container (and the deploy) fails.
set -eu

dotnet ZonarHub.ApiService.dll --migrate

# http://*:<port> binds every IPv4 and IPv6 interface (Railway private networking is IPv6), on the port the
# platform assigns in PORT, else 8080.
ASPNETCORE_HTTP_PORTS="${PORT:-8080}"
export ASPNETCORE_HTTP_PORTS
exec dotnet ZonarHub.ApiService.dll "$@"
