#!/bin/sh
# Liga um servidor descartável neste Mac, solta os jogadores de mentira nele e desliga.
cd "$(dirname "$0")"; sh compila.sh; sh compila.sh Teste/Teste.csproj out_teste; for d in /Applications/Unity/Hub/Editor/*/Unity.app/Contents/Resources/Scripting/DotNetSdk/dotnet; do D="$d"; done; T=$(mktemp -d)
AQUARIA_PRESSA=25 AQUARIA_BOLHAS_INICIAIS=20000 AQUARIA_CONTAS_POR_IP=1000 AQUARIA_DB=$T/t.db AQUARIA_SALAS=2 AQUARIA_POR_IP=100 AQUARIA_ESCUTA=http://127.0.0.1:7791 "$D" out/Aquaria.dll > $T/log.txt 2>&1 & P=$!; sleep 1.5
"$D" out_teste/Teste.dll ws://127.0.0.1:7791/jogo & Q=$!; ( n=0; while [ $n -lt 100 ] && kill -0 $P 2>/dev/null; do sleep 1; n=$((n+1)); done; kill $Q 2>/dev/null ) & K=$!; wait $Q; R=$?; kill $K 2>/dev/null; echo "memoria KB e CPU: $(ps -o rss=,time= -p $P)"; kill $P; wait $P 2>/dev/null; cat $T/log.txt; exit $R
