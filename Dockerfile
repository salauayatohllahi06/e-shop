FROM node:22-alpine AS tailwind
WORKDIR /src
COPY package*.json ./
RUN npm ci
COPY tailwind.config.js ./
COPY Views/ ./Views/
COPY wwwroot/css/site.css ./wwwroot/css/site.css
RUN npm run build:css

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY EShop.csproj ./
RUN dotnet restore
COPY . ./
COPY --from=tailwind /src/wwwroot/css/output.css ./wwwroot/css/output.css
RUN dotnet publish EShop.csproj --configuration Release --no-restore --output /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
COPY --from=build /app/publish ./
USER $APP_UID
ENTRYPOINT ["dotnet", "EShop.dll"]
