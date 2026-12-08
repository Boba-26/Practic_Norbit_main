FROM node:22-alpine AS web
WORKDIR /src/web
COPY web/package*.json ./
RUN npm ci
COPY web/ ./
RUN npm run build

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS publish
WORKDIR /src
COPY src/TimeTracker.Api/TimeTracker.Api.csproj ./
RUN dotnet restore
COPY src/TimeTracker.Api/ ./
COPY --from=web /src/src/TimeTracker.Api/wwwroot ./wwwroot
RUN dotnet publish --no-restore -c Release -o /output

FROM mcr.microsoft.com/dotnet/aspnet:8.0
WORKDIR /app
COPY --from=publish /output .
RUN apt-get update && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/* \
    && mkdir -p /app/data /home/app/.aspnet/DataProtection-Keys \
    && chown -R app:app /app/data /home/app/.aspnet
USER app
ENV ASPNETCORE_HTTP_PORTS=8080
ENV ConnectionStrings__TimeTracker="Data Source=/app/data/timetracker.db;Foreign Keys=True"
EXPOSE 8080
ENTRYPOINT ["dotnet", "TimeTracker.Api.dll"]
