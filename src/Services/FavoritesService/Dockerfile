FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS base
WORKDIR /app
EXPOSE 5003

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY ["src/Shared/Shared.Domain/Shared.Domain.csproj", "Shared/Shared.Domain/"]
COPY ["src/Shared/Shared.Infrastructure/Shared.Infrastructure.csproj", "Shared/Shared.Infrastructure/"]
COPY ["src/Shared/Shared.Messaging/Shared.Messaging.csproj", "Shared/Shared.Messaging/"]
COPY ["src/Services/FavoritesService/FavoritesService.csproj", "Services/FavoritesService/"]

RUN dotnet restore "Services/FavoritesService/FavoritesService.csproj"

COPY src/Shared/ Shared/
COPY src/Services/FavoritesService/ Services/FavoritesService/

WORKDIR "/src/Services/FavoritesService"
RUN dotnet build "FavoritesService.csproj" -c Release -o /app/build

FROM build AS publish
RUN dotnet publish "FavoritesService.csproj" -c Release -o /app/publish /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "FavoritesService.dll"]FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS base
WORKDIR /app
EXPOSE 5003

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY ["src/Shared/Shared.Domain/Shared.Domain.csproj", "Shared/Shared.Domain/"]
COPY ["src/Shared/Shared.Infrastructure/Shared.Infrastructure.csproj", "Shared/Shared.Infrastructure/"]
COPY ["src/Shared/Shared.Messaging/Shared.Messaging.csproj", "Shared/Shared.Messaging/"]
COPY ["src/Services/FavoritesService/FavoritesService.csproj", "Services/FavoritesService/"]

RUN dotnet restore "Services/FavoritesService/FavoritesService.csproj"

COPY src/Shared/ Shared/
COPY src/Services/FavoritesService/ Services/FavoritesService/

WORKDIR "/src/Services/FavoritesService"
RUN dotnet build "FavoritesService.csproj" -c Release -o /app/build

FROM build AS publish
RUN dotnet publish "FavoritesService.csproj" -c Release -o /app/publish /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "FavoritesService.dll"]