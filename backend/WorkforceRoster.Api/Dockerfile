# syntax=docker/dockerfile:1

# Stage 1: Build & Publish (.NET 10 SDK - Debian glibc required for Google.OrTools native libs)
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY ["WorkforceRoster.Api.csproj", "./"]
RUN dotnet restore "WorkforceRoster.Api.csproj"

COPY . .
RUN dotnet publish "WorkforceRoster.Api.csproj" -c Release -o /app/publish /p:UseAppHost=false

# Stage 2: Runtime (.NET 10 ASP.NET - Debian-based, NOT Alpine, for OR-Tools CP-SAT compatibility)
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app

ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080

COPY --from=build /app/publish .

USER $APP_UID
ENTRYPOINT ["dotnet", "WorkforceRoster.Api.dll"]
