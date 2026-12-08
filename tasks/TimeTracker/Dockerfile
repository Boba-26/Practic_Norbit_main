FROM node:22-alpine AS web
WORKDIR /src/tasks/TimeTracker/web
COPY tasks/TimeTracker/web/package*.json ./
RUN npm ci
COPY tasks/TimeTracker/web/ ./
RUN npm run build

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS publish
WORKDIR /src
COPY tasks/TimeTracker/src/TimeTracker.Api/TimeTracker.Api.csproj ./
RUN dotnet restore
COPY tasks/TimeTracker/src/TimeTracker.Api/ ./
COPY --from=web /src/tasks/TimeTracker/src/TimeTracker.Api/wwwroot ./wwwroot
RUN dotnet publish --no-restore -c Release -o /output

FROM mcr.microsoft.com/dotnet/aspnet:8.0
WORKDIR /app
COPY --from=publish /output .
RUN mkdir /app/data && chown app:app /app/data
USER app
ENV ASPNETCORE_HTTP_PORTS=8080
ENV ConnectionStrings__TimeTracker="Data Source=/app/data/timetracker.db;Foreign Keys=True"
EXPOSE 8080
ENTRYPOINT ["dotnet", "TimeTracker.Api.dll"]
