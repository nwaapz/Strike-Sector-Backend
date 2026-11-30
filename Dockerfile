FROM mcr.microsoft.com/dotnet/sdk:9.0-alpine AS build
WORKDIR /src
COPY src/ ./src/
RUN dotnet publish src/World.Api/World.Api.csproj -c Release -o /out/api \
 && dotnet publish src/World.Worker/World.Worker.csproj -c Release -o /out/worker

FROM mcr.microsoft.com/dotnet/aspnet:9.0-alpine AS runtime
RUN apk add --no-cache icu-libs wget
ENV DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=false

FROM runtime AS api
WORKDIR /app
COPY --from=build /out/api .
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "World.Api.dll"]

FROM runtime AS worker
WORKDIR /app
COPY --from=build /out/worker .
ENTRYPOINT ["dotnet", "World.Worker.dll"]
