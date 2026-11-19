FROM mcr.microsoft.com/dotnet/sdk:10.0-alpine AS build
WORKDIR /src
ARG TARGETARCH
ENV DOTNET_RID=linux-musl-${TARGETARCH}

COPY Application.fsproj ./
RUN dotnet restore Application.fsproj --runtime "$DOTNET_RID" -p:SelfContained=false

COPY . ./
RUN dotnet publish Application.fsproj -c Release -o /out --no-restore \
    --runtime "$DOTNET_RID" --self-contained false \
    -p:SelfContained=false -p:PublishSingleFile=false -p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0-alpine AS runtime
WORKDIR /app

ENV ASPNETCORE_URLS=http://0.0.0.0:8080 \
    DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=false
EXPOSE 8080

RUN apk add --no-cache icu-libs sqlite-libs libstdc++ \
    && mkdir -p /app/data \
    && printf 'Host = "0.0.0.0"\nDatabasePath = "/app/data/application.db"\nPort = 8080\nSsl = false\n' > /app/config.toml \
    && chown -R app:app /app

COPY --from=build --chown=app:app /out ./

USER app
VOLUME ["/app/data"]
ENTRYPOINT ["dotnet", "Application.dll"]
