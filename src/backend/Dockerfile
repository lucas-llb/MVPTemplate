FROM mcr.microsoft.com/dotnet/sdk:10.0@sha256:e1ffd2a92ae84c1291bc1b6887501f8af98e6331e7af6d4c8d37168c5e87a64c AS build

WORKDIR /src

COPY MvpTemplate.sln ./
COPY MvpTemplate.Domain/MvpTemplate.Domain.csproj MvpTemplate.Domain/
COPY MvpTemplate.Infrastructure/MvpTemplate.Infrastructure.csproj MvpTemplate.Infrastructure/
COPY MvpTemplate.Web/MvpTemplate.Web.csproj MvpTemplate.Web/
COPY MvpTemplate.Web.Tests/MvpTemplate.Web.Tests.csproj MvpTemplate.Web.Tests/

RUN dotnet restore MvpTemplate.sln

COPY . .
RUN dotnet publish MvpTemplate.Web/MvpTemplate.Web.csproj \
    --configuration Release \
    --no-restore \
    --output /app/publish \
    /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0-alpine@sha256:c4b29bf368004ad9076c1ab9bc91fb373561e3905b4345637e14e8b8c57e3be8 AS runtime

WORKDIR /app
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080

COPY --from=build /app/publish ./

USER $APP_UID
ENTRYPOINT ["dotnet", "MvpTemplate.Web.dll"]
