# Build context is the backend/ folder so the shared project is available:
#   docker build -f services/Notification/Dockerfile backend
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY shared/DepiGb.Shared/ shared/DepiGb.Shared/
COPY services/Notification/ services/Notification/
RUN dotnet publish services/Notification/Notification.csproj -c Release -o /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
ENV ASPNETCORE_URLS=http://+:8080
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "Notification.dll"]
