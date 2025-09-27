FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS base
WORKDIR /app

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY ["src/Shared/Shared.Domain/Shared.Domain.csproj", "Shared/Shared.Domain/"]
COPY ["src/Shared/Shared.Infrastructure/Shared.Infrastructure.csproj", "Shared/Shared.Infrastructure/"]
COPY ["src/Shared/Shared.Messaging/Shared.Messaging.csproj", "Shared/Shared.Messaging/"]
COPY ["src/Services/AnalysisWorker/AnalysisWorker.csproj", "Services/AnalysisWorker/"]

RUN dotnet restore "Services/AnalysisWorker/AnalysisWorker.csproj"

COPY src/Shared/ Shared/
COPY src/Services/AnalysisWorker/ Services/AnalysisWorker/

WORKDIR "/src/Services/AnalysisWorker"
RUN dotnet build "AnalysisWorker.csproj" -c Release -o /app/build

FROM build AS publish
RUN dotnet publish "AnalysisWorker.csproj" -c Release -o /app/publish /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "AnalysisWorker.dll"]