# Stage 1: Build React/Vite SPA frontend
FROM node:22-alpine AS web-build
WORKDIR /web
COPY MSM.WEB/package.json MSM.WEB/package-lock.json ./
RUN npm ci
COPY MSM.WEB/ ./
RUN npm run build

# Stage 2: Restore and publish .NET 10 Web API & Windows CLI and tray binaries
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS api-build
WORKDIR /src
COPY MSM.COMMON/MSM.COMMON.csproj MSM.COMMON/
COPY MSM.DAL/MSM.DAL.csproj MSM.DAL/
COPY MSM.BL/MSM.BL.csproj MSM.BL/
COPY MSM.CLI/MSM.CLI.csproj MSM.CLI/
COPY MSM.TRAY/MSM.TRAY.csproj MSM.TRAY/
COPY MSM.UI/MSM.UI.csproj MSM.UI/
RUN dotnet restore MSM.UI/MSM.UI.csproj && dotnet restore MSM.TRAY/MSM.TRAY.csproj -r win-x64

COPY MSM.COMMON/ MSM.COMMON/
COPY MSM.DAL/ MSM.DAL/
COPY MSM.BL/ MSM.BL/
COPY MSM.CLI/ MSM.CLI/
COPY MSM.TRAY/ MSM.TRAY/
COPY MSM.UI/ MSM.UI/
RUN dotnet publish MSM.UI/MSM.UI.csproj -c Release -o /app/publish --no-restore
RUN dotnet publish MSM.CLI/MSM.CLI.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o /app/downloads --no-restore
RUN dotnet publish MSM.TRAY/MSM.TRAY.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o /app/tray --no-restore

# Stage 3: Minimal Production Runtime (API + SPA + SignalR + CLI and Tray Downloads in single container)
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=api-build /app/publish ./
COPY --from=api-build /app/downloads/msm.exe ./downloads/msm.exe
COPY --from=api-build /app/tray/msm-tray.exe ./downloads/msm-tray.exe
COPY --from=web-build /web/dist ./wwwroot

ENV ASPNETCORE_URLS=http://+:8080
ENV ASPNETCORE_ENVIRONMENT=Production
EXPOSE 8080

USER $APP_UID
ENTRYPOINT ["dotnet", "MSM.UI.dll"]
