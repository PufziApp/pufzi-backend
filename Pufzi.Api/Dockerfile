FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS base

RUN sed -i 's|http://|https://|g' /etc/apt/sources.list.d/ubuntu.sources \
    && apt-get -o Acquire::Retries=3 -o APT::Update::Error-Mode=any update \
    && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/*

WORKDIR /app
EXPOSE 8080

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY ["Pufzi.Api/Pufzi.Api.csproj", "Pufzi.Api/"]
COPY ["Pufzi.Services/Pufzi.Services.csproj", "Pufzi.Services/"]
COPY ["Pufzi.Data/Pufzi.Data.csproj", "Pufzi.Data/"]
COPY ["Pufzi.Contracts/Pufzi.Contracts.csproj", "Pufzi.Contracts/"]
COPY ["Pufzi.Infrastructure/Pufzi.Infrastructure.csproj", "Pufzi.Infrastructure/"]

RUN dotnet restore "Pufzi.Api/Pufzi.Api.csproj"

COPY . .

WORKDIR "/src/Pufzi.Api"

RUN dotnet publish "Pufzi.Api.csproj" \
    -c Release \
    -o /app/publish \
    /p:UseAppHost=false

FROM base AS final
WORKDIR /app

COPY --from=build /app/publish .

ENTRYPOINT ["dotnet", "Pufzi.Api.dll"]