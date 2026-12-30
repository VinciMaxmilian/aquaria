# Servidor do Aquaria

Um programa só (C#/.NET 10) com o banco em um arquivo (SQLite). O Caddy fica na frente e cuida do cadeado (HTTPS/WSS).

## Ligar na VPS

```sh
git clone https://github.com/VinciMaxmilian/aquaria.git
cd aquaria
cp .env.exemplo .env      # preencha AQUARIA_ENDERECO com o endereço da VPS
docker compose up -d --build
curl https://SEU-ENDERECO/saude
```

As portas 80 e 443 precisam estar livres e abertas no firewall. A porta do jogo (7777) nunca fica aberta para a internet.

## Limites

- 3 salas de 16 pessoas (48 ao mesmo tempo). Sala cheia passa para a próxima; tudo cheio forma fila. Mude em `.env`.
- 6 contas novas por IP por dia e 20 conexões por IP.
- O servidor usa no máximo 512 MB de memória e 1 processador.

## Contas

Não há senha. Cada computador guarda uma chave secreta da conta; o servidor guarda só o resumo (hash) dela. O IP nunca identifica ninguém, só limita abuso.

- Outro computador: no jogo, Online > Usar em outro computador. O código vale 10 minutos e uma vez só.
- Perdeu o computador: `docker compose exec jogo dotnet Aquaria.dll codigo NOME`. Confira antes se é mesmo a pessoa.

## Contatos e SMS

Tabelas `amizade`, `bloqueio` e `sms`, criadas sozinhas no primeiro início. Limites, em `Contatos.cs`: 100 amigos, 20 pedidos enviados e 50 recebidos esperando, 200 bloqueados, 100 mensagens por conversa, 20 por minuto, 140 letras cada. Mensagens e pedidos somem depois de 60 dias.

## Cópias

Uma por dia, as 7 últimas, dentro do volume `dados`, em `/dados/copias`. Para trazer: `docker compose cp jogo:/dados/copias ./copias`

## Atualizar

`git pull && docker compose up -d --build`. Quem está jogando reconecta sozinho.

## Versões novas do jogo

O jogo pergunta em `https://ENDERECO/baixar/versao.json` se há versão nova, baixa o zip da mesma pasta e se troca sozinho. Os arquivos ficam em `baixar/`, ao lado do `docker-compose.yml` (fora do git).

1. No Mac: suba o número em `ProjectSettings` (bundleVersion), gere as versões de Mac e Windows e rode `Ferramentas/publica.sh "Novidade 1" "Novidade 2"`. Sai tudo assinado em `Builds/publicar`.
2. Envie os zips primeiro e os `versao.json*` por último, para ninguém ver o aviso antes de o arquivo existir.

A chave que assina fica só no Mac do dono, em `~/.aquaria/chave_atualiza.pem`. **Faça uma cópia dela**: sem a chave, os jogos já instalados não aceitam mais atualizações.

## Testar neste Mac

- `sh testa.sh`: confere as regras com jogadores de mentira.
- `sh liga_local.sh 6 60`: liga em 127.0.0.1:7791 com 6 amigos por 60 segundos.
