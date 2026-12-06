# Build context is the backend/ folder so the shared project is available:
#   docker build -f gateway/DepiGb.Gateway/Dockerfile backend
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY shared/DepiGb.Shared/ shared/DepiGb.Shared/
COPY gateway/DepiGb.Gateway/ gateway/DepiGb.Gateway/
RUN dotnet publish gateway/DepiGb.Gateway/DepiGb.Gateway.csproj -c Release -o /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
ENV ASPNETCORE_URLS=http://+:8080
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "DepiGb.Gateway.dll"]
