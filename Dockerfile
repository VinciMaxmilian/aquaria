FROM mcr.microsoft.com/dotnet/sdk:10.0 AS monta
WORKDIR /src
COPY Aquaria.csproj *.cs ./
RUN dotnet publish Aquaria.csproj -c Release -o /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0
RUN apt-get update && apt-get install -y --no-install-recommends libsqlite3-0 && rm -rf /var/lib/apt/lists/* \
 && mkdir /dados && chown app:app /dados
WORKDIR /app
COPY --from=monta /app .
USER app
ENV AQUARIA_DB=/dados/aquaria.db AQUARIA_ESCUTA=http://0.0.0.0:7777
VOLUME /dados
ENTRYPOINT ["dotnet", "Aquaria.dll"]
