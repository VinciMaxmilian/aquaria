#!/bin/sh
# Servidor descartável para testar o jogo neste Mac, com amigos de mentira. Uso: sh liga_local.sh [amigos] [segundos]
cd "$(dirname "$0")"; for d in /Applications/Unity/Hub/Editor/*/Unity.app/Contents/Resources/Scripting/DotNetSdk/dotnet; do D="$d"; done; T=$(mktemp -d)
AQUARIA_BOLHAS_INICIAIS=20000 AQUARIA_CONTAS_POR_IP=1000 AQUARIA_DB=$T/t.db AQUARIA_POR_IP=100 AQUARIA_ESCUTA=http://127.0.0.1:7791 "$D" out/Aquaria.dll & P=$!; trap 'kill $P 2>/dev/null' EXIT INT TERM; sleep 1.5
"$D" out_teste/Teste.dll ws://127.0.0.1:7791/jogo "${1:-6}" "${2:-60}"; echo "amigos sairam"; kill $P; wait $P 2>/dev/null
