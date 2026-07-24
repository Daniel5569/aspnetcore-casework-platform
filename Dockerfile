# ---- build ----
FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src

# Restore first (better layer caching) using the central package files.
COPY Directory.Build.props Directory.Packages.props global.json ./
COPY src/Casework.Domain/Casework.Domain.csproj src/Casework.Domain/
COPY src/Casework.Application/Casework.Application.csproj src/Casework.Application/
COPY src/Casework.Infrastructure/Casework.Infrastructure.csproj src/Casework.Infrastructure/
COPY src/Casework.Api/Casework.Api.csproj src/Casework.Api/
RUN dotnet restore src/Casework.Api/Casework.Api.csproj

# Copy the rest and publish.
COPY . .
RUN dotnet publish src/Casework.Api/Casework.Api.csproj -c Release -o /app --no-restore

# ---- runtime ----
FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS final
WORKDIR /app
COPY --from=build /app .

# Run as a non-root user.
RUN useradd -m appuser
USER appuser

EXPOSE 8080
ENV ASPNETCORE_URLS=http://+:8080
ENTRYPOINT ["dotnet", "Casework.Api.dll"]
