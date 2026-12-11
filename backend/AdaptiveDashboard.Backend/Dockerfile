# Multi-stage Dockerfile for ASP.NET Core Web API (.NET 10.0)

# Stage 1: Build & Publish
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Copy project manifest and restore dependencies
COPY ["AdaptiveDashboard.Backend.csproj", "./"]
RUN dotnet restore "AdaptiveDashboard.Backend.csproj"

# Copy remaining source code and publish release build
COPY . .
RUN dotnet publish "AdaptiveDashboard.Backend.csproj" -c Release -o /app/publish /p:UseAppHost=false

# Stage 2: Production Runtime
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app

# Install curl for container healthcheck
RUN apt-get update \
    && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/*

EXPOSE 5000
ENV ASPNETCORE_URLS=http://+:5000
ENV ASPNETCORE_ENVIRONMENT=Production

COPY --from=build /app/publish .

ENTRYPOINT ["dotnet", "AdaptiveDashboard.Backend.dll"]
