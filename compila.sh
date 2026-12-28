#!/bin/sh
# Compila o servidor com o .NET que vem no Unity, sem instalar nada neste Mac.
cd "$(dirname "$0")"; for d in /Applications/Unity/Hub/Editor/*/Unity.app/Contents/Resources/Scripting/DotNetSdk/dotnet; do D="$d"; done
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1; "$D" build "${1:-Aquaria.csproj}" -c Release -o "${2:-out}" 2>&1 | grep -E "error|warn|rro\(s\)|viso\(s\)" | sort -u
