FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS base
WORKDIR /app
EXPOSE 8080
ENV ASPNETCORE_URLS=http://+:8080

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY src/EStoreAgent.Api/EStoreAgent.Api.csproj src/EStoreAgent.Api/
RUN dotnet restore src/EStoreAgent.Api/EStoreAgent.Api.csproj
COPY . .
RUN dotnet publish src/EStoreAgent.Api/EStoreAgent.Api.csproj -c Release -o /out --no-restore

FROM base AS final
WORKDIR /app
COPY --from=build /out .
ENTRYPOINT ["dotnet", "EStoreAgent.Api.dll"]
